using Liturg.SharedKernel;

namespace Liturg.Modules.Prayers.Domain;

/// <summary>
/// Catálogo embutido das orações tradicionais, portado de <c>PrayersCatalog.kt</c>.
/// </summary>
public static class PrayerCatalog
{
  /// <summary>
  /// Dezesseis orações na ordem do protótipo Android.
  /// </summary>
  public static IReadOnlyList<Prayer> AllPrayers { get; } =
  [
    new(
      "pai_nosso",
      "Pai-Nosso",
      "A oração que o próprio Senhor Jesus nos ensinou",
      PrayerCategory.Essenciais,
      "Pater Noster",
      PrayerCatalogTexts.PaiNosso),
    new(
      "ave_maria",
      "Ave-Maria",
      "Saudação angélica à Mãe de Deus",
      PrayerCategory.Marianas,
      "Ave Maria",
      PrayerCatalogTexts.AveMaria),
    new(
      "creio",
      "Símbolo dos Apóstolos (Creio)",
      "Profissão da fé católica",
      PrayerCategory.Essenciais,
      "Credo",
      PrayerCatalogTexts.Creio),
    new(
      "salve_rainha",
      "Salve Rainha",
      "Antífona mariana tradicional",
      PrayerCategory.Marianas,
      "Salve Regina",
      PrayerCatalogTexts.SalveRainha),
    new(
      "angelus",
      "Oração do Angelus",
      "Rezamos às 6h, 12h e 18h em memória da Encarnação",
      PrayerCategory.Marianas,
      "Angelus Domini",
      "V. O Anjo do Senhor anunciou a Maria.\n" +
      "R. E ela concebeu do Espírito Santo.\n" +
      "(Ave-Maria...)\n\n" +
      "V. Eis aqui a serva do Senhor.\n" +
      "R. Faça-se em mim segundo a vossa palavra.\n" +
      "(Ave-Maria...)\n\n" +
      "V. E o Verbo se fez carne.\n" +
      "R. E habitou entre nós.\n" +
      "(Ave-Maria...)\n\n" +
      "V. Rogai por nós, Santa Mãe de Deus.\n" +
      "R. Para que sejamos dignos das promessas de Cristo.\n\n" +
      "Oremos: Infundi, Senhor, nós vos pedimos, em nossas almas a vossa graça, para que nós, que conhecemos pela anunciação do Anjo a Encarnação de Jesus Cristo, vosso Filho, cheguemos, por sua Paixão e Cruz, à glória da Ressurreição. Por Cristo, nosso Senhor. Amém."),
    new(
      "vinde_espirito_santo",
      "Vinde, Espírito Santo",
      "Invocação ao Paráclito",
      PrayerCategory.Essenciais,
      "Veni, Sancte Spiritus",
      "Vinde, Espírito Santo, enchei os corações dos vossos fiéis e acendei neles o fogo do vosso amor.\n\n" +
      "V. Enviai o vosso Espírito e tudo será criado.\n" +
      "R. E renovareis a face da terra.\n\n" +
      "Oremos: Ó Deus, que instruístes os corações dos vossos fiéis com a luz do Espírito Santo, fazei que apreciemos retamente todas as coisas segundo o mesmo Espírito e gozemos sempre da sua consolação. Por Cristo, nosso Senhor. Amém."),
    new(
      "alma_de_cristo",
      "Alma de Cristo",
      "Oração de ação de graças após a Sagrada Comunhão",
      PrayerCategory.Eucaristicas,
      "Anima Christi",
      "Alma de Cristo, santificai-me.\n" +
      "Corpo de Cristo, salvai-me.\n" +
      "Sangue de Cristo, inebriai-me.\n" +
      "Água do lado de Cristo, lavai-me.\n" +
      "Paixão de Cristo, confortai-me.\n" +
      "Ó bom Jesus, ouvi-me.\n\n" +
      "Dentro das vossas chagas, escondei-me.\n" +
      "Não permitais que eu me separe de Vós.\n" +
      "Do espírito maligno, defendei-me.\n" +
      "Na hora da minha morte, chamai-me\n" +
      "e mandai-me ir para Vós,\n" +
      "para que com os vossos santos Vos louve\n" +
      "por todos os séculos dos séculos. Amém."),
    new(
      "comunhao_espiritual",
      "Comunhão Espiritual",
      "Oração de Santo Afonso Maria de Ligório",
      PrayerCategory.Eucaristicas,
      null,
      "Meu Jesus, eu creio que estais realmente presente no Santíssimo Sacramento do Altar.\n\n" +
      "Amo-Vos sobre todas as coisas e desejo receber-Vos em minha alma. Mas como não posso agora receber-Vos sacramentalmente, vinde ao menos espiritualmente ao meu coração.\n\n" +
      "Como se já Vos tivesse recebido, eu Vos abraço e me uno inteiramente a Vós. Nunca permitais que eu me separe de Vós. Amém."),
    new(
      "sao_miguel",
      "Oração a São Miguel Arcanjo",
      "Proteção contra o mal — composta pelo Papa Leão XIII",
      PrayerCategory.Santos,
      "Sancte Michael Archangele",
      "São Miguel Arcanjo, defendei-nos no combate; sede o nosso refúgio contra as maldades e ciladas do demônio.\n\n" +
      "Ordene-lhe Deus, instantemente o pedimos; e vós, Príncipe da Milícia Celeste, pela virtude divina, precipitai no inferno a Satanás e aos outros espíritos malignos que andam pelo mundo para perder as almas. Amém."),
    new(
      "consagracao_nossa_senhora",
      "Consagração a Nossa Senhora",
      "Entrega filial ao Imaculado Coração de Maria",
      PrayerCategory.Marianas,
      null,
      "Ó minha Senhora e minha Mãe, eu me ofereço todo a Vós, e em prova da minha devoção para convosco, Vos consagro neste dia os meus olhos, os meus ouvidos, a minha boca, o meu coração e inteiramente todo o meu ser.\n\n" +
      "E porque assim sou vosso, ó incomparável Mãe, guardai-me e defendei-me como coisa e propriedade vossa. Amém."),
    new(
      "oferecimento_manha",
      "Oferecimento do Dia",
      "Para começar a manhã unido a Deus",
      PrayerCategory.ManhaENoite,
      null,
      "Senhor meu Deus, obrigado por este novo dia que começa. Ofereço-Vos, pelas mãos imaculadas de Maria, todas as minhas orações, trabalhos, alegrias e sofrimentos de hoje.\n\n" +
      "Dai-me um coração sereno, atento aos irmãos e fiel à vossa vontade em cada decisão. Abençoai minha família, meu trabalho e todos aqueles por quem devo rezar. Amém."),
    new(
      "oracao_noite",
      "Oração da Noite",
      "Exame de consciência e entrega antes do descanso",
      PrayerCategory.ManhaENoite,
      null,
      "Meu Deus, chego ao fim deste dia e Vos dou graças por todos os benefícios recebidos. Perdão pelas faltas cometidas por pensamentos, palavras, atos e omissões.\n\n" +
      "Em vossas mãos, Senhor, entrego o meu espírito. Visitai esta casa, afastai dela toda perturbação e concedei-nos uma noite tranquila e um despertar em paz. Amém."),
    new(
      "anjo_da_guarda",
      "Oração ao Santo Anjo da Guarda",
      "Companheiro celeste na caminhada diária",
      PrayerCategory.ManhaENoite,
      "Angele Dei",
      "Santo Anjo do Senhor, meu zeloso guardador, se a ti me confiou a piedade divina, sempre me rege, me guarda, me governa e me ilumina. Amém."),
    new(
      "ato_contricao",
      "Ato de Contrição",
      "Arrependimento sincero e confiança na misericórdia",
      PrayerCategory.Essenciais,
      null,
      "Meu Deus, eu me arrependo de todo o coração de Vos ter ofendido, porque sois tão bom e amável.\n\n" +
      "Prometo, com a vossa graça, esforçar-me para ser bom e evitar as ocasiões de pecado. Meu Jesus, misericórdia! Amém."),
    new(
      "sao_francisco",
      "Oração da Paz (São Francisco)",
      "Instrumento da paz e da caridade cristã",
      PrayerCategory.Santos,
      null,
      "Senhor, fazei-me instrumento de vossa paz.\n" +
      "Onde houver ódio, que eu leve o amor;\n" +
      "Onde houver ofensa, que eu leve o perdão;\n" +
      "Onde houver discórdia, que eu leve a união;\n" +
      "Onde houver dúvida, que eu leve a fé;\n" +
      "Onde houver erro, que eu leve a verdade;\n" +
      "Onde houver desespero, que eu leve a esperança;\n" +
      "Onde houver tristeza, que eu leve a alegria;\n" +
      "Onde houver trevas, que eu leve a luz.\n\n" +
      "Ó Mestre, fazei que eu procure mais consolar que ser consolado; compreender que ser compreendido; amar que ser amado.\n\n" +
      "Pois é dando que se recebe, é perdoando que se é perdoado, e é morrendo que se vive para a vida eterna. Amém."),
    new(
      "sao_jose_oracao",
      "Oração a São José",
      "Patrono da Igreja Universal e das famílias",
      PrayerCategory.Santos,
      null,
      PrayerCatalogTexts.SaoJoseOracao)
  ];

  /// <summary>
  /// Busca oração pelo identificador estável.
  /// </summary>
  /// <param name="id">Identificador da oração.</param>
  /// <returns>Oração ou falha <see cref="PrayerErrors.NotFound"/>.</returns>
  public static Result<Prayer> GetById(string id)
  {
    if (string.IsNullOrWhiteSpace(id))
    {
      return Result.Failure<Prayer>(PrayerErrors.NotFound);
    }

    var prayer = AllPrayers.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.Ordinal));
    return prayer is null
      ? Result.Failure<Prayer>(PrayerErrors.NotFound)
      : Result.Success(prayer);
  }
}