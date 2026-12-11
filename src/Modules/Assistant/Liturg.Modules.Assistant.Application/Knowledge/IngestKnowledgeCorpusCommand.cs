using Liturg.Modules.Assistant.Application.Options;
using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.SharedKernel;
using Microsoft.Extensions.AI;

namespace Liturg.Modules.Assistant.Application.Knowledge;

/// <summary>
/// Requisição de execução do pipeline idempotente de ingestão de conhecimento no SQL Server 2025.
/// </summary>
/// <param name="Catechism">Documento opcional do Catecismo da Igreja Católica.</param>
/// <param name="Bible">Documento opcional da Bíblia Católica Apostólica Romana.</param>
/// <param name="BibleChunkingOptions">Opções de janelamento de versículos (padrão ADR-0033: 6 versículos, overlap 2).</param>
/// <param name="DryRun">Quando <c>true</c>, calcula o plano de alterações sem chamar o provedor de embeddings nem gravar no banco.</param>
/// <param name="PruneObsolete">Quando <c>true</c>, remove do banco os chunks obsoletos da mesma fonte e versão que não existem mais na entrada.</param>
public sealed record IngestKnowledgeCorpusRequest(
  CatechismCorpusDocument? Catechism = null,
  BibleCorpusDocument? Bible = null,
  BibleChunkingOptions? BibleChunkingOptions = null,
  bool DryRun = false,
  bool PruneObsolete = false);

/// <summary>
/// Relatório consolidado da execução do pipeline idempotente de ingestão.
/// </summary>
/// <param name="DryRun">Indica se a execução foi apenas uma simulação.</param>
/// <param name="TotalDrafts">Total de chunks gerados a partir das fontes de entrada.</param>
/// <param name="InsertedOrUpdated">Quantidade de chunks novos ou modificados vetorizados e persistidos (ou planejados em dry-run).</param>
/// <param name="SkippedUnchanged">Quantidade de chunks pulados por já estarem atualizados com o mesmo hash e modelo de embedding.</param>
/// <param name="DeletedObsolete">Quantidade de chunks obsoletos removidos (ou elegíveis para remoção em dry-run).</param>
/// <param name="EmbeddingModel">Identificador do modelo de embedding utilizado.</param>
public sealed record KnowledgeIngestionReport(
  bool DryRun,
  int TotalDrafts,
  int InsertedOrUpdated,
  int SkippedUnchanged,
  int DeletedObsolete,
  string EmbeddingModel);

