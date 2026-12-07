using Liturg.Client.Shared.Abstractions;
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
  /// <returns>Coleção ordenada de modelos de conquista prontos para exibição.</returns>
  public static IReadOnlyList<AccountAchievementModel> Evaluate(
    IReadOnlyList<LocalRosaryCompletion> completions,
    int favoritesCount)
  {
    var totalCompletions = completions.Count;

    // Os 4 conjuntos de mistérios tradicionais aplicam-se especificamente ao Santo Terço.
    var distinctMysteries = completions
      .Where(e => string.Equals(e.RosaryKind, "SANTO_TERCO", StringComparison.OrdinalIgnoreCase))
      .Select(e => e.MysterySet?.Trim().ToUpperInvariant() ?? string.Empty)
      .Where(m => SantoTercoMysteries.Contains(m))
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .Count();

    var distinctRosaryKinds = completions
      .Select(e => e.RosaryKind?.Trim().ToUpperInvariant() ?? string.Empty)
      .Where(k => !string.IsNullOrWhiteSpace(k))
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .Count();

    var safeFavorites = Math.Max(0, favoritesCount);

    return
    [
      Build(
        id: "primeiro-terco",
        title: "Primeiro Terço",
        description: "Conclua seu primeiro terço guiado completo no LITURG.",
        current: totalCompletions,
        target: 1),
      Build(
        id: "constancia-terco",
        title: "Constância no Terço",
        description: "Conclua 7 terços completos ao longo da sua caminhada.",
        current: totalCompletions,
        target: 7),
      Build(
        id: "devocao-perseverante",
        title: "Devoção Perseverante",
        description: "Alcance a marca de 30 terços concluídos.",
        current: totalCompletions,
        target: 30),
      Build(
        id: "ciclo-misterios",
        title: "Ciclo dos Mistérios",
        description: "Reze os quatro conjuntos de mistérios do Santo Terço: Gozosos, Dolorosos, Gloriosos e Luminosos.",
        current: distinctMysteries,
        target: 4),
      Build(
        id: "caminho-devocoes",
        title: "Caminho das Devoções",
        description: "Conclua ao menos dois tipos diferentes de terço devocional.",
        current: distinctRosaryKinds,
        target: 2),
      Build(
        id: "tesouro-oracoes",
        title: "Tesouro de Orações",
        description: "Salve 3 ou mais orações tradicionais nos seus favoritos.",
        current: safeFavorites,
        target: 3)
    ];
  }

  private static AccountAchievementModel Build(
    string id,
    string title,
    string description,
    int current,
    int target)
  {
    var clamped = Math.Min(Math.Max(0, current), target);
    var unlocked = clamped >= target;
    var statusLabel = unlocked ? "Alcançada" : $"{clamped} de {target}";

    return new AccountAchievementModel(
      Id: id,
      Title: title,
      Description: description,
      CurrentProgress: clamped,
      TargetProgress: target,
      IsUnlocked: unlocked,
      StatusLabel: statusLabel);
  }
}
