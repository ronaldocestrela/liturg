using Liturg.Modules.Assistant.Application.Knowledge;
using Liturg.Modules.Assistant.Application.Options;
using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Valida a busca híbrida em duas camadas (lookup exato + vetorial) e o corte fail-closed (ADR-0033).
/// </summary>
public sealed class SearchKnowledgeQueryTests
{
  [Fact]
  public async Task ExecuteAsync_prioritizes_exact_reference_and_deduplicates_vector_results()
  {
    var cicId = Guid.NewGuid();
    var vecOnlyId = Guid.NewGuid();
    var belowThresholdId = Guid.NewGuid();

    var repo = new StubKnowledgeSearchRepository
    {
      CatechismHits =
      [
        new KnowledgeSearchHit(cicId, KnowledgeSourceType.Catechism, "cic:1324", "CIC, n. 1324", "A Eucaristia é fonte e ápice.", 1.0, KnowledgeMatchKind.ExactReference)
      ],
      VectorHits =
      [
        new KnowledgeSearchHit(cicId, KnowledgeSourceType.Catechism, "cic:1324", "CIC, n. 1324", "A Eucaristia é fonte e ápice.", 0.91, KnowledgeMatchKind.SemanticVector),
        new KnowledgeSearchHit(vecOnlyId, KnowledgeSourceType.Bible, "biblia:Jo:6:51-56", "Jo 6,51-56", "Eu sou o pão vivo.", 0.84, KnowledgeMatchKind.SemanticVector),
        new KnowledgeSearchHit(belowThresholdId, KnowledgeSourceType.Bible, "biblia:Gn:1:1-6", "Gn 1,1-6", "No princípio...", 0.50, KnowledgeMatchKind.SemanticVector)
      ]
    };

    var query = new SearchKnowledgeQuery(
      repo,
      new IngestKnowledgeCorpusCommandTests.DeterministicTestEmbeddingGenerator(1536),
      new AssistantAiOptions { EmbeddingModel = "test-embed-v1", EmbeddingDimensions = 1536, MinimumSimilarityThreshold = 0.72, DefaultTopK = 6 });

    var result = await query.ExecuteAsync("O que diz o CIC 1324 sobre a Eucaristia?");

    Assert.True(result.IsSuccess);
    Assert.True(result.Value.HasSufficientGround);
    Assert.Equal(2, result.Value.Hits.Count);
    Assert.Equal(cicId, result.Value.Hits[0].ChunkId);
    Assert.Equal(KnowledgeMatchKind.ExactReference, result.Value.Hits[0].MatchKind);
    Assert.Equal(vecOnlyId, result.Value.Hits[1].ChunkId);
    Assert.Equal(KnowledgeMatchKind.SemanticVector, result.Value.Hits[1].MatchKind);
  }

  [Fact]
  public async Task ExecuteAsync_returns_empty_hits_when_all_vector_scores_are_below_threshold_for_fail_closed()
  {
    var repo = new StubKnowledgeSearchRepository
    {
      VectorHits =
      [
        new KnowledgeSearchHit(Guid.NewGuid(), KnowledgeSourceType.Catechism, "cic:1", "CIC, n. 1", "Deus...", 0.41, KnowledgeMatchKind.SemanticVector)
      ]
    };

    var query = new SearchKnowledgeQuery(
      repo,
      new IngestKnowledgeCorpusCommandTests.DeterministicTestEmbeddingGenerator(1536),
      new AssistantAiOptions { EmbeddingModel = "test-embed-v1", EmbeddingDimensions = 1536, MinimumSimilarityThreshold = 0.72 });

    var result = await query.ExecuteAsync("Qual é a receita de bolo de cenoura?");

    Assert.True(result.IsSuccess);
    Assert.False(result.Value.HasSufficientGround);
    Assert.Equal(KnowledgeGroundingLevel.None, result.Value.GroundingLevel);
    Assert.Empty(result.Value.Hits);
  }

