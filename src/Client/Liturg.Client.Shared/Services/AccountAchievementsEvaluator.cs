using Liturg.Client.Shared.Abstractions;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Models;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Resumo acumulado do progresso do usuário no Desafio da Bíblia em 1 Ano usado para avaliar conquistas.
/// </summary>
/// <param name="TotalCompletedDays">Total acumulado de dias 100% concluídos em todos os ciclos.</param>
/// <param name="LongestStreakDays">Maior sequência de dias consecutivos com leitura alcançada em qualquer ciclo.</param>
/// <param name="PentateuchCompletedBooks">Livros do Pentateuco (Gênesis a Deuteronômio, 1–5) concluídos.</param>
/// <param name="GospelsCompletedBooks">Evangelhos (Mateus a João, 47–50) concluídos.</param>
/// <param name="OldTestamentCompletedBooks">Livros do Antigo Testamento concluídos (máx. 46).</param>
/// <param name="NewTestamentCompletedBooks">Livros do Novo Testamento concluídos (máx. 27).</param>
/// <param name="CompletedCyclesCount">Total de ciclos integralmente concluídos (1.301 capítulos).</param>
public sealed record BibleChallengeAchievementsSnapshot(
  int TotalCompletedDays,
  int LongestStreakDays,
  int PentateuchCompletedBooks,
  int GospelsCompletedBooks,
  int OldTestamentCompletedBooks,
  int NewTestamentCompletedBooks,
  int CompletedCyclesCount)
{
  /// <summary>
  /// Instância vazia utilizada quando o usuário ainda não iniciou o Desafio da Bíblia ou está deslogado.
  /// </summary>
  public static BibleChallengeAchievementsSnapshot Empty { get; } = new(0, 0, 0, 0, 0, 0, 0);
}

/// <summary>
/// Avalia de forma determinística e offline-first os marcos devocionais (conquistas) exibidos na página de Conta.
/// </summary>
public static class AccountAchievementsEvaluator
{
  private static readonly HashSet<string> SantoTercoMysteries =
    new(["GOZOSOS", "DOLOROSOS", "GLORIOSOS", "LUMINOSOS"], StringComparer.OrdinalIgnoreCase);

