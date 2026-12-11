using Liturg.Modules.Assistant.Application.Knowledge;
using Liturg.Modules.Assistant.Application.Options;
using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.SharedKernel;
using Microsoft.Extensions.AI;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Valida o pipeline idempotente de ingestão em lotes (IngestKnowledgeCorpusCommand).
/// </summary>
public sealed class IngestKnowledgeCorpusCommandTests
{
  [Fact]
  public async Task ExecuteAsync_is_idempotent_and_skips_embedding_calls_when_hashes_are_unchanged()
  {
    var repository = new InMemoryKnowledgeChunkRepository();
    var generator = new DeterministicTestEmbeddingGenerator(dimensions: 1536);
    var options = new AssistantAiOptions { EmbeddingModel = "test-embed-v1", EmbeddingDimensions = 1536, IngestionBatchSize = 2 };
    var command = new IngestKnowledgeCorpusCommand(repository, generator, options, TimeProvider.System);

    var request = new IngestKnowledgeCorpusRequest(
      Catechism: new CatechismCorpusDocument(
        "cic-v1",
        "CIC Teste",
        "Licença Teste",
        [
          new CatechismParagraphDocument(1324, "Parte II", "Seção II", "Cap I", "Art 3", "A Eucaristia é fonte e ápice."),
          new CatechismParagraphDocument(1416, "Parte II", "Seção II", "Cap I", "Art 3", "A comunhão une ao Senhor.")
        ]),
      Bible: new BibleCorpusDocument(
        "biblia-v1",
        "Bíblia Teste",
        "Licença Teste",
        [
          new BibleBookDocument(
            "Jo",
            [new BibleChapterDocument(6, [new BibleVerseDocument(51, "Eu sou o pão vivo descido do céu.")])])
        ]));

    // 1ª execução: insere os 3 chunks.
    var first = await command.ExecuteAsync(request);
    Assert.True(first.IsSuccess);
    Assert.Equal(3, first.Value.TotalDrafts);
    Assert.Equal(3, first.Value.InsertedOrUpdated);
    Assert.Equal(0, first.Value.SkippedUnchanged);
    Assert.Equal(3, generator.TotalInputsEmbedded);

    // 2ª execução idêntica: pula 100% sem chamar o provedor de embeddings.
    var second = await command.ExecuteAsync(request);
    Assert.True(second.IsSuccess);
    Assert.Equal(3, second.Value.TotalDrafts);
    Assert.Equal(0, second.Value.InsertedOrUpdated);
    Assert.Equal(3, second.Value.SkippedUnchanged);
    Assert.Equal(3, generator.TotalInputsEmbedded);
  }

  [Fact]
  public async Task ExecuteAsync_dry_run_does_not_call_embedding_generator_or_write_to_repository()
  {
    var repository = new InMemoryKnowledgeChunkRepository();
    var generator = new DeterministicTestEmbeddingGenerator(dimensions: 1536);
    var options = new AssistantAiOptions { EmbeddingModel = "test-embed-v1", EmbeddingDimensions = 1536 };
    var command = new IngestKnowledgeCorpusCommand(repository, generator, options, TimeProvider.System);

    var request = new IngestKnowledgeCorpusRequest(
      Catechism: new CatechismCorpusDocument(
        "cic-v1",
        "CIC Teste",
        "Licença Teste",
        [new CatechismParagraphDocument(1, "Prólogo", null, null, null, "Deus, infinitamente perfeito.")]),
      DryRun: true);

    var result = await command.ExecuteAsync(request);

    Assert.True(result.IsSuccess);
    Assert.True(result.Value.DryRun);
    Assert.Equal(1, result.Value.InsertedOrUpdated);
    Assert.Equal(0, generator.TotalInputsEmbedded);
    Assert.Equal(0, await repository.CountAsync());
  }

  [Fact]
  public async Task ExecuteAsync_returns_failure_when_embedding_dimension_does_not_match_adr_0033()
  {
    var repository = new InMemoryKnowledgeChunkRepository();
    var generator = new DeterministicTestEmbeddingGenerator(dimensions: 768);
    var options = new AssistantAiOptions { EmbeddingModel = "test-embed-v1", EmbeddingDimensions = 1536 };
    var command = new IngestKnowledgeCorpusCommand(repository, generator, options, TimeProvider.System);

    var request = new IngestKnowledgeCorpusRequest(
      Catechism: new CatechismCorpusDocument(
        "cic-v1",
        "CIC Teste",
        "Licença Teste",
        [new CatechismParagraphDocument(1, "Prólogo", null, null, null, "Deus, infinitamente perfeito.")]));

    var result = await command.ExecuteAsync(request);

    Assert.True(result.IsFailure);
    Assert.Equal(KnowledgeErrors.InvalidEmbeddingDimensions.Code, result.Error.Code);
  }

