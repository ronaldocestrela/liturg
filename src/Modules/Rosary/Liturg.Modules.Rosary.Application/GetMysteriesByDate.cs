using Liturg.Modules.Rosary.Domain;

namespace Liturg.Modules.Rosary.Application;

/// <summary>
/// Obtém o conjunto e os mistérios do Santo Terço para uma data.
/// </summary>
public sealed class GetMysteriesByDate(IRosaryCatalog catalog)
{
  /// <summary>
  /// Resolve o conjunto do dia e devolve os cinco mistérios.
  /// </summary>
  public MysteryDayResponse Execute(DateOnly date)
  {
    var setId = MysterySetForDate.Resolve(date);
    var set = catalog.GetMysterySet(setId);
    var mysteries = catalog.GetMysteries(setId);
    return MysteryDayResponseMapping.FromDomain(date, set, mysteries);
  }
}