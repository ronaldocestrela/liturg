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

    return new RosaryPlayerScreenModel(
      step.SectionLabel,
      step.PrayerText,
      beadIndex,
      Math.Max(step.DecadeNumber, 1),
      total,
      completed);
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
      BeadKind.DecadeAve when step.AveIndexInDecade > 0 =>
        Math.Clamp(step.AveIndexInDecade - 1, 0, 10),
      _ => 0
    };
}