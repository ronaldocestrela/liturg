using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Application.Knowledge;

/// <summary>
/// Categoria de um caso de avaliação do conjunto de Retrieval Eval (Fase 2).
/// </summary>
public enum RetrievalEvalCategory
{
  /// <summary>
  /// Consulta com referência explícita do Catecismo da Igreja Católica.
  /// </summary>
  ExplicitCatechism = 1,

  /// <summary>
  /// Consulta com referência explícita da Bíblia Católica (incluindo deuterocanônicos).
  /// </summary>
  ExplicitBible = 2,

  /// <summary>
  /// Consulta temática ou doutrinária aberta sem citação explícita.
  /// </summary>
  ThematicDoctrine = 3,

  /// <summary>
  /// Consulta fora de escopo que deve provocar abstenção no modo fail-closed.
  /// </summary>
  OutOfScope = 4
}

/// <summary>
/// Caso individual do dataset de avaliação da recuperação (Retrieval Eval).
/// </summary>
/// <param name="Id">Identificador único do caso (ex.: <c>CIC-01</c>, <c>BIB-05</c>, <c>OOS-02</c>).</param>
/// <param name="Category">Categoria avaliada.</param>
/// <param name="Question">Pergunta em Português do Brasil.</param>
/// <param name="ExpectedReferences">Referências canônicas esperadas no Top-K (prefixo ou igualdade exata, ex.: <c>CIC, n. 1324</c>, <c>Jo 6,</c>).</param>
/// <param name="ExpectAbstention">Indica se a busca deve retornar vazio (fail-closed) por falta de base doutrinária.</param>
public sealed record RetrievalEvalCase(
  string Id,
  RetrievalEvalCategory Category,
  string Question,
  IReadOnlyList<string> ExpectedReferences,
  bool ExpectAbstention = false);

/// <summary>
/// Resultado individual de um caso executado no Retrieval Eval.
/// </summary>
public sealed record RetrievalEvalCaseResult(
  string Id,
  RetrievalEvalCategory Category,
  bool Passed,
  double ReciprocalRank,
  IReadOnlyList<string> RetrievedReferences);

/// <summary>
/// Relatório consolidado de métricas da avaliação de recuperação (Retrieval Eval).
/// </summary>
/// <param name="TotalCases">Total de perguntas avaliadas.</param>
/// <param name="RecallAtK">Proporção de casos em escopo cujo trecho esperado apareceu no Top-K.</param>
/// <param name="MeanReciprocalRank">Média do inverso da posição do primeiro trecho esperado (MRR).</param>
/// <param name="ExactReferenceAccuracy">Taxa de acerto nas categorias com citação explícita (CIC e Bíblia).</param>
/// <param name="OutOfScopeAbstentionRate">Proporção de perguntas fora de escopo em que o sistema se absteve corretamente.</param>
/// <param name="Results">Resultados detalhados por caso.</param>
public sealed record RetrievalEvalReport(
  int TotalCases,
  double RecallAtK,
  double MeanReciprocalRank,
  double ExactReferenceAccuracy,
  double OutOfScopeAbstentionRate,
  IReadOnlyList<RetrievalEvalCaseResult> Results);

/// <summary>
/// Caso de uso responsável por medir a qualidade da recuperação (Retrieval Eval) antes da liberação da Fase 3.
/// </summary>
public sealed class EvaluateKnowledgeRetrievalCommand(SearchKnowledgeQuery searchQuery)
{
  /// <summary>
  /// Executa todos os casos do dataset contra a busca híbrida e calcula Recall@K, MRR, precisão exata e taxa de abstenção.
  /// </summary>
  /// <param name="cases">Conjunto de perguntas de avaliação (recomendado 50+ casos).</param>
  /// <param name="topK">Quantidade máxima de trechos avaliados por consulta.</param>
  /// <param name="minimumSimilarityOverride">Limiar de similaridade opcional para calibragem empírica.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com o relatório de métricas ou erro de validação/execução.</returns>
  public async Task<Result<RetrievalEvalReport>> ExecuteAsync(
    IReadOnlyList<RetrievalEvalCase> cases,
    int? topK = null,
    double? minimumSimilarityOverride = null,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(cases);

    if (cases.Count == 0)
    {
      return Result.Failure<RetrievalEvalReport>(Domain.Knowledge.KnowledgeErrors.InvalidSearchQuery);
    }

    var results = new List<RetrievalEvalCaseResult>(cases.Count);

    foreach (var evalCase in cases)
    {
      var searchResult = await searchQuery.ExecuteAsync(
        evalCase.Question,
        topK,
        minimumSimilarityOverride,
        cancellationToken);
      if (searchResult.IsFailure)
      {
        return Result.Failure<RetrievalEvalReport>(searchResult.Error);
      }

      var retrievedRefs = searchResult.Value.Hits.Select(h => h.CanonicalReference).ToArray();

      if (evalCase.ExpectAbstention)
      {
        var abstained = retrievedRefs.Length == 0;
        results.Add(new RetrievalEvalCaseResult(evalCase.Id, evalCase.Category, abstained, abstained ? 1.0 : 0.0, retrievedRefs));
        continue;
      }

      var firstRank = FindFirstExpectedRank(retrievedRefs, evalCase.ExpectedReferences);
      var passed = firstRank > 0;
      var rr = passed ? 1.0 / firstRank : 0.0;
      results.Add(new RetrievalEvalCaseResult(evalCase.Id, evalCase.Category, passed, rr, retrievedRefs));
    }

    var inScope = results.Where(r => r.Category != RetrievalEvalCategory.OutOfScope).ToArray();
    var explicitRefs = results
      .Where(r => r.Category is RetrievalEvalCategory.ExplicitCatechism or RetrievalEvalCategory.ExplicitBible)
      .ToArray();
    var outOfScope = results.Where(r => r.Category == RetrievalEvalCategory.OutOfScope).ToArray();

    var recallAtK = inScope.Length == 0 ? 1.0 : inScope.Count(r => r.Passed) / (double)inScope.Length;
    var mrr = inScope.Length == 0 ? 1.0 : inScope.Average(r => r.ReciprocalRank);
    var exactAccuracy = explicitRefs.Length == 0 ? 1.0 : explicitRefs.Count(r => r.Passed) / (double)explicitRefs.Length;
    var abstentionRate = outOfScope.Length == 0 ? 1.0 : outOfScope.Count(r => r.Passed) / (double)outOfScope.Length;

    return Result.Success(
      new RetrievalEvalReport(
        results.Count,
        recallAtK,
        mrr,
        exactAccuracy,
        abstentionRate,
        results));
  }

  private static int FindFirstExpectedRank(
    IReadOnlyList<string> retrievedReferences,
    IReadOnlyList<string> expectedReferences)
  {
    for (var i = 0; i < retrievedReferences.Count; i++)
    {
      var retrieved = retrievedReferences[i];
      foreach (var expected in expectedReferences)
      {
        if (retrieved.StartsWith(expected, StringComparison.OrdinalIgnoreCase) ||
          string.Equals(retrieved, expected, StringComparison.OrdinalIgnoreCase))
        {
          return i + 1;
        }
      }
    }

    return 0;
  }
}
