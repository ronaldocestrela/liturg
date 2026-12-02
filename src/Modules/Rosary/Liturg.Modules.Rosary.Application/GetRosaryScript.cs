using Liturg.Modules.Rosary.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Rosary.Application;

/// <summary>
/// Monta o roteiro de um tipo de terço, com conjunto explícito ou do dia.
/// </summary>
public sealed class GetRosaryScript(IRosaryCatalog catalog)
{
  /// <summary>
  /// Resolve conjunto e devolve roteiro com metadados.
  /// </summary>
  /// <param name="kind">Tipo de terço.</param>
  /// <param name="date">Data para conjunto do dia (obrigatória sem conjunto explícito no Santo Terço).</param>
  /// <param name="explicitMysterySet">Conjunto pedido; só aplica ao Santo Terço.</param>
  public Result<RosaryScriptResponse> Execute(
    RosaryKind kind,
    DateOnly? date,
    MysterySetId? explicitMysterySet)
  {
    if (kind is not RosaryKind.SantoTerco && explicitMysterySet is not null)
    {
      return Result.Failure<RosaryScriptResponse>(RosaryErrors.MysterySetNotApplicable);
    }

    MysterySetId setId;
    if (explicitMysterySet is not null)
    {
      setId = explicitMysterySet.Value;
    }
    else if (date is not null)
    {
      setId = kind == RosaryKind.SantoTerco
        ? MysterySetForDate.Resolve(date.Value)
        : MysterySetId.Gozosos;
    }
    else
    {
      return Result.Failure<RosaryScriptResponse>(RosaryErrors.DateRequired);
    }

    var rosary = catalog.GetRosary(kind);
    var setDef = kind == RosaryKind.SantoTerco ? catalog.GetMysterySet(setId) : null;
    var steps = catalog.GetScript(kind, setId);
    return Result.Success(RosaryScriptResponseMapping.FromDomain(rosary, setDef, steps));
  }
}