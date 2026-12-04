using Liturg.Modules.Rosary.Domain;
using Liturg.UI.Razor.Models;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Monta o modelo do player a partir do roteiro e do progresso.
/// </summary>
public static class RosaryPlayerUi
{
  /// <summary>
  /// Constrói o modelo visual do passo atual.
  /// </summary>
  public static RosaryPlayerScreenModel ToScreenModel(
    RosaryScriptLoadResult script,
    RosaryProgress progress)
  {
    var total = script.Steps.Count;
    var index = progress.IsCompleted ? total - 1 : progress.StepIndex;
    var step = script.Steps[Math.Clamp(index, 0, total - 1)];

    var beadIndex = MapBeadIndex(step);
    var completed = progress.IsCompleted ? total : progress.StepIndex;
    var headerTitle = script.Title;

    RosaryMysteryPillModel? mystery = step.Mystery is { } m
      ? new RosaryMysteryPillModel(m.Number, m.ScriptureRef, m.Title, m.Fruit)
      : null;

    return new RosaryPlayerScreenModel(
      headerTitle,
      progress.IsCompleted ? total : progress.StepIndex + 1,
      total,
      step.SectionLabel,
      step.PrayerTitle,
      step.PrayerText,
      mystery,
      beadIndex,
      step.DecadeNumber,
      completed,
      progress.StepIndex > 0 || progress.IsCompleted);
  }

  /// <summary>
  /// Resolve o conjunto de mistérios para persistência.
  /// </summary>
  public static MysterySetId ResolveMysterySet(RosaryScriptLoadResult script, DateOnly date) =>
    script.MysterySet ?? MysterySetForDate.Resolve(date);

  /// <summary>
  /// Converte tipo público em <see cref="RosaryKind"/>.
  /// </summary>
  public static RosaryKind? ParseKind(string tipo) =>
    RosaryDefinitions.FindRosaryByPublicId(tipo)?.Kind;

  private static int MapBeadIndex(RosaryStep step) =>
    step.BeadKind switch
    {
      BeadKind.DecadePater => 0,
      BeadKind.DecadeAve when step.AveIndexInDecade > 0 =>
        Math.Clamp(step.AveIndexInDecade, 1, 10),
      BeadKind.DecadeGlory or BeadKind.Closing => 11,
      _ => -1
    };
}