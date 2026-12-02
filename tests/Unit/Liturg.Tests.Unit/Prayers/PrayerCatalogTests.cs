using Liturg.Modules.Prayers.Domain;
using Liturg.Modules.Prayers.Infrastructure;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Prayers;

public sealed class PrayerCatalogTests
{
  private static readonly string[] ExpectedIds =
  [
    "pai_nosso",
    "ave_maria",
    "creio",
    "salve_rainha",
    "angelus",
    "vinde_espirito_santo",
    "alma_de_cristo",
    "comunhao_espiritual",
    "sao_miguel",
    "consagracao_nossa_senhora",
    "oferecimento_manha",
    "oracao_noite",
    "anjo_da_guarda",
    "ato_contricao",
    "sao_francisco",
    "sao_jose_oracao"
  ];

  private static readonly (string Id, string Title, string Subtitle, PrayerCategory Category, string? Latin, string TextStart)[] ExpectedPrayers =
  [
    ("pai_nosso", "Pai-Nosso", "A oração que o próprio Senhor Jesus nos ensinou", PrayerCategory.Essenciais, "Pater Noster", "Pai nosso que estais"),
    ("ave_maria", "Ave-Maria", "Saudação angélica à Mãe de Deus", PrayerCategory.Marianas, "Ave Maria", "Ave Maria, cheia de graça"),
    ("creio", "Símbolo dos Apóstolos (Creio)", "Profissão da fé católica", PrayerCategory.Essenciais, "Credo", "Creio em Deus Pai"),
    ("salve_rainha", "Salve Rainha", "Antífona mariana tradicional", PrayerCategory.Marianas, "Salve Regina", "Salve, Rainha"),
    ("angelus", "Oração do Angelus", "Rezamos às 6h, 12h e 18h em memória da Encarnação", PrayerCategory.Marianas, "Angelus Domini", "V. O Anjo do Senhor"),
    ("vinde_espirito_santo", "Vinde, Espírito Santo", "Invocação ao Paráclito", PrayerCategory.Essenciais, "Veni, Sancte Spiritus", "Vinde, Espírito Santo"),
    ("alma_de_cristo", "Alma de Cristo", "Oração de ação de graças após a Sagrada Comunhão", PrayerCategory.Eucaristicas, "Anima Christi", "Alma de Cristo"),
    ("comunhao_espiritual", "Comunhão Espiritual", "Oração de Santo Afonso Maria de Ligório", PrayerCategory.Eucaristicas, null, "Meu Jesus, eu creio"),
    ("sao_miguel", "Oração a São Miguel Arcanjo", "Proteção contra o mal — composta pelo Papa Leão XIII", PrayerCategory.Santos, "Sancte Michael Archangele", "São Miguel Arcanjo"),
    ("consagracao_nossa_senhora", "Consagração a Nossa Senhora", "Entrega filial ao Imaculado Coração de Maria", PrayerCategory.Marianas, null, "Ó minha Senhora"),
    ("oferecimento_manha", "Oferecimento do Dia", "Para começar a manhã unido a Deus", PrayerCategory.ManhaENoite, null, "Senhor meu Deus, obrigado"),
    ("oracao_noite", "Oração da Noite", "Exame de consciência e entrega antes do descanso", PrayerCategory.ManhaENoite, null, "Meu Deus, chego ao fim"),
    ("anjo_da_guarda", "Oração ao Santo Anjo da Guarda", "Companheiro celeste na caminhada diária", PrayerCategory.ManhaENoite, "Angele Dei", "Santo Anjo do Senhor"),
    ("ato_contricao", "Ato de Contrição", "Arrependimento sincero e confiança na misericórdia", PrayerCategory.Essenciais, null, "Meu Deus, eu me arrependo"),
    ("sao_francisco", "Oração da Paz (São Francisco)", "Instrumento da paz e da caridade cristã", PrayerCategory.Santos, null, "Senhor, fazei-me instrumento"),
    ("sao_jose_oracao", "Oração a São José", "Patrono da Igreja Universal e das famílias", PrayerCategory.Santos, null, "A vós, São José")
  ];

  [Fact]
  public void Catalogo_contem_dezesseis_ids_na_ordem_do_protótipo()
  {
    var ids = PrayerCatalog.AllPrayers.Select(p => p.Id).ToArray();
    Assert.Equal(ExpectedIds, ids);
  }

  [Fact]
  public void Catalogo_exibe_cinco_categorias_distintas()
  {
    var labels = PrayerCatalog.AllPrayers
      .Select(p => p.Category.GetDisplayLabel())
      .Distinct()
      .OrderBy(l => l)
      .ToArray();

    Assert.Equal(
      ["Essenciais", "Eucarísticas", "Manhã e Noite", "Marianas", "Santos"],
      labels);
  }

  [Theory]
  [MemberData(nameof(PrayerRows))]
  public void Cada_oração_preserva_metadados_e_início_do_texto(
    string id,
    string title,
    string subtitle,
    PrayerCategory category,
    string? latinTitle,
    string textStart)
  {
    var prayer = PrayerCatalog.AllPrayers.First(p => p.Id == id);
    Assert.Equal(title, prayer.Title);
    Assert.Equal(subtitle, prayer.Subtitle);
    Assert.Equal(category, prayer.Category);
    Assert.Equal(latinTitle, prayer.LatinTitle);
    Assert.StartsWith(textStart, prayer.Text);
  }

  [Fact]
  public void GetById_salve_rainha_sucede()
  {
    var result = PrayerCatalog.GetById("salve_rainha");
    Assert.True(result.IsSuccess);
    Assert.Equal("salve_rainha", result.Value.Id);
  }

  [Fact]
  public void GetById_inexistente_devolve_nao_encontrado()
  {
    var result = PrayerCatalog.GetById("inexistente");
    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.NotFound, result.Error.ErrorType);
    Assert.Equal("prayers.not_found", result.Error.Code);
  }

  [Fact]
  public void Repositorio_embutido_espelha_catalogo()
  {
    IPrayerRepository repository = new EmbeddedPrayerRepository();
    Assert.Equal(16, repository.GetAll().Count);

    var found = repository.GetById("salve_rainha");
    Assert.True(found.IsSuccess);

    var missing = repository.GetById("inexistente");
    Assert.True(missing.IsFailure);
    Assert.Equal(ErrorType.NotFound, missing.Error.ErrorType);
  }

  public static IEnumerable<object?[]> PrayerRows() =>
    ExpectedPrayers.Select(p => new object?[] { p.Id, p.Title, p.Subtitle, p.Category, p.Latin, p.TextStart });
}