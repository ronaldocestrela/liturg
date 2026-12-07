using Liturg.Client.Shared.Abstractions;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Models;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Avalia de forma determinística e offline-first os marcos devocionais (conquistas) exibidos na página de Conta.
/// </summary>
public static class AccountAchievementsEvaluator
{
  private static readonly HashSet<string> SantoTercoMysteries =
    new(["GOZOSOS", "DOLOROSOS", "GLORIOSOS", "LUMINOSOS"], StringComparer.OrdinalIgnoreCase);

  /// <summary>
  /// Calcula a lista de conquistas a partir do histórico de terços concluídos e da quantidade de orações favoritas.
  /// </summary>
  /// <param name="completions">Conclusões de terços registradas localmente e sincronizadas.</param>
  /// <param name="favoritesCount">Quantidade atual de orações marcadas como favoritas.</param>
  /// <param name="favoritesMilestoneDate">Data em que a meta de orações favoritas foi atingida, quando conhecida.</param>
  /// <param name="timeZone">Fuso horário usado para converter instantes UTC em data civil (padrão: fuso local).</param>
  /// <returns>Coleção ordenada de modelos de conquista prontos para exibição.</returns>
  public static IReadOnlyList<AccountAchievementModel> Evaluate(
    IReadOnlyList<LocalRosaryCompletion> completions,
    int favoritesCount,
    DateOnly? favoritesMilestoneDate = null,
    TimeZoneInfo? timeZone = null)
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
        unlockedDate: favoritesUnlockedDate)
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