  /// <summary>
  /// Calcula a lista de conquistas a partir do histórico de terços concluídos, orações favoritas
  /// e progresso acumulado no Desafio da Bíblia em 1 Ano.
  /// </summary>
  /// <param name="completions">Conclusões de terços registradas localmente e sincronizadas.</param>
  /// <param name="favoritesCount">Quantidade atual de orações marcadas como favoritas.</param>
  /// <param name="favoritesMilestoneDate">Data em que a meta de orações favoritas foi atingida, quando conhecida.</param>
  /// <param name="timeZone">Fuso horário usado para converter instantes UTC em data civil (padrão: fuso local).</param>
  /// <param name="bibleProgress">Resumo acumulado opcional do Desafio da Bíblia em 1 Ano.</param>
  /// <returns>Coleção ordenada de modelos de conquista prontos para exibição.</returns>
  public static IReadOnlyList<AccountAchievementModel> Evaluate(
    IReadOnlyList<LocalRosaryCompletion> completions,
    int favoritesCount,
    DateOnly? favoritesMilestoneDate = null,
    TimeZoneInfo? timeZone = null,
    BibleChallengeAchievementsSnapshot? bibleProgress = null)
  {
    var tz = timeZone ?? TimeZoneInfo.Local;
    var ordered = completions
      .OrderBy(e => e.CompletedAtUtc)
      .ToList();

    var totalCompletions = ordered.Count;

    var firstRosaryDate = totalCompletions >= 1 ? ToDate(ordered[0].CompletedAtUtc, tz) : (DateOnly?)null;
    var seventhRosaryDate = totalCompletions >= 7 ? ToDate(ordered[6].CompletedAtUtc, tz) : (DateOnly?)null;
    var thirtiethRosaryDate = totalCompletions >= 30 ? ToDate(ordered[29].CompletedAtUtc, tz) : (DateOnly?)null;

    // Os 4 conjuntos de mistérios tradicionais aplicam-se especificamente ao Santo Terço.
    var seenMysteries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    DateOnly? allMysteriesDate = null;
    foreach (var entry in ordered)
    {
      if (!string.Equals(entry.RosaryKind, "SANTO_TERCO", StringComparison.OrdinalIgnoreCase))
      {
        continue;
      }

      var mystery = entry.MysterySet?.Trim().ToUpperInvariant() ?? string.Empty;
      if (SantoTercoMysteries.Contains(mystery) && seenMysteries.Add(mystery) && seenMysteries.Count == 4)
      {
        allMysteriesDate = ToDate(entry.CompletedAtUtc, tz);
      }
    }

    var seenKinds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    DateOnly? twoDevotionsDate = null;
    foreach (var entry in ordered)
    {
      var kind = entry.RosaryKind?.Trim().ToUpperInvariant() ?? string.Empty;
      if (!string.IsNullOrWhiteSpace(kind) && seenKinds.Add(kind) && seenKinds.Count == 2)
      {
        twoDevotionsDate = ToDate(entry.CompletedAtUtc, tz);
      }
    }

    var safeFavorites = Math.Max(0, favoritesCount);
    var favoritesUnlockedDate = safeFavorites >= 3 ? favoritesMilestoneDate : null;
    var bible = bibleProgress ?? BibleChallengeAchievementsSnapshot.Empty;

    return
    [
      Build(
        id: "primeiro-terco",
        title: "Primeiro Terço",
        description: "Conclua seu primeiro terço guiado completo no LITURG.",
        current: totalCompletions,
        target: 1,
        unlockedDate: firstRosaryDate),
      Build(
        id: "constancia-terco",
        title: "Constância no Terço",
        description: "Conclua 7 terços completos ao longo da sua caminhada.",
        current: totalCompletions,
        target: 7,
        unlockedDate: seventhRosaryDate),
      Build(
        id: "devocao-perseverante",
        title: "Devoção Perseverante",
        description: "Alcance a marca de 30 terços concluídos.",
        current: totalCompletions,
        target: 30,
        unlockedDate: thirtiethRosaryDate),
      Build(
        id: "ciclo-misterios",
        title: "Ciclo dos Mistérios",
        description: "Reze os quatro conjuntos de mistérios do Santo Terço: Gozosos, Dolorosos, Gloriosos e Luminosos.",
        current: seenMysteries.Count,
        target: 4,
        unlockedDate: allMysteriesDate),
      Build(
        id: "caminho-devocoes",
        title: "Caminho das Devoções",
        description: "Conclua ao menos dois tipos diferentes de terço devocional.",
        current: seenKinds.Count,
        target: 2,
        unlockedDate: twoDevotionsDate),
      Build(
        id: "tesouro-oracoes",
        title: "Tesouro de Orações",
        description: "Salve 3 ou mais orações tradicionais nos seus favoritos.",
        current: safeFavorites,
        target: 3,
        unlockedDate: favoritesUnlockedDate),
      Build(
        id: "biblia-primeiro-passo",
        title: "Primeiro Passo na Palavra",
        description: "Conclua o primeiro dia do Desafio de Leitura da Bíblia em 1 Ano.",
        current: bible.TotalCompletedDays,
        target: 1,
        unlockedDate: null),
      Build(
        id: "biblia-perseveranca-7",
        title: "Perseverança na Palavra",
        description: "Mantenha uma sequência de 7 dias seguidos de leitura bíblica.",
        current: bible.LongestStreakDays,
        target: 7,
        unlockedDate: null),
      Build(
        id: "biblia-constancia-30",
        title: "Constância Bíblica",
        description: "Conclua 30 dias do Desafio de Leitura da Bíblia em 1 Ano.",
        current: bible.TotalCompletedDays,
        target: 30,
        unlockedDate: null),
      Build(
        id: "biblia-pentateuco",
        title: "Pentateuco Concluído",
        description: "Conclua a leitura de Gênesis a Deuteronômio (os 5 livros do Pentateuco).",
        current: bible.PentateuchCompletedBooks,
        target: 5,
        unlockedDate: null),
      Build(
        id: "biblia-evangelhos",
        title: "Evangelhos Concluídos",
        description: "Conclua a leitura dos quatro Evangelhos: Mateus, Marcos, Lucas e João.",
        current: bible.GospelsCompletedBooks,
        target: 4,
        unlockedDate: null),
      Build(
        id: "biblia-antigo-testamento",
        title: "Antigo Testamento Completo",
        description: "Conclua todos os 46 livros canônicos do Antigo Testamento.",
        current: bible.OldTestamentCompletedBooks,
        target: 46,
        unlockedDate: null),
      Build(
        id: "biblia-novo-testamento",
        title: "Novo Testamento Completo",
        description: "Conclua todos os 27 livros canônicos do Novo Testamento.",
        current: bible.NewTestamentCompletedBooks,
        target: 27,
        unlockedDate: null),
      Build(
        id: "biblia-um-ano",
        title: "Bíblia em 1 Ano",
        description: "Conclua um ciclo completo da Bíblia Católica (73 livros e 1.301 capítulos).",
        current: bible.CompletedCyclesCount,
        target: 1,
        unlockedDate: null)
    ];
  }

  private static DateOnly ToDate(DateTimeOffset utcInstant, TimeZoneInfo timeZone)
  {
    var converted = TimeZoneInfo.ConvertTime(utcInstant, timeZone);
    return DateOnly.FromDateTime(converted.DateTime);
  }

  private static AccountAchievementModel Build(
    string id,
    string title,
    string description,
    int current,
    int target,
    DateOnly? unlockedDate)
  {
    var clamped = Math.Min(Math.Max(0, current), target);
    var unlocked = clamped >= target;
    var statusLabel = unlocked ? "Alcançada" : $"{clamped} de {target}";
    var unlockedAtLabel = unlocked && unlockedDate is { } date
      ? $"Alcançada em {LiturgicalDateText.Format(date)}"
      : null;

    return new AccountAchievementModel(
      Id: id,
      Title: title,
      Description: description,
      CurrentProgress: clamped,
      TargetProgress: target,
      IsUnlocked: unlocked,
      StatusLabel: statusLabel,
      UnlockedAtLabel: unlockedAtLabel);
  }
}
