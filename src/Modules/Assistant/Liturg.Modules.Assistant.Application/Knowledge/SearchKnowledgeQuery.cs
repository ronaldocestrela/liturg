using Liturg.Modules.Assistant.Application.Options;
using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.SharedKernel;
using Microsoft.Extensions.AI;

namespace Liturg.Modules.Assistant.Application.Knowledge;

/// <summary>
/// Resultado consolidado da busca híbrida em duas camadas (ADR-0033).
/// </summary>
/// <param name="Query">Pergunta original submetida à busca.</param>
/// <param name="ParsedReferences">Referências explícitas do CIC e da Bíblia identificadas na Camada 1.</param>
/// <param name="Hits">Trechos recuperados ordenados de forma determinística (exatos primeiro, depois vetoriais acima do limiar).</param>
/// <param name="EmbeddingTokensUsed">Quantidade de tokens consumidos na geração do vetor de consulta (0 quando apenas Camada 1 respondeu).</param>
public sealed record KnowledgeSearchResponse(
  string Query,
  ParsedCanonicalReferences ParsedReferences,
  IReadOnlyList<KnowledgeSearchHit> Hits,
  int EmbeddingTokensUsed = 0)
{
  /// <summary>
  /// Indica se ao menos um trecho confiável foi recuperado (quando <c>false</c>, o assistente deve abster-se no modo fail-closed).
  /// </summary>
  public bool HasSufficientGround => Hits.Count > 0;
}

