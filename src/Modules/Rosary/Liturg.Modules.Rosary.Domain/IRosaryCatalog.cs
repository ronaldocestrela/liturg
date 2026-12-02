namespace Liturg.Modules.Rosary.Domain;

/// <summary>
/// Porta de acesso ao catálogo embutido de terços e mistérios.
/// </summary>
public interface IRosaryCatalog
{
  /// <summary>
  /// Obtém a definição do tipo de terço.
  /// </summary>
  RosaryDefinition GetRosary(RosaryKind kind);

  /// <summary>
  /// Obtém a definição do conjunto de mistérios.
  /// </summary>
  MysterySetDefinition GetMysterySet(MysterySetId set);

  /// <summary>
  /// Lista os cinco mistérios do conjunto.
  /// </summary>
  IReadOnlyList<RosaryMystery> GetMysteries(MysterySetId set);

  /// <summary>
  /// Monta o roteiro completo para o tipo e conjunto.
  /// </summary>
  IReadOnlyList<RosaryStep> GetScript(RosaryKind kind, MysterySetId mysterySet);
}