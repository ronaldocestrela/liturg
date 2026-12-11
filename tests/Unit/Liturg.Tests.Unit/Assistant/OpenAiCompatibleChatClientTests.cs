using System.Net;
using System.Text;
using System.Text.Json;
using Liturg.Modules.Assistant.Application.Options;
using Liturg.Modules.Assistant.Infrastructure.Ai;
using Microsoft.Extensions.AI;
using AiChatMessage = Microsoft.Extensions.AI.ChatMessage;
using AiChatRole = Microsoft.Extensions.AI.ChatRole;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Testes unitários do adaptador agnóstico OpenAiCompatibleChatClient (modo padrão e streaming SSE).
/// </summary>
public sealed class OpenAiCompatibleChatClientTests
{
  /// <summary>
  /// Garante deserialização de resposta padrão (/v1/chat/completions) e extração de UsageDetails.
  /// </summary>
  [Fact]
  public async Task GetResponseAsync_parses_content_and_usage_details()
  {
    const string json = """
      {
        "choices": [
          { "message": { "role": "assistant", "content": "Consulta reescrita sobre a Eucaristia" } }
        ],
        "usage": { "prompt_tokens": 20, "completion_tokens": 10, "total_tokens": 30 }
      }
      """;

    var handler = new StubHttpMessageHandler(_ =>
      new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
      });

    var client = CreateClient(handler);
    var response = await client.GetResponseAsync([new AiChatMessage(AiChatRole.User, "E isso?")]);