/// <summary>
/// Caso de uso de busca híbrida (lookup exato por referência canônica + similaridade vetorial no SQL Server 2025).
/// </summary>
public sealed class SearchKnowledgeQuery(
  IKnowledgeSearchRepository searchRepository,
  IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
  AssistantAiOptions options)
{
  /// <summary>
  /// Executa a busca híbrida em duas camadas com fusão determinística e corte por limiar de similaridade.
  /// </summary>
  /// <param name="queryText">Pergunta do usuário em linguagem natural.</param>
  /// <param name="topK">Quantidade máxima de trechos a retornar (usa <see cref="AssistantAiOptions.DefaultTopK"/> quando omitido).</param>
  /// <param name="minimumSimilarityOverride">Limiar opcional para sobrescrever <see cref="AssistantAiOptions.MinimumSimilarityThreshold"/>.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com os trechos recuperados ou falha previsível.</returns>
  public async Task<Result<KnowledgeSearchResponse>> ExecuteAsync(
    string queryText,
    int? topK = null,
    double? minimumSimilarityOverride = null,
    CancellationToken cancellationToken = default)
  {
    var effectiveTopK = topK ?? options.DefaultTopK;
    var effectiveThreshold = minimumSimilarityOverride ?? options.MinimumSimilarityThreshold;

    if (string.IsNullOrWhiteSpace(queryText) || effectiveTopK <= 0 || effectiveThreshold is < 0.0 or > 1.0)
    {
      return Result.Failure<KnowledgeSearchResponse>(KnowledgeErrors.InvalidSearchQuery);
    }

    var trimmedQuery = queryText.Trim();
    var parsed = CanonicalReferenceParser.Parse(trimmedQuery);

    var merged = new List<KnowledgeSearchHit>();
    var seenChunkIds = new HashSet<Guid>();

    // Camada 1: Lookup exato por referência canônica com prioridade máxima.
    foreach (var cicRef in parsed.CatechismReferences)
    {
      var cicResult = await searchRepository.FindByCatechismParagraphsAsync(
        cicRef.StartParagraph,
        cicRef.EndParagraph,
        cancellationToken);
      if (cicResult.IsFailure)
      {
        return Result.Failure<KnowledgeSearchResponse>(cicResult.Error);
      }

      foreach (var hit in cicResult.Value)
      {
        if (seenChunkIds.Add(hit.ChunkId))
        {
          merged.Add(hit);
        }
      }
    }

    foreach (var bibleRef in parsed.BibleReferences)
    {
      var bibleResult = await searchRepository.FindByBibleReferenceAsync(
        bibleRef.BookAbbreviation,
        bibleRef.Chapter,
        bibleRef.VerseStart,
        bibleRef.VerseEnd,
        cancellationToken);
      if (bibleResult.IsFailure)
      {
        return Result.Failure<KnowledgeSearchResponse>(bibleResult.Error);
      }

      foreach (var hit in bibleResult.Value)
      {
        if (seenChunkIds.Add(hit.ChunkId))
        {
          merged.Add(hit);
        }
      }
    }

    // Camada 2: Busca semântica vetorial quando ainda há espaço no Top-K ou não houve lookup suficiente.
    var embeddingTokensUsed = 0;
    if (merged.Count < effectiveTopK)
    {
      if (string.IsNullOrWhiteSpace(options.EmbeddingModel))
      {
        // Se já recuperamos referências exatas suficientes, retornamos sem exigir provedor vetorial.
        if (merged.Count > 0)
        {
          return Result.Success(new KnowledgeSearchResponse(trimmedQuery, parsed, merged.Take(effectiveTopK).ToArray()));
        }

        return Result.Failure<KnowledgeSearchResponse>(KnowledgeErrors.MissingEmbeddingModel);
      }

      ReadOnlyMemory<float> queryVector;
      try
      {
        var embeddingOptions = new EmbeddingGenerationOptions
        {
          ModelId = options.EmbeddingModel.Trim(),
          Dimensions = options.EmbeddingDimensions
        };
        var generated = await embeddingGenerator.GenerateAsync([trimmedQuery], embeddingOptions, cancellationToken);
        if (generated.Count == 0)
        {
          return Result.Failure<KnowledgeSearchResponse>(KnowledgeErrors.EmbeddingProviderUnavailable);
        }

        var reportedEmbeddingTokens = generated.Usage?.InputTokenCount ?? generated.Usage?.TotalTokenCount;
        embeddingTokensUsed = reportedEmbeddingTokens is > 0
          ? (int)Math.Clamp(reportedEmbeddingTokens.Value, 0, int.MaxValue)
          : Math.Max(1, (int)Math.Ceiling(trimmedQuery.Length / 4.0));

        queryVector = generated[0].Vector;
      }
      catch (OperationCanceledException)
      {
        throw;
      }
      catch
      {
        // Se a Camada 1 já recuperou referências exatas, preserva o resultado determinístico em vez de falhar.
        if (merged.Count > 0)
        {
          return Result.Success(new KnowledgeSearchResponse(trimmedQuery, parsed, merged.Take(effectiveTopK).ToArray()));
        }

        return Result.Failure<KnowledgeSearchResponse>(KnowledgeErrors.EmbeddingProviderUnavailable);
      }

      if (queryVector.Length != options.EmbeddingDimensions)
      {
        return Result.Failure<KnowledgeSearchResponse>(KnowledgeErrors.InvalidEmbeddingDimensions);
      }

      var vectorResult = await searchRepository.SearchByVectorAsync(
        queryVector,
        options.EmbeddingModel.Trim(),
        effectiveTopK,
        effectiveThreshold,
        cancellationToken);
      if (vectorResult.IsFailure)
      {
        return Result.Failure<KnowledgeSearchResponse>(vectorResult.Error);
      }

      foreach (var hit in vectorResult.Value.OrderByDescending(h => h.RelevanceScore))
      {
        if (hit.RelevanceScore < effectiveThreshold)
        {
          continue;
        }

        if (seenChunkIds.Add(hit.ChunkId))
        {
          merged.Add(hit);
        }

        if (merged.Count >= effectiveTopK)
        {
          break;
        }
      }
    }

    return Result.Success(
      new KnowledgeSearchResponse(trimmedQuery, parsed, merged.Take(effectiveTopK).ToArray(), embeddingTokensUsed));
  }
}
