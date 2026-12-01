using Liturg.Modules.Liturgy.Domain;

namespace Liturg.Tests.Unit.Liturgy;

public sealed class LiturgySectionsTests
{
  [Fact]
  public void Omite_segunda_leitura_quando_ausente()
  {
    var liturgy = FallbackLiturgyCatalog.For(new DateOnly(2026, 12, 2));
    var sections = LiturgySections.For(liturgy);

    Assert.Equal(
      [LiturgySectionKind.FirstReading, LiturgySectionKind.Psalm, LiturgySectionKind.Gospel, LiturgySectionKind.Prayers],
      sections);
  }

  [Fact]
  public void Inclui_segunda_leitura_entre_salmo_e_evangelho_no_domingo()
  {
    var liturgy = FallbackLiturgyCatalog.For(new DateOnly(2026, 11, 29));
    var sections = LiturgySections.For(liturgy);

    Assert.Equal(
      [
        LiturgySectionKind.FirstReading,
        LiturgySectionKind.Psalm,
        LiturgySectionKind.SecondReading,
        LiturgySectionKind.Gospel,
        LiturgySectionKind.Prayers
      ],
      sections);
  }
}