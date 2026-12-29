namespace Liturg.Client.Shared.ApiContracts;

/// <summary>
/// Resumo acumulado (<i>all-time</i>) de conquistas do Desafio da Bíblia retornado por <c>GET /api/v1/biblia/desafio</c>.
/// </summary>
/// <param name="TotalCompletedDays">Total acumulado de dias 100% concluídos em todos os ciclos.</param>
/// <param name="LongestStreakDays">Maior sequência consecutiva de dias com leitura em qualquer ciclo.</param>
/// <param name="PentateuchCompletedBooks">Livros do Pentateuco (1 a 5) concluídos em ao menos um ciclo.</param>
/// <param name="GospelsCompletedBooks">Evangelhos (47 a 50) concluídos em ao menos um ciclo.</param>
/// <param name="OldTestamentCompletedBooks">Livros do Antigo Testamento concluídos em ao menos um ciclo.</param>
/// <param name="NewTestamentCompletedBooks">Livros do Novo Testamento concluídos em ao menos um ciclo.</param>
/// <param name="CompletedCyclesCount">Total de ciclos integralmente concluídos (1.301 capítulos).</param>
public sealed record BibleChallengeAchievementsSummaryJson(
  int TotalCompletedDays,
  int LongestStreakDays,
  int PentateuchCompletedBooks,
  int GospelsCompletedBooks,
  int OldTestamentCompletedBooks,
  int NewTestamentCompletedBooks,
  int CompletedCyclesCount);

/// <summary>
/// Projeção leve da resposta de <c>GET /api/v1/biblia/desafio</c> usada para sincronizar conquistas em <c>/conta</c>.
/// </summary>
/// <param name="HasActiveChallenge">Indica se existe um ciclo ativo em andamento.</param>
/// <param name="PreviousCyclesCount">Quantidade de ciclos encerrados (concluídos ou arquivados).</param>
/// <param name="CompletedCyclesCount">Quantidade de ciclos integralmente concluídos.</param>
/// <param name="AchievementsSummary">Resumo acumulado de conquistas entre todos os ciclos da conta.</param>
public sealed record ActiveBibleChallengeOverviewJson(
  bool HasActiveChallenge,
  int PreviousCyclesCount,
  int CompletedCyclesCount,
  BibleChallengeAchievementsSummaryJson? AchievementsSummary);
