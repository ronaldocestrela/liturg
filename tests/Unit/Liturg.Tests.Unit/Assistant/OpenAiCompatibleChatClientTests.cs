using System.Net;
using System.Text;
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

  private static OpenAiCompatibleChatClient CreateClient(HttpMessageHandler handler)
  {
    var factory = new SingleClientFactory(new HttpClient(handler));
    var options = new AssistantAiOptions
    {
      Provider = "openai-compatible",
      ChatModel = "gpt-4o-mini",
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

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
      LastRequestUri = request.RequestUri;
      return Task.FromResult(responder(request));
    }
  }
}
