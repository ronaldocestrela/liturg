namespace Liturg.Modules.Rosary.Domain;

/// <summary>
/// Determina o conjunto de mistérios do Santo Terço conforme o dia da semana.
/// </summary>
public static class MysterySetForDate
{
  /// <summary>
  /// Resolve o conjunto tradicional para a data informada.
  /// </summary>
  /// <param name="date">Data de referência.</param>
  public static MysterySetId Resolve(DateOnly date) =>
    date.DayOfWeek switch
    {
      DayOfWeek.Monday or DayOfWeek.Saturday => MysterySetId.Gozosos,
      DayOfWeek.Tuesday or DayOfWeek.Friday => MysterySetId.Dolorosos,
      DayOfWeek.Wednesday or DayOfWeek.Sunday => MysterySetId.Gloriosos,
      DayOfWeek.Thursday => MysterySetId.Luminosos,
      _ => MysterySetId.Gozosos
    };
}