    Assert.Equal("Consulta reescrita sobre a Eucaristia", response.Text);
    Assert.Equal(30, response.Usage?.TotalTokenCount);
    Assert.Equal("https://api.example.test/v1/chat/completions", handler.LastRequestUri?.ToString());
  }

  /// <summary>
  /// Garante leitura incremental de eventos SSE (data: {...}) e captura de uso de tokens ao final do stream.
  /// </summary>
  [Fact]
  public async Task GetStreamingResponseAsync_parses_sse_deltas_and_final_usage()
  {
    const string sse =
      "data: {\"choices\":[{\"delta\":{\"content\":\"A Eucaristia \"}}]}\n\n" +
      "data: {\"choices\":[{\"delta\":{\"content\":\"é fonte e cume.\"}}]}\n\n" +
      "data: {\"choices\":[],\"usage\":{\"prompt_tokens\":100,\"completion_tokens\":25,\"total_tokens\":125}}\n\n" +
      "data: [DONE]\n\n";

    var handler = new StubHttpMessageHandler(_ =>
      new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(sse, Encoding.UTF8, "text/event-stream")
      });

    var client = CreateClient(handler);
    var deltas = new List<string>();
    long? totalTokens = null;

    await foreach (var update in client.GetStreamingResponseAsync([new AiChatMessage(AiChatRole.User, "Explique CIC 1324")]))
    {
      if (!string.IsNullOrEmpty(update.Text))
      {
        deltas.Add(update.Text);
      }

      if (update.Contents is not null)
      {
        foreach (var content in update.Contents.OfType<UsageContent>())
        {
          totalTokens = content.Details?.TotalTokenCount;
        }
      }
    }

    Assert.Equal(["A Eucaristia ", "é fonte e cume."], deltas);
    Assert.Equal(125, totalTokens);
  }

  /// <summary>
  /// Garante que modelos clássicos preservam max_tokens e temperature no payload enviado.
  /// </summary>
  [Fact]
  public async Task Classic_model_sends_max_tokens_and_temperature()
  {
    const string json = """
      {
        "choices": [{ "message": { "role": "assistant", "content": "OK" } }]
      }
      """;

    var handler = new StubHttpMessageHandler(_ =>
      new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
      });

    var client = CreateClient(handler, chatModel: "gpt-4o-mini");
    _ = await client.GetResponseAsync([new AiChatMessage(AiChatRole.User, "Teste")]);

    using var doc = JsonDocument.Parse(handler.LastRequestBody!);
    Assert.True(doc.RootElement.TryGetProperty("max_tokens", out var maxTokens));
    Assert.Equal(1024, maxTokens.GetInt32());
    Assert.True(doc.RootElement.TryGetProperty("temperature", out _));
    Assert.False(doc.RootElement.TryGetProperty("max_completion_tokens", out _));
    Assert.False(doc.RootElement.TryGetProperty("reasoning_effort", out _));
  }

  /// <summary>
  /// Garante que modelos de raciocínio (ex.: gpt-5.6-terra e o3-mini) usam max_completion_tokens,
  /// omitem max_tokens e temperature e serializam reasoning_effort quando configurado.
  /// </summary>
  [Theory]
  [InlineData("gpt-5.6-terra")]
  [InlineData("openai/gpt-5.6-terra")]
  [InlineData("gpt-6.2-sol")]
  [InlineData("openai/gpt-6.2-sol")]
  [InlineData("o3-mini")]
  public async Task Reasoning_model_uses_max_completion_tokens_and_omits_temperature(string modelName)
  {
    const string sse =
      "data: {\"choices\":[{\"delta\":{\"content\":\"Resposta válida.\"}}]}\n\n" +
      "data: [DONE]\n\n";

    var handler = new StubHttpMessageHandler(_ =>
      new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(sse, Encoding.UTF8, "text/event-stream")
      });

    var client = CreateClient(handler, chatModel: modelName, reasoningEffort: "low");
    await foreach (var _ in client.GetStreamingResponseAsync([new AiChatMessage(AiChatRole.User, "Explique CIC 1324")]))
    {
    }

    using var doc = JsonDocument.Parse(handler.LastRequestBody!);
    Assert.True(doc.RootElement.TryGetProperty("max_completion_tokens", out var maxCompletionTokens));
    Assert.Equal(1024, maxCompletionTokens.GetInt32());
    Assert.True(doc.RootElement.TryGetProperty("reasoning_effort", out var effort));
    Assert.Equal("low", effort.GetString());
    Assert.False(doc.RootElement.TryGetProperty("max_tokens", out _));
    Assert.False(doc.RootElement.TryGetProperty("temperature", out _));
  }

  /// <summary>
  /// Garante que falhas HTTP do provedor propagam HttpRequestException com StatusCode e metadados do erro OpenAI.
  /// </summary>
  [Fact]
  public async Task Non_success_response_throws_HttpRequestException_with_provider_error_details()
  {
    const string errorJson = """
      {
        "error": {
          "message": "Unsupported parameter: 'max_tokens' is not supported with this model.",
          "type": "invalid_request_error",
          "param": "max_tokens",
          "code": "unsupported_parameter"
        }
      }
      """;

    var handler = new StubHttpMessageHandler(_ =>
      new HttpResponseMessage(HttpStatusCode.BadRequest)
      {
        Content = new StringContent(errorJson, Encoding.UTF8, "application/json")
      });

    var client = CreateClient(handler, chatModel: "gpt-4o-mini");

    var ex = await Assert.ThrowsAsync<HttpRequestException>(async () =>
    {
      await foreach (var _ in client.GetStreamingResponseAsync([new AiChatMessage(AiChatRole.User, "Teste")]))
      {
      }
    });

    Assert.Equal(HttpStatusCode.BadRequest, ex.StatusCode);
    Assert.Contains("HttpStatus=400", ex.Message);
    Assert.Contains("Type=invalid_request_error", ex.Message);
    Assert.Contains("Code=unsupported_parameter", ex.Message);
    Assert.Contains("Param=max_tokens", ex.Message);
  }

  private static OpenAiCompatibleChatClient CreateClient(
    HttpMessageHandler handler,
    string chatModel = "gpt-4o-mini",
    string reasoningEffort = "")
  {
    var factory = new SingleClientFactory(new HttpClient(handler));
    var options = new AssistantAiOptions
    {
      Provider = "openai-compatible",
      ChatModel = chatModel,
      ReasoningEffort = reasoningEffort,
      EmbeddingBaseUrl = "https://api.example.test",
      EmbeddingApiKey = "sk-test"
    };
    return new OpenAiCompatibleChatClient(factory, options);
  }

  private sealed class SingleClientFactory(HttpClient client) : IHttpClientFactory
  {
    public HttpClient CreateClient(string name) => client;
  }

  private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
  {
    public Uri? LastRequestUri { get; private set; }

    public string? LastRequestBody { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
      LastRequestUri = request.RequestUri;
      LastRequestBody = request.Content is not null
        ? await request.Content.ReadAsStringAsync(cancellationToken)
        : null;
      return responder(request);
    }
  }
}