  [Fact]
  public async Task ExecuteAsync_prunes_obsolete_chunks_when_requested()
  {
    var repository = new InMemoryKnowledgeChunkRepository();
    var generator = new DeterministicTestEmbeddingGenerator(dimensions: 1536);
    var options = new AssistantAiOptions { EmbeddingModel = "test-embed-v1", EmbeddingDimensions = 1536 };
    var command = new IngestKnowledgeCorpusCommand(repository, generator, options, TimeProvider.System);

    var initial = new IngestKnowledgeCorpusRequest(
      Catechism: new CatechismCorpusDocument(
        "cic-v1",
        "CIC Teste",
        "Licença",
        [
          new CatechismParagraphDocument(1, null, null, null, null, "Parágrafo 1."),
          new CatechismParagraphDocument(2, null, null, null, null, "Parágrafo 2.")
        ]));
    Assert.True((await command.ExecuteAsync(initial)).IsSuccess);

    var updated = new IngestKnowledgeCorpusRequest(
      Catechism: new CatechismCorpusDocument(
        "cic-v1",
        "CIC Teste",
        "Licença",
        [new CatechismParagraphDocument(1, null, null, null, null, "Parágrafo 1.")]),
      PruneObsolete: true);

    var result = await command.ExecuteAsync(updated);

    Assert.True(result.IsSuccess);
    Assert.Equal(0, result.Value.InsertedOrUpdated);
    Assert.Equal(1, result.Value.SkippedUnchanged);
    Assert.Equal(1, result.Value.DeletedObsolete);
    Assert.Equal(1, await repository.CountAsync());
  }

  private sealed class InMemoryKnowledgeChunkRepository : IKnowledgeChunkRepository
  {
    private readonly Dictionary<(KnowledgeSourceType, string, string), KnowledgeChunk> _store = [];

    public Task<IReadOnlyDictionary<string, string>> GetExistingHashesAsync(
      KnowledgeSourceType sourceType,
      string corpusVersion,
      string embeddingModel,
      CancellationToken cancellationToken = default)
    {
      IReadOnlyDictionary<string, string> hashes = _store.Values
        .Where(c => c.SourceType == sourceType && c.CorpusVersion == corpusVersion && c.EmbeddingModel == embeddingModel)
        .ToDictionary(c => c.ChunkKey, c => c.ContentHash, StringComparer.Ordinal);
      return Task.FromResult(hashes);
    }

    public Task<Result<int>> UpsertBatchAsync(
      IReadOnlyList<KnowledgeChunk> chunks,
      CancellationToken cancellationToken = default)
    {
      foreach (var chunk in chunks)
      {
        _store[(chunk.SourceType, chunk.CorpusVersion, chunk.ChunkKey)] = chunk;
      }

      return Task.FromResult(Result.Success(chunks.Count));
    }

    public Task<Result<int>> DeleteObsoleteAsync(
      KnowledgeSourceType sourceType,
      string corpusVersion,
      IReadOnlyCollection<string> activeChunkKeys,
      CancellationToken cancellationToken = default)
    {
      var active = activeChunkKeys.ToHashSet(StringComparer.Ordinal);
      var toDelete = _store.Keys
        .Where(k => k.Item1 == sourceType && k.Item2 == corpusVersion && !active.Contains(k.Item3))
        .ToArray();

      foreach (var key in toDelete)
      {
        _store.Remove(key);
      }

      return Task.FromResult(Result.Success(toDelete.Length));
    }

    public Task<int> CountAsync(KnowledgeSourceType? sourceType = null, CancellationToken cancellationToken = default) =>
      Task.FromResult(sourceType is null ? _store.Count : _store.Values.Count(c => c.SourceType == sourceType));
  }

  internal sealed class DeterministicTestEmbeddingGenerator(int dimensions)
    : IEmbeddingGenerator<string, Embedding<float>>
  {
    public int TotalInputsEmbedded { get; private set; }

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
      IEnumerable<string> values,
      EmbeddingGenerationOptions? options = null,
      CancellationToken cancellationToken = default)
    {
      var list = new List<Embedding<float>>();
      foreach (var value in values)
      {
        TotalInputsEmbedded++;
        var vector = new float[dimensions];
        vector[0] = 1.0f;
        vector[1] = (value.Length % 17) / 17.0f;
        list.Add(new Embedding<float>(vector));
      }

      return Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(list));
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
  }
}
