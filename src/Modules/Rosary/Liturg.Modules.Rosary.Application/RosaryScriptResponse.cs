using Liturg.Modules.Rosary.Domain;

namespace Liturg.Modules.Rosary.Application;

/// <summary>
/// Roteiro completo de um terço para o cliente.
/// </summary>
public sealed record RosaryScriptResponse(
  RosaryInfoResponse Rosary,
  MysterySetInfoResponse? MysterySet,
  IReadOnlyList<RosaryStepResponse> Steps);

/// <summary>
/// Metadados do tipo de terço.
/// </summary>
public sealed record RosaryInfoResponse(
  string Id,
  string Title,
  string Subtitle,
  string DurationLabel);

/// <summary>
/// Um passo do roteiro na API.
/// </summary>
public sealed record RosaryStepResponse(
  int Index,
  string SectionLabel,
  string PrayerTitle,
  string PrayerText,
  string BeadKind,
  int DecadeNumber,
  int AveIndexInDecade,
  MysteryInfoResponse? Mystery);

/// <summary>
/// Mapeia o roteiro de domínio para o contrato HTTP.
/// </summary>
public static class RosaryScriptResponseMapping
{
  /// <summary>
  /// Converte definições e passos para o DTO.
  /// </summary>
  public static RosaryScriptResponse FromDomain(
    RosaryDefinition rosary,
    MysterySetDefinition? mysterySet,
    IReadOnlyList<RosaryStep> steps) =>
    new(
      new RosaryInfoResponse(
        rosary.PublicId,
        rosary.Title,
        rosary.Subtitle,
        rosary.DurationLabel),
      mysterySet is null
        ? null
        : new MysterySetInfoResponse(
          mysterySet.PublicId,
          mysterySet.Title,
          mysterySet.ShortTitle,
          mysterySet.DaysLabel,
          mysterySet.Description),
      steps.Select(MapStep).ToList());

  private static RosaryStepResponse MapStep(RosaryStep step) =>
    new(
      step.Index,
      step.SectionLabel,
      step.PrayerTitle,
      step.PrayerText,
      step.BeadKind.ToString(),
      step.DecadeNumber,
      step.AveIndexInDecade,
      step.Mystery is null
        ? null
        : new MysteryInfoResponse(
          step.Mystery.Number,
          step.Mystery.Title,
          step.Mystery.ScriptureRef,
          step.Mystery.Fruit,
          step.Mystery.Meditation));
}