/// <summary>
/// Caso de uso responsável por executar a ingestão idempotente da Bíblia Católica e do CIC no SQL Server 2025.
/// </summary>
public sealed class IngestKnowledgeCorpusCommand(
  IKnowledgeChunkRepository chunkRepository,
  IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
  AssistantAiOptions options,
  TimeProvider timeProvider)
{
  /// <summary>
  /// Processa os documentos fornecidos, gera embeddings apenas para trechos novos ou alterados e persiste em lotes.
  /// </summary>
  /// <param name="request">Parâmetros e documentos da ingestão.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com o relatório de ingestão ou falha previsível.</returns>
  public async Task<Result<KnowledgeIngestionReport>> ExecuteAsync(
    IngestKnowledgeCorpusRequest request,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(request);

    if (request.Catechism is null && request.Bible is null)
    {
      return Result.Failure<KnowledgeIngestionReport>(KnowledgeErrors.EmptyContent);
    }

    if (string.IsNullOrWhiteSpace(options.EmbeddingModel))
    {
      return Result.Failure<KnowledgeIngestionReport>(KnowledgeErrors.MissingEmbeddingModel);
    }

    var embeddingModel = options.EmbeddingModel.Trim();
    var batchSize = Math.Max(1, options.IngestionBatchSize);
    var totalDrafts = 0;
    var insertedOrUpdated = 0;
    var skippedUnchanged = 0;
    var deletedObsolete = 0;

    if (request.Catechism is not null)
    {
      var cicDrafts = CatechismChunker.Chunk(
        request.Catechism.CorpusVersion,
        request.Catechism.ToDomainInputs());
      if (cicDrafts.IsFailure)
      {
        return Result.Failure<KnowledgeIngestionReport>(cicDrafts.Error);
      }

      var cicResult = await ProcessSourceAsync(
        KnowledgeSourceType.Catechism,
        request.Catechism.CorpusVersion.Trim(),
        embeddingModel,
        cicDrafts.Value,
        batchSize,
        request.DryRun,
        request.PruneObsolete,
        cancellationToken);
      if (cicResult.IsFailure)
      {
        return Result.Failure<KnowledgeIngestionReport>(cicResult.Error);
      }

      totalDrafts += cicDrafts.Value.Count;
      insertedOrUpdated += cicResult.Value.InsertedOrUpdated;
      skippedUnchanged += cicResult.Value.SkippedUnchanged;
      deletedObsolete += cicResult.Value.DeletedObsolete;
    }

    if (request.Bible is not null)
    {
      var bibleDrafts = BibleChunker.Chunk(
        request.Bible.CorpusVersion,
        request.Bible.ToDomainInputs(),
        request.BibleChunkingOptions ?? BibleChunkingOptions.Default);
      if (bibleDrafts.IsFailure)
      {
        return Result.Failure<KnowledgeIngestionReport>(bibleDrafts.Error);
      }

      var bibleResult = await ProcessSourceAsync(
        KnowledgeSourceType.Bible,
        request.Bible.CorpusVersion.Trim(),
        embeddingModel,
        bibleDrafts.Value,
        batchSize,
        request.DryRun,
        request.PruneObsolete,
        cancellationToken);
      if (bibleResult.IsFailure)
      {
        return Result.Failure<KnowledgeIngestionReport>(bibleResult.Error);
      }

      totalDrafts += bibleDrafts.Value.Count;
      insertedOrUpdated += bibleResult.Value.InsertedOrUpdated;
      skippedUnchanged += bibleResult.Value.SkippedUnchanged;
      deletedObsolete += bibleResult.Value.DeletedObsolete;
    }

    return Result.Success(
      new KnowledgeIngestionReport(
        request.DryRun,
        totalDrafts,
        insertedOrUpdated,
        skippedUnchanged,
        deletedObsolete,
        embeddingModel));
  }

  private async Task<Result<(int InsertedOrUpdated, int SkippedUnchanged, int DeletedObsolete)>> ProcessSourceAsync(
    KnowledgeSourceType sourceType,
    string corpusVersion,
    string embeddingModel,
    IReadOnlyList<KnowledgeChunkDraft> drafts,
    int batchSize,
    bool dryRun,
    bool pruneObsolete,
    CancellationToken cancellationToken)
  {
    var existingHashes = await chunkRepository.GetExistingHashesAsync(
      sourceType,
      corpusVersion,
      embeddingModel,
      cancellationToken);

    var toProcess = new List<KnowledgeChunkDraft>();
    var skipped = 0;

    foreach (var draft in drafts)
    {
      if (existingHashes.TryGetValue(draft.ChunkKey, out var existingHash) &&
        string.Equals(existingHash, draft.ContentHash, StringComparison.Ordinal))
      {
        skipped++;
        continue;
      }

      toProcess.Add(draft);
    }

    var activeKeys = drafts.Select(d => d.ChunkKey).ToHashSet(StringComparer.Ordinal);
    var obsoleteCount = pruneObsolete
      ? existingHashes.Keys.Count(k => !activeKeys.Contains(k))
      : 0;

    if (dryRun)
    {
      return Result.Success((toProcess.Count, skipped, obsoleteCount));
    }

    var processedCount = 0;
    var embeddingOptions = new EmbeddingGenerationOptions
    {
      ModelId = embeddingModel,
      Dimensions = options.EmbeddingDimensions
    };

    for (var offset = 0; offset < toProcess.Count; offset += batchSize)
    {
      var count = Math.Min(batchSize, toProcess.Count - offset);
      var batchDrafts = toProcess.GetRange(offset, count);
      var inputs = batchDrafts.Select(d => d.BuildEmbeddingInput()).ToArray();

      GeneratedEmbeddings<Embedding<float>> generated;
      try
      {
        generated = await embeddingGenerator.GenerateAsync(inputs, embeddingOptions, cancellationToken);
      }
      catch (OperationCanceledException)
      {
        throw;
      }
      catch
      {
        return Result.Failure<(int, int, int)>(KnowledgeErrors.EmbeddingProviderUnavailable);
      }

      if (generated.Count != batchDrafts.Count)
      {
        return Result.Failure<(int, int, int)>(KnowledgeErrors.EmbeddingProviderUnavailable);
      }

      var nowUtc = timeProvider.GetUtcNow();
      var chunksToPersist = new List<KnowledgeChunk>(batchDrafts.Count);
      for (var i = 0; i < batchDrafts.Count; i++)
      {
        var created = KnowledgeChunk.Create(
          batchDrafts[i],
          embeddingModel,
          generated[i].Vector,
          options.EmbeddingDimensions,
          nowUtc);
        if (created.IsFailure)
        {
          return Result.Failure<(int, int, int)>(created.Error);
        }

        chunksToPersist.Add(created.Value);
      }

      var upsertResult = await chunkRepository.UpsertBatchAsync(chunksToPersist, cancellationToken);
      if (upsertResult.IsFailure)
      {
        return Result.Failure<(int, int, int)>(upsertResult.Error);
      }

      processedCount += upsertResult.Value;
    }

    var deleted = 0;
    if (pruneObsolete)
    {
      var deleteResult = await chunkRepository.DeleteObsoleteAsync(
        sourceType,
        corpusVersion,
        activeKeys,
        cancellationToken);
      if (deleteResult.IsFailure)
      {
        return Result.Failure<(int, int, int)>(deleteResult.Error);
      }

      deleted = deleteResult.Value;
    }

    return Result.Success((processedCount, skipped, deleted));
  }
}
