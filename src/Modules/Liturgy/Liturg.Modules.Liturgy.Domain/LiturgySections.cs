namespace Liturg.Modules.Liturgy.Domain;

/// <summary>
/// Monta a lista de seções visíveis conforme o conteúdo do dia.
/// </summary>
public static class LiturgySections
{
  /// <summary>
  /// Obtém as seções na ordem do protótipo; omita a 2ª leitura quando ausente.
  /// </summary>
  /// <param name="liturgy">Liturgia do dia.</param>
  public static IReadOnlyList<LiturgySectionKind> For(DailyLiturgy liturgy)
  {
    var sections = new List<LiturgySectionKind>
    {
      LiturgySectionKind.FirstReading,
      LiturgySectionKind.Psalm
    };

    if (liturgy.SecondReading is not null)
    {
      sections.Add(LiturgySectionKind.SecondReading);
    }

    sections.Add(LiturgySectionKind.Gospel);
    sections.Add(LiturgySectionKind.Prayers);
    return sections;
  }
}