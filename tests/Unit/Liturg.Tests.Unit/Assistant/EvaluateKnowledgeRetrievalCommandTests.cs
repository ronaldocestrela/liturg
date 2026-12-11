using System.Text.Json;
using Liturg.Modules.Assistant.Application.Knowledge;
using Liturg.Modules.Assistant.Application.Options;
using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Valida o cálculo de métricas do Retrieval Eval (Recall@K, MRR, precisão exata e abstenção fail-closed).
/// </summary>
public sealed class EvaluateKnowledgeRetrievalCommandTests
{
  [Fact]
  public void Official_retrieval_eval_dataset_has_at_least_50_valid_questions_across_all_categories()
  {
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Liturg.slnx")))
    {
      dir = dir.Parent;
    }

    Assert.NotNull(dir);
    var datasetPath = Path.Combine(dir!.FullName, "docs", "assistant", "retrieval-eval-dataset.json");
    Assert.True(File.Exists(datasetPath), $"Dataset não encontrado em {datasetPath}");

    var json = File.ReadAllText(datasetPath);
    var cases = JsonSerializer.Deserialize<List<RetrievalEvalCase>>(json, CorpusJsonSerializer.DefaultOptions);

    Assert.NotNull(cases);
    Assert.True(cases!.Count >= 50, $"Esperado >= 50 perguntas, encontrado {cases.Count}.");
    Assert.Equal(cases.Count, cases.Select(c => c.Id).Distinct(StringComparer.Ordinal).Count());
    Assert.True(cases.Count(c => c.Category == RetrievalEvalCategory.ExplicitCatechism) >= 10);
    Assert.True(cases.Count(c => c.Category == RetrievalEvalCategory.ExplicitBible) >= 10);
    Assert.True(cases.Count(c => c.Category == RetrievalEvalCategory.ThematicDoctrine) >= 10);
    Assert.True(cases.Count(c => c.Category == RetrievalEvalCategory.OutOfScope && c.ExpectAbstention) >= 5);

    // Garante que todas as perguntas de citação explícita são reconhecidas pelo CanonicalReferenceParser.
    foreach (var cicCase in cases.Where(c => c.Category == RetrievalEvalCategory.ExplicitCatechism))
    {
      Assert.NotEmpty(CanonicalReferenceParser.Parse(cicCase.Question).CatechismReferences);
    }

    foreach (var bibleCase in cases.Where(c => c.Category == RetrievalEvalCategory.ExplicitBible))
    {
      Assert.NotEmpty(CanonicalReferenceParser.Parse(bibleCase.Question).BibleReferences);
    }
  }

  [Fact]
  public async Task ExecuteAsync_computes_recall_mrr_exact_accuracy_and_abstention_rate()
  {
    var repo = new RoutingSearchRepository();
    var search = new SearchKnowledgeQuery(
      repo,
      new IngestKnowledgeCorpusCommandTests.DeterministicTestEmbeddingGenerator(1536),
      new AssistantAiOptions { EmbeddingModel = "test-embed-v1", EmbeddingDimensions = 1536, MinimumSimilarityThreshold = 0.72 });
    var evaluator = new EvaluateKnowledgeRetrievalCommand(search);

    var cases = new[]
    {
      new RetrievalEvalCase("CIC-01", RetrievalEvalCategory.ExplicitCatechism, "Explique CIC 1324.", ["CIC, n. 1324"]),
      new RetrievalEvalCase("BIB-01", RetrievalEvalCategory.ExplicitBible, "Leia 2Mc 12,46.", ["2Mc 12,"]),
      new RetrievalEvalCase("OOS-01", RetrievalEvalCategory.OutOfScope, "Qual a cotação do dólar hoje?", [], ExpectAbstention: true)
    };

    var result = await evaluator.ExecuteAsync(cases, topK: 5);

    Assert.True(result.IsSuccess);
    Assert.Equal(3, result.Value.TotalCases);
    Assert.Equal(1.0, result.Value.RecallAtK);
    Assert.Equal(1.0, result.Value.MeanReciprocalRank);
    Assert.Equal(1.0, result.Value.ExactReferenceAccuracy);
    Assert.Equal(1.0, result.Value.OutOfScopeAbstentionRate);
  }

  private sealed class RoutingSearchRepository : IKnowledgeSearchRepository
  {
    public Task<Result<IReadOnlyList<KnowledgeSearchHit>>> FindByCatechismParagraphsAsync(
      int startParagraph,
      int endParagraph,
      CancellationToken cancellationToken = default)
    {
      IReadOnlyList<KnowledgeSearchHit> hits = startParagraph == 1324
        ? [new KnowledgeSearchHit(Guid.NewGuid(), KnowledgeSourceType.Catechism, "cic:1324", "CIC, n. 1324", "Eucaristia.", 1.0, KnowledgeMatchKind.ExactReference)]
        : [];
      return Task.FromResult(Result.Success(hits));
    }

    public Task<Result<IReadOnlyList<KnowledgeSearchHit>>> FindByBibleReferenceAsync(
      string bookAbbreviation,
      int chapter,
      int? verseStart,
      int? verseEnd,
      CancellationToken cancellationToken = default)
    {
      IReadOnlyList<KnowledgeSearchHit> hits = bookAbbreviation == "2Mc" && chapter == 12
        ? [new KnowledgeSearchHit(Guid.NewGuid(), KnowledgeSourceType.Bible, "biblia:2Mc:12:43-46", "2Mc 12,43-46", "Oração pelos mortos.", 1.0, KnowledgeMatchKind.ExactReference)]
        : [];
      return Task.FromResult(Result.Success(hits));
    }

    public Task<Result<IReadOnlyList<KnowledgeSearchHit>>> SearchByVectorAsync(
      ReadOnlyMemory<float> queryVector,
      string embeddingModel,
      int topK,
      double minimumSimilarity,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success<IReadOnlyList<KnowledgeSearchHit>>([]));
  }
}
