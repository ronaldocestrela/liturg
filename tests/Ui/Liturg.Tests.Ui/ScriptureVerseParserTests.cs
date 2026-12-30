using Liturg.SharedKernel.Bible;

namespace Liturg.Tests.Ui;

/// <summary>
/// Valida a identificação segura de números de versículos em textos litúrgicos.
/// </summary>
public sealed class ScriptureVerseParserTests
{
  [Fact]
  public void Texto_vazio_ou_nulo_retorna_lista_vazia()
  {
    Assert.Empty(ScriptureVerseParser.Parse(null));
    Assert.Empty(ScriptureVerseParser.Parse(string.Empty));
  }

  [Fact]
  public void Texto_sem_versiculos_retorna_unico_segmento_intacto()
  {
    const string text = "Naquele tempo, disse Jesus aos seus discípulos: 'A paz esteja convosco.'";

    var segments = ScriptureVerseParser.Parse(text);

    var single = Assert.Single(segments);
    Assert.False(single.IsVerseNumber);
    Assert.Equal(text, single.Text);
  }

  [Fact]
  public void Detecta_versiculos_colados_a_palavra_no_inicio_e_no_meio_do_texto()
  {
    const string text = "1Naqueles dias, os que haviam se convertido 42eram perseverantes na doutrina.";

    var segments = ScriptureVerseParser.Parse(text);

    Assert.Equal(
      [
        new ScriptureTextSegment("1", true),
        new ScriptureTextSegment("Naqueles dias, os que haviam se convertido ", false),
        new ScriptureTextSegment("42", true),
        new ScriptureTextSegment("eram perseverantes na doutrina.", false)
      ],
      segments);
  }

  [Fact]
  public void Detecta_versiculos_separados_por_espaco_e_normaliza_espaco_posterior()
  {
    const string text = "Naquele tempo, 2 João estava na prisão. 3 para lhe perguntarem: 'És tu?'";

    var segments = ScriptureVerseParser.Parse(text);

    Assert.Equal(
      [
        new ScriptureTextSegment("Naquele tempo, ", false),
        new ScriptureTextSegment("2", true),
        new ScriptureTextSegment("João estava na prisão. ", false),
        new ScriptureTextSegment("3", true),
        new ScriptureTextSegment("para lhe perguntarem: 'És tu?'", false)
      ],
      segments);
  }

  [Fact]
  public void Detecta_versiculo_colado_em_aspas_e_travessao()
  {
    const string text = "Disse Jesus: 24«Ninguém pode servir a dois senhores.» 25“Por isso vos digo.”";

    var segments = ScriptureVerseParser.Parse(text);

    Assert.Equal(
      [
        new ScriptureTextSegment("Disse Jesus: ", false),
        new ScriptureTextSegment("24", true),
        new ScriptureTextSegment("«Ninguém pode servir a dois senhores.» ", false),
        new ScriptureTextSegment("25", true),
        new ScriptureTextSegment("“Por isso vos digo.”", false)
      ],
      segments);
  }

  [Fact]
  public void Trata_subversiculo_sem_confundir_com_inicio_de_palavra_minuscula()
  {
    const string text = "1aconteceu naqueles dias. 14aAssim diz o Senhor. 14b «Não temais.»";

    var segments = ScriptureVerseParser.Parse(text);

    Assert.Equal(
      [
        new ScriptureTextSegment("1", true),
        new ScriptureTextSegment("aconteceu naqueles dias. ", false),
        new ScriptureTextSegment("14a", true),
        new ScriptureTextSegment("Assim diz o Senhor. ", false),
        new ScriptureTextSegment("14b", true),
        new ScriptureTextSegment("«Não temais.»", false)
      ],
      segments);
  }

  [Theory]
  [InlineData("Sl 121 (122)\n\nQue alegria quando ouvi.")]
  [InlineData("Na 1ª Leitura e na 2º parte do livro.")]
  [InlineData("Havia 144.000 assinalados e 1.000 anos de paz.")]
  [InlineData("Conforme Is 11,1-10 e Mt 24, 37-44.")]
  [InlineData("Hora da Misericórdia às 15h no santuário.")]
  public void Nao_marca_falsos_positivos_como_versiculos(string text)
  {
    var segments = ScriptureVerseParser.Parse(text);

    Assert.DoesNotContain(segments, segment => segment.IsVerseNumber);
    Assert.Equal(text, string.Concat(segments.Select(s => s.Text)));
  }

  [Fact]
  public void Salmo_preserva_referencia_no_topo_e_formata_versiculos_no_corpo()
  {
    const string text = "Sl 121 (122)\n\n1Que alegria quando ouvi. 2Nossos pés já se detêm.";

    var segments = ScriptureVerseParser.Parse(text);

    Assert.Equal(
      [
        new ScriptureTextSegment("Sl 121 (122)\n\n", false),
        new ScriptureTextSegment("1", true),
        new ScriptureTextSegment("Que alegria quando ouvi. ", false),
        new ScriptureTextSegment("2", true),
        new ScriptureTextSegment("Nossos pés já se detêm.", false)
      ],
      segments);
  }

  [Fact]
  public void StripVerseNumbers_remove_versiculos_preservando_espacamento_e_falsos_positivos()
  {
    const string text = "16Naquele tempo, disse Jesus: 17«A quem hei de comparar?» Os 42eram perseverantes.43O temor com 144.000 às 15h.";

    var stripped = ScriptureVerseParser.StripVerseNumbers(text);

    Assert.Equal(
      "Naquele tempo, disse Jesus: «A quem hei de comparar?» Os eram perseverantes. O temor com 144.000 às 15h.",
      stripped);
  }
}
