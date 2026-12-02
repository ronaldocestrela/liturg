using Liturg.Modules.Rosary.Domain;

namespace Liturg.Modules.Rosary.Application;

/// <summary>
/// Resposta com o conjunto e os mistérios de um dia.
/// </summary>
public sealed record MysteryDayResponse(
  string Date,
  MysterySetInfoResponse MysterySet,
  IReadOnlyList<MysteryInfoResponse> Mysteries);

/// <summary>
/// Metadados do conjunto do dia.
/// </summary>
public sealed record MysterySetInfoResponse(
  string Id,
  string Title,
  string ShortTitle,
  string DaysLabel,
  string Description);

/// <summary>
/// Um mistério na resposta da API.
/// </summary>
public sealed record MysteryInfoResponse(
  int Number,
  string Title,
  string ScriptureRef,
  string Fruit,
  string Meditation);

/// <summary>
/// Mapeia domínio para DTO da API.
/// </summary>
public static class MysteryDayResponseMapping
{
  /// <summary>
  /// Converte conjunto e mistérios para o contrato HTTP.
  /// </summary>
  public static MysteryDayResponse FromDomain(DateOnly date, MysterySetDefinition set, IReadOnlyList<RosaryMystery> mysteries) =>
    new(
      date.ToString("yyyy-MM-dd"),
      new MysterySetInfoResponse(
        set.PublicId,
        set.Title,
        set.ShortTitle,
        set.DaysLabel,
        set.Description),
      mysteries.Select(m => new MysteryInfoResponse(
        m.Number,
        m.Title,
        m.ScriptureRef,
        m.Fruit,
        m.Meditation)).ToList());
}