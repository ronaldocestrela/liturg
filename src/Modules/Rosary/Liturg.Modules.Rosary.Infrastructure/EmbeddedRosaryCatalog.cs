using Liturg.Modules.Rosary.Domain;

namespace Liturg.Modules.Rosary.Infrastructure;

/// <summary>
/// Catálogo embutido delegando aos records do domínio.
/// </summary>
public sealed class EmbeddedRosaryCatalog : IRosaryCatalog
{
  /// <inheritdoc />
  public RosaryDefinition GetRosary(RosaryKind kind) =>
    RosaryDefinitions.AllRosaries.First(r => r.Kind == kind);

  /// <inheritdoc />
  public MysterySetDefinition GetMysterySet(MysterySetId set) =>
    RosaryDefinitions.ForSet(set);

  /// <inheritdoc />
  public IReadOnlyList<RosaryMystery> GetMysteries(MysterySetId set) =>
    RosaryMysteryCatalog.ForSet(set);

  /// <inheritdoc />
  public IReadOnlyList<RosaryStep> GetScript(RosaryKind kind, MysterySetId mysterySet) =>
    RosaryScript.Build(kind, mysterySet);
}