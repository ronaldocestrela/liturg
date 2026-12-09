using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Liturg.Modules.Assistant.Application.Options;
using Microsoft.Extensions.AI;

namespace Liturg.Modules.Assistant.Infrastructure.Ai;

/// <summary>
/// Adaptador agnóstico de <see cref="IEmbeddingGenerator{TInput, TEmbedding}"/> compatível com endpoints
/// <c>/v1/embeddings</c> (OpenAI, Azure OpenAI, Gemini OpenAI-compat e Ollama local), conforme ADR-0032 e ADR-0037.
/// </summary>
public sealed class OpenAiCompatibleEmbeddingGenerator(
  IHttpClientFactory httpClientFactory,
  AssistantAiOptions options) : IEmbeddingGenerator<string, Embedding<float>>
{
  /// <summary>
  /// Nome do cliente HTTP tipado registrado para requisições de embeddings.
  /// </summary>
  public const string HttpClientName = "AssistantEmbeddings";

  /// <inheritdoc />
  public async Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
    IEnumerable<string> values,
    EmbeddingGenerationOptions? generationOptions = null,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(values);

    var inputs = values as string[] ?? values.ToArray();
    if (inputs.Length == 0)
    {
      return new GeneratedEmbeddings<Embedding<float>>([]);
    }

    var model = !string.IsNullOrWhiteSpace(generationOptions?.ModelId)
      ? generationOptions.ModelId.Trim()
      : options.EmbeddingModel.Trim();

    if (string.IsNullOrWhiteSpace(options.EmbeddingBaseUrl) || string.IsNullOrWhiteSpace(model))
    {
      throw new InvalidOperationException("Provedor de embeddings não configurado.");
    }

    var endpoint = BuildEmbeddingsUri(options.EmbeddingBaseUrl);
    var client = httpClientFactory.CreateClient(HttpClientName);

    using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
    if (!string.IsNullOrWhiteSpace(options.EmbeddingApiKey))
    {
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.EmbeddingApiKey.Trim());
    }

    var payload = new EmbeddingsApiRequest(
      model,
      inputs,
      generationOptions?.Dimensions ?? options.EmbeddingDimensions);

    request.Content = JsonContent.Create(payload);

    using var response = await client.SendAsync(request, cancellationToken);
    response.EnsureSuccessStatusCode();

    var apiResponse = await response.Content.ReadFromJsonAsync<EmbeddingsApiResponse>(cancellationToken)
      ?? throw new InvalidOperationException("Resposta vazia do provedor de embeddings.");

    var ordered = apiResponse.Data
      .OrderBy(d => d.Index)
      .Select(d => new Embedding<float>(d.Embedding))
      .ToList();

    var result = new GeneratedEmbeddings<Embedding<float>>(ordered);
    if (apiResponse.Usage is { } usage)
    {
      result.Usage = new UsageDetails
      {
        InputTokenCount = usage.PromptTokens,
        TotalTokenCount = usage.TotalTokens ?? usage.PromptTokens
      };
    }

    return result;
  }

  /// <inheritdoc />
  public object? GetService(Type serviceType, object? serviceKey = null) =>
    serviceType == typeof(EmbeddingGeneratorMetadata)
      ? new EmbeddingGeneratorMetadata(
        providerName: string.IsNullOrWhiteSpace(options.Provider) ? "openai-compatible" : options.Provider,
        providerUri: Uri.TryCreate(options.EmbeddingBaseUrl, UriKind.Absolute, out var uri) ? uri : null,
        defaultModelId: options.EmbeddingModel,
        defaultModelDimensions: options.EmbeddingDimensions)
      : null;

  /// <inheritdoc />
  public void Dispose()
  {
  }

  private static Uri BuildEmbeddingsUri(string baseUrl)
  {
    var trimmed = baseUrl.Trim().TrimEnd('/');
    if (trimmed.EndsWith("/embeddings", StringComparison.OrdinalIgnoreCase))
    {
      return new Uri(trimmed, UriKind.Absolute);
    }

    return trimmed.EndsWith("/v1", StringComparison.OrdinalIgnoreCase)
      ? new Uri($"{trimmed}/embeddings", UriKind.Absolute)
      : new Uri($"{trimmed}/v1/embeddings", UriKind.Absolute);
  }

  private sealed record EmbeddingsApiRequest(
    [property: JsonPropertyName("model")] string Model,
    [property: JsonPropertyName("input")] string[] Input,
    [property: JsonPropertyName("dimensions")] int Dimensions);

  private sealed record EmbeddingsApiResponse(
    [property: JsonPropertyName("data")] List<EmbeddingItem> Data,
    [property: JsonPropertyName("usage")] EmbeddingsApiUsage? Usage = null);

  private sealed record EmbeddingsApiUsage(
    [property: JsonPropertyName("prompt_tokens")] long? PromptTokens,
    [property: JsonPropertyName("total_tokens")] long? TotalTokens);

  private sealed record EmbeddingItem(
    [property: JsonPropertyName("index")] int Index,
    [property: JsonPropertyName("embedding")] float[] Embedding);
}
