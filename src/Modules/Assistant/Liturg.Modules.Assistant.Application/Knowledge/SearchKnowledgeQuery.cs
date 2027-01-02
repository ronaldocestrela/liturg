using Liturg.Modules.Assistant.Application.Options;
using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.SharedKernel;
using Microsoft.Extensions.AI;

namespace Liturg.Modules.Assistant.Application.Knowledge;

/// <summary>
/// Resultado consolidado da busca híbrida em duas camadas (ADR-0033).
/// </summary>
/// <param name="Query">Consulta principal submetida à busca.</param>
/// <param name="ParsedReferences">Referências explícitas do CIC e da Bíblia identificadas na Camada 1.</param>
/// <param name="Hits">Trechos recuperados ordenados de forma determinística (exatos primeiro, depois vetoriais).</param>
/// <param name="EmbeddingTokensUsed">Quantidade de tokens consumidos na geração dos vetores de consulta (0 quando apenas Camada 1 respondeu).</param>
/// <param name="GroundingLevel">Nível de confiança dos trechos recuperados (<see cref="KnowledgeGroundingLevel"/>).</param>
public sealed record KnowledgeSearchResponse(
  string Query,
  ParsedCanonicalReferences ParsedReferences,
  IReadOnlyList<KnowledgeSearchHit> Hits,
  int EmbeddingTokensUsed = 0,
  KnowledgeGroundingLevel GroundingLevel = KnowledgeGroundingLevel.None)
{
  /// <summary>
  /// Indica se ao menos um trecho confiável foi recuperado.
  /// </summary>
  public bool HasSufficientGround => Hits.Count > 0;
}

