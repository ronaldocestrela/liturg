using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Liturg.Modules.Assistant.Application.Options;
using Microsoft.Extensions.AI;
using AiChatMessage = Microsoft.Extensions.AI.ChatMessage;
using AiChatRole = Microsoft.Extensions.AI.ChatRole;

namespace Liturg.Modules.Assistant.Infrastructure.Ai;

/// <summary>
/// Adaptador agnóstico de <see cref="IChatClient"/> compatível com endpoints <c>/v1/chat/completions</c>
/// (OpenAI, Azure OpenAI, Gemini OpenAI-compat e Ollama local), com suporte a streaming SSE (ADR-0032 / ADR-0038).
/// </summary>
public sealed class OpenAiCompatibleChatClient(
  IHttpClientFactory httpClientFactory,
  AssistantAiOptions options) : IChatClient
{
  /// <summary>
  /// Nome do cliente HTTP tipado registrado para requisições de geração conversacional.
  /// </summary>
  public const string HttpClientName = "AssistantChat";

  private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
  {
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
  };

  /// <inheritdoc />
  public async Task<ChatResponse> GetResponseAsync(
    IEnumerable<AiChatMessage> messages,
    ChatOptions? chatOptions = null,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(messages);

    using var request = BuildHttpRequest(messages, chatOptions, stream: false);
    var client = httpClientFactory.CreateClient(HttpClientName);

    using var response = await client.SendAsync(request, cancellationToken);
    response.EnsureSuccessStatusCode();

    var apiResponse = await response.Content.ReadFromJsonAsync<ChatCompletionsResponse>(SerializerOptions, cancellationToken)
      ?? throw new InvalidOperationException("Resposta vazia do provedor de chat.");

    var text = apiResponse.Choices?.FirstOrDefault()?.Message?.Content ?? string.Empty;
    var chatResponse = new ChatResponse(new AiChatMessage(AiChatRole.Assistant, text));

    if (apiResponse.Usage is not null)
    {
      chatResponse.Usage = new UsageDetails
      {
        InputTokenCount = apiResponse.Usage.PromptTokens,
        OutputTokenCount = apiResponse.Usage.CompletionTokens,
        TotalTokenCount = apiResponse.Usage.TotalTokens
      };
    }

    return chatResponse;
  }

  /// <inheritdoc />
  public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
    IEnumerable<AiChatMessage> messages,
    ChatOptions? chatOptions = null,
    [EnumeratorCancellation] CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(messages);

    using var request = BuildHttpRequest(messages, chatOptions, stream: true);
    var client = httpClientFactory.CreateClient(HttpClientName);

    using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
    response.EnsureSuccessStatusCode();

    await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
    using var reader = new StreamReader(stream);

    while (!cancellationToken.IsCancellationRequested)
    {
      var line = await reader.ReadLineAsync(cancellationToken);
      if (line is null)
      {
        break;
      }

      if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
      {
        continue;
      }

      var data = line["data:".Length..].Trim();
      if (string.Equals(data, "[DONE]", StringComparison.Ordinal))
      {
        break;
      }

      ChatCompletionsChunk? chunk;
      try
      {
        chunk = JsonSerializer.Deserialize<ChatCompletionsChunk>(data, SerializerOptions);
      }
      catch (JsonException)
      {
        continue;
      }

      if (chunk is null)
      {
        continue;
      }

      var deltaText = chunk.Choices?.FirstOrDefault()?.Delta?.Content;
      if (!string.IsNullOrEmpty(deltaText))
      {
        yield return new ChatResponseUpdate(AiChatRole.Assistant, deltaText);
      }

      if (chunk.Usage is not null)
      {
        yield return new ChatResponseUpdate
        {
          Contents =
          [
            new UsageContent(
              new UsageDetails
              {
                InputTokenCount = chunk.Usage.PromptTokens,
                OutputTokenCount = chunk.Usage.CompletionTokens,
                TotalTokenCount = chunk.Usage.TotalTokens
              })
          ]
        };
      }
    }
  }

  /// <inheritdoc />
  public object? GetService(Type serviceType, object? serviceKey = null) =>
    serviceType == typeof(ChatClientMetadata)
      ? new ChatClientMetadata(
        providerName: string.IsNullOrWhiteSpace(options.Provider) ? "openai-compatible" : options.Provider,
        providerUri: Uri.TryCreate(ResolveBaseUrl(), UriKind.Absolute, out var uri) ? uri : null,
        defaultModelId: options.ChatModel)
      : null;

  /// <inheritdoc />
  public void Dispose()
  {
  }

  private HttpRequestMessage BuildHttpRequest(
    IEnumerable<AiChatMessage> messages,
    ChatOptions? chatOptions,
    bool stream)
  {
    var baseUrl = ResolveBaseUrl();
    var model = !string.IsNullOrWhiteSpace(chatOptions?.ModelId)
      ? chatOptions.ModelId.Trim()
      : options.ChatModel.Trim();

    if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(model))
    {
      throw new InvalidOperationException("Provedor de chat do Assistente não configurado.");
    }

    var endpoint = BuildChatCompletionsUri(baseUrl);
    var request = new HttpRequestMessage(HttpMethod.Post, endpoint);

    var apiKey = ResolveApiKey();
    if (!string.IsNullOrWhiteSpace(apiKey))
    {
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
    }

    var mappedMessages = messages
      .Select(m => new ChatCompletionMessagePayload(MapRole(m.Role), m.Text ?? string.Empty))
      .ToArray();

    var payload = new ChatCompletionsRequest(
      model,
      mappedMessages,
      chatOptions?.Temperature ?? options.ChatTemperature,
      chatOptions?.MaxOutputTokens ?? options.ChatMaxOutputTokens,
      stream,
      stream ? new StreamOptionsPayload(true) : null);

    request.Content = JsonContent.Create(payload, options: SerializerOptions);
    return request;
  }

  private string ResolveBaseUrl() =>
    !string.IsNullOrWhiteSpace(options.ChatBaseUrl)
      ? options.ChatBaseUrl.Trim()
      : options.EmbeddingBaseUrl.Trim();

  private string ResolveApiKey() =>
    !string.IsNullOrWhiteSpace(options.ChatApiKey)
      ? options.ChatApiKey.Trim()
      : options.EmbeddingApiKey.Trim();

  private static string MapRole(AiChatRole role)
  {
    if (role == AiChatRole.System)
    {
      return "system";
    }

    if (role == AiChatRole.Assistant)
    {
      return "assistant";
    }

    return "user";
  }

  private static Uri BuildChatCompletionsUri(string baseUrl)
  {
    var trimmed = baseUrl.Trim().TrimEnd('/');
    if (trimmed.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
    {
      return new Uri(trimmed, UriKind.Absolute);
    }

    return trimmed.EndsWith("/v1", StringComparison.OrdinalIgnoreCase)
      ? new Uri($"{trimmed}/chat/completions", UriKind.Absolute)
      : new Uri($"{trimmed}/v1/chat/completions", UriKind.Absolute);
  }

  private sealed record ChatCompletionsRequest(
    [property: JsonPropertyName("model")] string Model,
    [property: JsonPropertyName("messages")] ChatCompletionMessagePayload[] Messages,
    [property: JsonPropertyName("temperature")] float? Temperature,
    [property: JsonPropertyName("max_tokens")] int? MaxTokens,
    [property: JsonPropertyName("stream")] bool Stream,
    [property: JsonPropertyName("stream_options")] StreamOptionsPayload? StreamOptions);

  private sealed record StreamOptionsPayload(
    [property: JsonPropertyName("include_usage")] bool IncludeUsage);

  private sealed record ChatCompletionMessagePayload(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("content")] string Content);

  private sealed record ChatCompletionsResponse(
    [property: JsonPropertyName("choices")] List<ChatChoice>? Choices,
    [property: JsonPropertyName("usage")] ChatUsage? Usage);

  private sealed record ChatChoice(
    [property: JsonPropertyName("message")] ChatChoiceMessage? Message);

  private sealed record ChatChoiceMessage(
    [property: JsonPropertyName("content")] string? Content);

  private sealed record ChatCompletionsChunk(
    [property: JsonPropertyName("choices")] List<ChatChunkChoice>? Choices,
    [property: JsonPropertyName("usage")] ChatUsage? Usage);

  private sealed record ChatChunkChoice(
    [property: JsonPropertyName("delta")] ChatChunkDelta? Delta);

  private sealed record ChatChunkDelta(
    [property: JsonPropertyName("content")] string? Content);

  private sealed record ChatUsage(
    [property: JsonPropertyName("prompt_tokens")] long PromptTokens,
    [property: JsonPropertyName("completion_tokens")] long CompletionTokens,
    [property: JsonPropertyName("total_tokens")] long TotalTokens);
}
