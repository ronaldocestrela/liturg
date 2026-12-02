namespace Liturg.Modules.Rosary.Domain;

/// <summary>
/// Metadados públicos de um tipo de terço.
/// </summary>
/// <param name="PublicId">Identificador estável na API.</param>
/// <param name="Kind">Valor do domínio.</param>
/// <param name="Title">Título exibido.</param>
/// <param name="Subtitle">Subtítulo devocional.</param>
/// <param name="DurationLabel">Estimativa de duração.</param>
public sealed record RosaryDefinition(
  string PublicId,
  RosaryKind Kind,
  string Title,
  string Subtitle,
  string DurationLabel);

/// <summary>
/// Metadados de um conjunto de mistérios marianos.
/// </summary>
public sealed record MysterySetDefinition(
  string PublicId,
  MysterySetId Set,
  string Title,
  string ShortTitle,
  string DaysLabel,
  string Description);

/// <summary>
/// Catálogo de definições de tipos e conjuntos.
/// </summary>
public static class RosaryDefinitions
{
  /// <summary>
  /// Três terços disponíveis no produto.
  /// </summary>
  public static IReadOnlyList<RosaryDefinition> AllRosaries { get; } =
  [
    new("SANTO_TERCO", RosaryKind.SantoTerco, "Santo Terço",
      "Os Mistérios de Cristo contemplados com Maria", "~18 min"),
    new("DIVINA_MISERICORDIA", RosaryKind.DivinaMisericordia, "Terço da Misericórdia",
      "Revelado a Santa Faustina • Hora da Misericórdia (15h)", "~10 min"),
    new("SAO_JOSE", RosaryKind.SaoJose, "Terço de São José",
      "Devoção ao Patrono da Igreja e Guardião da Sagrada Família", "~12 min")
  ];

  /// <summary>
  /// Quatro conjuntos do Santo Terço.
  /// </summary>
  public static IReadOnlyList<MysterySetDefinition> AllMysterySets { get; } =
  [
    new("GOZOSOS", MysterySetId.Gozosos, "Mistérios Gozosos", "Gozosos",
      "Segundas e Sábados", "A alegria da Encarnação e da infância de Jesus em Nazaré."),
    new("DOLOROSOS", MysterySetId.Dolorosos, "Mistérios Dolorosos", "Dolorosos",
      "Terças e Sextas", "O amor redentor de Cristo em Sua Paixão e Cruz."),
    new("GLORIOSOS", MysterySetId.Gloriosos, "Mistérios Gloriosos", "Gloriosos",
      "Quartas e Domingos", "A vitória da Ressurreição, Pentecostes e a Glória de Maria."),
    new("LUMINOSOS", MysterySetId.Luminosos, "Mistérios Luminosos", "Luminosos",
      "Quintas-feiras", "A vida pública de Jesus, Luz do mundo e Reino de Deus.")
  ];

  /// <summary>
  /// Obtém a definição do tipo pelo identificador público ou falha.
  /// </summary>
  public static RosaryDefinition? FindRosaryByPublicId(string publicId) =>
    AllRosaries.FirstOrDefault(r => r.PublicId.Equals(publicId, StringComparison.OrdinalIgnoreCase));

  /// <summary>
  /// Obtém a definição do conjunto pelo identificador público ou falha.
  /// </summary>
  public static MysterySetDefinition? FindMysterySetByPublicId(string publicId) =>
    AllMysterySets.FirstOrDefault(s => s.PublicId.Equals(publicId, StringComparison.OrdinalIgnoreCase));

  /// <summary>
  /// Obtém a definição do conjunto pelo enum.
  /// </summary>
  public static MysterySetDefinition ForSet(MysterySetId set) =>
    AllMysterySets.First(s => s.Set == set);
}