/// <summary>
/// Caso de uso de busca híbrida (lookup exato por referência canônica + similaridade vetorial no SQL Server 2025),
/// com suporte a busca multi-consulta em lote único e dois limiares de confiança (forte e moderado).
/// </summary>
public sealed class SearchKnowledgeQuery(
  IKnowledgeSearchRepository searchRepository,
  IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
  AssistantAiOptions options)
{
  /// <summary>
  /// Executa a busca híbrida para uma única consulta com corte determinístico pelo limiar informado.
  /// </summary>
  /// <param name="queryText">Pergunta do usuário em linguagem natural.</param>
  /// <param name="topK">Quantidade máxima de trechos a retornar (usa <see cref="AssistantAiOptions.DefaultTopK"/> quando omitido).</param>
  /// <param name="minimumSimilarityOverride">Limiar opcional para sobrescrever <see cref="AssistantAiOptions.MinimumSimilarityThreshold"/>.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com os trechos recuperados ou falha previsível.</returns>
  public Task<Result<KnowledgeSearchResponse>> ExecuteAsync(
    string queryText,
    int? topK = null,
    double? minimumSimilarityOverride = null,
    CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrWhiteSpace(queryText))
    {
      return Task.FromResult(Result.Failure<KnowledgeSearchResponse>(KnowledgeErrors.InvalidSearchQuery));
    }

    var effectiveStrongThreshold = minimumSimilarityOverride ?? options.MinimumSimilarityThreshold;
    return ExecuteMultiQueryAsync(
      [queryText],
      topK,
      effectiveStrongThreshold,
      moderateSimilarityOverride: effectiveStrongThreshold,
      cancellationToken);
  }

  /// <summary>
  /// Executa a busca híbrida multi-consulta em lote único de embeddings, fundindo resultados deduplicados
  /// e classificando a confiança em dois limiares (forte vs. moderado).
  /// </summary>
  /// <param name="queries">Lista de 1 ou mais consultas (pergunta contextualizada + expansões doutrinárias).</param>
  /// <param name="topK">Quantidade máxima de trechos a retornar (usa <see cref="AssistantAiOptions.DefaultTopK"/> quando omitido).</param>
  /// <param name="minimumSimilarityOverride">Limiar forte opcional (padrão: <see cref="AssistantAiOptions.MinimumSimilarityThreshold"/>).</param>
  /// <param name="moderateSimilarityOverride">Limiar moderado opcional (padrão: <see cref="AssistantAiOptions.ModerateSimilarityThreshold"/>).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com os trechos fundidos e o <see cref="KnowledgeGroundingLevel"/> correspondente.</returns>
  public async Task<Result<KnowledgeSearchResponse>> ExecuteMultiQueryAsync(
    IReadOnlyList<string> queries,
    int? topK = null,
    double? minimumSimilarityOverride = null,
    double? moderateSimilarityOverride = null,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(queries);

    var effectiveTopK = topK ?? options.DefaultTopK;
    var effectiveStrongThreshold = minimumSimilarityOverride ?? options.MinimumSimilarityThreshold;
    var rawModerateThreshold = moderateSimilarityOverride ?? options.ModerateSimilarityThreshold;

    if (effectiveTopK <= 0
        || effectiveStrongThreshold is < 0.0 or > 1.0
        || rawModerateThreshold is < 0.0 or > 1.0)
    {
      return Result.Failure<KnowledgeSearchResponse>(KnowledgeErrors.InvalidSearchQuery);
    }

    var effectiveModerateThreshold = Math.Min(rawModerateThreshold, effectiveStrongThreshold);

    var normalizedQueries = queries
      .Where(q => !string.IsNullOrWhiteSpace(q))
      .Select(q => q.Trim())
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToArray();

    if (normalizedQueries.Length == 0)
    {
      return Result.Failure<KnowledgeSearchResponse>(KnowledgeErrors.InvalidSearchQuery);
    }

    var primaryQuery = normalizedQueries[0];
    var allCatechismRefs = new List<CatechismReferenceQuery>();
    var allBibleRefs = new List<BibleReferenceQuery>();
    var seenCatechismRefs = new HashSet<(int Start, int End)>();
    var seenBibleRefs = new HashSet<(string Book, int Chapter, int? Start, int? End)>();

    foreach (var query in normalizedQueries)
    {
      var parsed = CanonicalReferenceParser.Parse(query);
      foreach (var cicRef in parsed.CatechismReferences)
      {
        if (seenCatechismRefs.Add((cicRef.StartParagraph, cicRef.EndParagraph)))
        {
          allCatechismRefs.Add(cicRef);
        }
      }

      foreach (var bibleRef in parsed.BibleReferences)
      {
        var key = (bibleRef.BookAbbreviation.ToUpperInvariant(), bibleRef.Chapter, bibleRef.VerseStart, bibleRef.VerseEnd);
        if (seenBibleRefs.Add(key))
        {
          allBibleRefs.Add(bibleRef);
        }
      }
    }

    var mergedParsedRefs = new ParsedCanonicalReferences(allCatechismRefs, allBibleRefs);
    var exactHits = new List<KnowledgeSearchHit>();
    var exactChunkIds = new HashSet<Guid>();

    // Camada 1: Lookup exato por referência canônica com prioridade máxima.
    foreach (var cicRef in allCatechismRefs)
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
        if (exactChunkIds.Add(hit.ChunkId))
        {
          exactHits.Add(hit);
        }
      }
    }

    foreach (var bibleRef in allBibleRefs)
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
        if (exactChunkIds.Add(hit.ChunkId))
        {
          exactHits.Add(hit);
        }
      }
    }

    // Camada 2: Busca semântica vetorial em lote único quando ainda há espaço no Top-K.
    var embeddingTokensUsed = 0;
    var bestVectorHitsByChunk = new Dictionary<Guid, KnowledgeSearchHit>();

    if (exactHits.Count < effectiveTopK)
    {
      if (string.IsNullOrWhiteSpace(options.EmbeddingModel))
      {
        if (exactHits.Count > 0)
        {
          return Result.Success(
            new KnowledgeSearchResponse(
              primaryQuery,
              mergedParsedRefs,
              exactHits.Take(effectiveTopK).ToArray(),
              0,
              KnowledgeGroundingLevel.Strong));
        }

        return Result.Failure<KnowledgeSearchResponse>(KnowledgeErrors.MissingEmbeddingModel);
      }

      GeneratedEmbeddings<Embedding<float>> generated;
      try
      {
        var embeddingOptions = new EmbeddingGenerationOptions
        {
          ModelId = options.EmbeddingModel.Trim(),
          Dimensions = options.EmbeddingDimensions
        };
        generated = await embeddingGenerator.GenerateAsync(normalizedQueries, embeddingOptions, cancellationToken);
        if (generated.Count == 0)
        {
          return Result.Failure<KnowledgeSearchResponse>(KnowledgeErrors.EmbeddingProviderUnavailable);
        }

        var reportedEmbeddingTokens = generated.Usage?.InputTokenCount ?? generated.Usage?.TotalTokenCount;
        embeddingTokensUsed = reportedEmbeddingTokens is > 0
          ? (int)Math.Clamp(reportedEmbeddingTokens.Value, 0, int.MaxValue)
          : Math.Max(1, (int)Math.Ceiling(normalizedQueries.Sum(q => q.Length) / 4.0));
      }
      catch (OperationCanceledException)
      {
        throw;
      }
      catch
      {
        if (exactHits.Count > 0)
        {
          return Result.Success(
            new KnowledgeSearchResponse(
              primaryQuery,
              mergedParsedRefs,
              exactHits.Take(effectiveTopK).ToArray(),
              0,
              KnowledgeGroundingLevel.Strong));
        }

        return Result.Failure<KnowledgeSearchResponse>(KnowledgeErrors.EmbeddingProviderUnavailable);
      }

      foreach (var embedding in generated)
      {
        var queryVector = embedding.Vector;
        if (queryVector.Length != options.EmbeddingDimensions)
        {
          return Result.Failure<KnowledgeSearchResponse>(KnowledgeErrors.InvalidEmbeddingDimensions);
        }

        var vectorResult = await searchRepository.SearchByVectorAsync(
          queryVector,
          options.EmbeddingModel.Trim(),
          effectiveTopK,
          effectiveModerateThreshold,
          cancellationToken);
        if (vectorResult.IsFailure)
        {
          return Result.Failure<KnowledgeSearchResponse>(vectorResult.Error);
        }

        foreach (var hit in vectorResult.Value)
        {
          if (hit.RelevanceScore < effectiveModerateThreshold || exactChunkIds.Contains(hit.ChunkId))
          {
            continue;
          }

          if (!bestVectorHitsByChunk.TryGetValue(hit.ChunkId, out var existing)
              || hit.RelevanceScore > existing.RelevanceScore)
          {
            bestVectorHitsByChunk[hit.ChunkId] = hit;
          }
        }
      }
    }

    var strongVectorHits = bestVectorHitsByChunk.Values
      .Where(h => h.RelevanceScore >= effectiveStrongThreshold)
      .OrderByDescending(h => h.RelevanceScore)
      .ToArray();

    if (exactHits.Count > 0 || strongVectorHits.Length > 0)
    {
      var mergedStrong = exactHits
        .Concat(strongVectorHits)
        .Take(effectiveTopK)
        .ToArray();

      return Result.Success(
        new KnowledgeSearchResponse(
          primaryQuery,
          mergedParsedRefs,
          mergedStrong,
          embeddingTokensUsed,
          KnowledgeGroundingLevel.Strong));
    }

    var moderateVectorHits = bestVectorHitsByChunk.Values
      .Where(h => h.RelevanceScore >= effectiveModerateThreshold)
      .OrderByDescending(h => h.RelevanceScore)
      .Take(effectiveTopK)
      .ToArray();

    if (moderateVectorHits.Length > 0)
    {
      return Result.Success(
        new KnowledgeSearchResponse(
          primaryQuery,
          mergedParsedRefs,
          moderateVectorHits,
          embeddingTokensUsed,
          KnowledgeGroundingLevel.Moderate));
    }

    return Result.Success(
      new KnowledgeSearchResponse(
        primaryQuery,
        mergedParsedRefs,
        [],
        embeddingTokensUsed,
        KnowledgeGroundingLevel.None));
  }
}