  [Fact]
  public async Task ExecuteMultiQueryAsync_returns_moderate_grounding_when_hits_fall_between_moderate_and_strong_thresholds()
  {
    var moderateHitId = Guid.NewGuid();
    var repo = new StubKnowledgeSearchRepository
    {
      VectorHits =
      [
        new KnowledgeSearchHit(moderateHitId, KnowledgeSourceType.Catechism, "cic:2353", "CIC, n. 2353", "A fornicação é a união carnal fora do matrimônio.", 0.58, KnowledgeMatchKind.SemanticVector),
        new KnowledgeSearchHit(Guid.NewGuid(), KnowledgeSourceType.Catechism, "cic:1", "CIC, n. 1", "Deus, infinitamente perfeito...", 0.35, KnowledgeMatchKind.SemanticVector)
      ]
    };

    var query = new SearchKnowledgeQuery(
      repo,
      new IngestKnowledgeCorpusCommandTests.DeterministicTestEmbeddingGenerator(1536),
      new AssistantAiOptions
      {
        EmbeddingModel = "test-embed-v1",
        EmbeddingDimensions = 1536,
        MinimumSimilarityThreshold = 0.68,
        ModerateSimilarityThreshold = 0.50
      });

    var result = await query.ExecuteMultiQueryAsync(
      ["sexo fora do casamento", "castidade fornicação sexto mandamento matrimônio"]);

    Assert.True(result.IsSuccess);
    Assert.True(result.Value.HasSufficientGround);
    Assert.Equal(KnowledgeGroundingLevel.Moderate, result.Value.GroundingLevel);
    Assert.Single(result.Value.Hits);
    Assert.Equal(moderateHitId, result.Value.Hits[0].ChunkId);
  }

  [Fact]
  public async Task ExecuteMultiQueryAsync_deduplicates_across_queries_and_returns_strong_when_threshold_met()
  {
    var strongHitId = Guid.NewGuid();
    var repo = new StubKnowledgeSearchRepository
    {
      VectorHits =
      [
        new KnowledgeSearchHit(strongHitId, KnowledgeSourceType.Catechism, "cic:2353", "CIC, n. 2353", "A fornicação é a união carnal fora do matrimônio.", 0.78, KnowledgeMatchKind.SemanticVector)
      ]
    };

    var query = new SearchKnowledgeQuery(
      repo,
      new IngestKnowledgeCorpusCommandTests.DeterministicTestEmbeddingGenerator(1536),
      new AssistantAiOptions
      {
        EmbeddingModel = "test-embed-v1",
        EmbeddingDimensions = 1536,
        MinimumSimilarityThreshold = 0.68,
        ModerateSimilarityThreshold = 0.50
      });

    var result = await query.ExecuteMultiQueryAsync(
      ["sexo fora do casamento", "castidade fornicação pureza"]);

    Assert.True(result.IsSuccess);
    Assert.Equal(KnowledgeGroundingLevel.Strong, result.Value.GroundingLevel);
    Assert.Single(result.Value.Hits);
    Assert.Equal(strongHitId, result.Value.Hits[0].ChunkId);
  }

  private sealed class StubKnowledgeSearchRepository : IKnowledgeSearchRepository
  {
    public IReadOnlyList<KnowledgeSearchHit> CatechismHits { get; init; } = [];
    public IReadOnlyList<KnowledgeSearchHit> BibleHits { get; init; } = [];
    public IReadOnlyList<KnowledgeSearchHit> VectorHits { get; init; } = [];

    public Task<Result<IReadOnlyList<KnowledgeSearchHit>>> FindByCatechismParagraphsAsync(
      int startParagraph,
      int endParagraph,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(CatechismHits));

    public Task<Result<IReadOnlyList<KnowledgeSearchHit>>> FindByBibleReferenceAsync(
      string bookAbbreviation,
      int chapter,
      int? verseStart,
      int? verseEnd,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(BibleHits));

    public Task<Result<IReadOnlyList<KnowledgeSearchHit>>> SearchByVectorAsync(
      ReadOnlyMemory<float> queryVector,
      string embeddingModel,
      int topK,
      double minimumSimilarity,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(VectorHits));
  }
}
