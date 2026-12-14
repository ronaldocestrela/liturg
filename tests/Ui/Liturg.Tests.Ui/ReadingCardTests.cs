using Bunit;
using Liturg.UI.Razor.Components;
using Liturg.UI.Razor.Models;

namespace Liturg.Tests.Ui;

/// <summary>
/// Valida a renderização de versículos em estilo bíblico e da capitular no <see cref="ReadingCard"/>.
/// </summary>
public sealed class ReadingCardTests
{
  [Fact]
  public void Renderiza_versiculos_em_sup_com_classe_biblica()
  {
    using var ctx = new BunitContext();
    var block = new ReadingBlockModel(
      Kicker: "1ª LEITURA • At 2,42-47",
      Title: "Leitura dos Atos dos Apóstolos",
      Body: "Os que haviam se convertido 42eram perseverantes. 43O temor apoderava-se de todos.");

    var cut = ctx.Render<ReadingCard>(parameters => parameters
      .Add(p => p.Block, block));

    var verses = cut.FindAll("sup.reading-verse-number");
    Assert.Equal(2, verses.Count);
    Assert.Equal("42", verses[0].TextContent);
    Assert.Equal("43", verses[1].TextContent);
  }

  [Fact]
  public void Aplica_capitular_na_primeira_letra_e_mantem_versiculo_inicial_pequeno()
  {
    using var ctx = new BunitContext();
    var block = new ReadingBlockModel(
      Kicker: "EVANGELHO • Mt 11,16-19",
      Title: "Proclamação do Evangelho",
      Body: "16Naquele tempo, disse Jesus: 17«A quem hei de comparar?»",
      UseCapitular: true);

    var cut = ctx.Render<ReadingCard>(parameters => parameters
      .Add(p => p.Block, block));

    var capitular = cut.Find("span.reading-capitular");
    Assert.Equal("N", capitular.TextContent);

    var verses = cut.FindAll("sup.reading-verse-number");
    Assert.Equal(2, verses.Count);
    Assert.Equal("16", verses[0].TextContent);
    Assert.Equal("17", verses[1].TextContent);

    var bodyHtml = cut.Find("p.reading-body").InnerHtml;
    var supIndex = bodyHtml.IndexOf("reading-verse-number", StringComparison.Ordinal);
    var capIndex = bodyHtml.IndexOf("reading-capitular", StringComparison.Ordinal);
    Assert.True(supIndex >= 0 && capIndex > supIndex, "O versículo inicial deve aparecer antes da letra capitular.");
  }

  [Fact]
  public void Nao_renderiza_versiculos_quando_formatacao_desabilitada()
  {
    using var ctx = new BunitContext();
    var block = new ReadingBlockModel(
      Kicker: "ORAÇÃO DO DIA",
      Title: "Coleta",
      Body: "Concedei-nos 2 graças neste dia.",
      UseCapitular: false,
      FormatVerseNumbers: false);

    var cut = ctx.Render<ReadingCard>(parameters => parameters
      .Add(p => p.Block, block));

    Assert.Empty(cut.FindAll("sup.reading-verse-number"));
    Assert.Contains("Concedei-nos 2 graças neste dia.", cut.Find("p.reading-body").TextContent);
  }

  [Fact]
  public void Leitura_sem_versiculos_preserva_capitular_normalmente()
  {
    using var ctx = new BunitContext();
    var block = new ReadingBlockModel(
      Kicker: "1ª LEITURA • Is 11,1-10",
      Title: "Broto do tronco de Jessé",
      Body: "Sairá uma vara do tronco de Jessé.",
      UseCapitular: true);

    var cut = ctx.Render<ReadingCard>(parameters => parameters
      .Add(p => p.Block, block));

    Assert.Empty(cut.FindAll("sup.reading-verse-number"));
    Assert.Equal("S", cut.Find("span.reading-capitular").TextContent);
    Assert.Contains("airá uma vara do tronco de Jessé.", cut.Find("p.reading-body").TextContent);
  }
}
