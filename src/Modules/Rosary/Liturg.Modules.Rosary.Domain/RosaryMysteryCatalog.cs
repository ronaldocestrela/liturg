namespace Liturg.Modules.Rosary.Domain;

/// <summary>
/// Mistérios marianos embutidos por conjunto, portados do protótipo.
/// </summary>
public static class RosaryMysteryCatalog
{
  /// <summary>
  /// Retorna os cinco mistérios do conjunto informado.
  /// </summary>
  public static IReadOnlyList<RosaryMystery> ForSet(MysterySetId set) => set switch
  {
    MysterySetId.Gozosos => Gozosos,
    MysterySetId.Dolorosos => Dolorosos,
    MysterySetId.Gloriosos => Gloriosos,
    MysterySetId.Luminosos => Luminosos,
    _ => Gozosos
  };

  private static readonly IReadOnlyList<RosaryMystery> Gozosos =
  [
    new(1, "A Anunciação do Anjo a Maria", "Lc 1, 26-38",
      "Humildade e Docilidade à vontade de Deus",
      "Contemplemos o Arcanjo Gabriel anunciando a Maria que ela conceberá o Salvador. Com o seu 'Faça-se em mim segundo a vossa palavra', Maria abre as portas do mundo à graça."),
  new(2, "A Visitação de Maria a Santa Isabel", "Lc 1, 39-56",
      "Caridade fraterna e serviço solícito",
      "Maria põe-se a caminho apressadamente para servir sua prima Isabel. Ao som da sua saudação, João Batista estremece de alegria e Maria entoa o cântico do Magnificat."),
    new(3, "O Nascimento de Jesus em Belém", "Lc 2, 1-20",
      "Pobreza de espírito e desprendimento",
      "Na simplicidade de uma gruta em Belém, o Verbo de Deus nasce envolto em faixas e deitado numa manjedoura. Os anjos cantam glória a Deus e paz aos homens por Ele amados."),
    new(4, "A Apresentação do Menino Jesus no Templo", "Lc 2, 22-35",
      "Obediência e pureza de coração",
      "José e Maria apresentam o Menino Jesus ao Senhor no Templo de Jerusalém. O velho Simeão reconhece Nele a Luz para iluminar as nações e a glória do povo de Israel."),
    new(5, "O Encontro do Menino Jesus no Templo", "Lc 2, 41-52",
      "Busca fiel de Jesus em todas as coisas",
      "Após três dias de angustiada procura, Maria e José reencontram Jesus sentado entre os doutores da Lei, ocupado nas coisas do Pai, e Ele desce com eles para Nazaré.")
  ];

  private static readonly IReadOnlyList<RosaryMystery> Dolorosos =
  [
    new(1, "A Agonia de Jesus no Horto das Oliveiras", "Mt 26, 36-46",
      "Contrição pelos pecados e abandono em Deus",
      "No Getsêmani, Jesus reza em profunda angústia até suar sangue, aceitando o cálice da Paixão: 'Pai, não se faça a minha vontade, mas a Tua'."),
    new(2, "A Flagelação de Jesus atado à coluna", "Jo 19, 1",
      "Mortificação e pureza dos sentidos",
      "O Inocente entrega seu corpo aos açoites cruéis para curar nossas feridas e resgatar-nos da escravidão do pecado."),
    new(3, "A Coroação de Espinhos", "Mt 27, 27-31",
      "Humildade diante das humilhações",
      "Os soldados tecem uma coroa de espinhos e zombam do Rei do universo. Jesus acolhe em silêncio a dor e o escárnio com mansidão infinita."),
    new(4, "Jesus carrega a Cruz a caminho do Calvário", "Jo 19, 17",
      "Paciência nas provações cotidianas",
      "Ferido e exausto, o Senhor abraça o madeiro da Cruz e caminha para o Gólgota, encontrando o olhar fiel de Sua Mãe e a ajuda de Simão de Cirene."),
    new(5, "A Crucifixão e Morte de Nosso Senhor", "Lc 23, 33-46",
      "Amor redentor, perdão e salvação das almas",
      "Elevado na Cruz, Jesus perdoa os seus algozes, entrega-nos Maria por Mãe e confia Seu espírito ao Pai, consumando a obra da nossa redenção.")
  ];

  private static readonly IReadOnlyList<RosaryMystery> Gloriosos =
  [
    new(1, "A Ressurreição de Nosso Senhor Jesus Cristo", "Mc 16, 1-8",
      "Fé viva e esperança inabalável",
      "Na aurora do primeiro dia da semana, Cristo vence definitivamente a morte e o pecado, enchendo a criação de vida nova e luz pascal."),
    new(2, "A Ascensão de Jesus aos Céus", "At 1, 6-11",
      "Desejo do Céu e ardor missionário",
      "Quarenta dias após a Ressurreição, Jesus eleva-se à direita do Pai, enviando os discípulos a anunciar o Evangelho a toda a terra."),
    new(3, "A Vinda do Espírito Santo sobre os Apóstolos", "At 2, 1-13",
      "Sabedoria, fortaleza e amor divino",
      "Reunidos em oração com Maria no Cenáculo, os Apóstolos recebem o Espírito Santo em línguas de fogo e saem corajosamente para testemunhar Cristo."),
    new(4, "A Assunção de Nossa Senhora aos Céus", "Ap 12, 1",
      "Graça de uma boa morte e devoção filial a Maria",
      "Terminado o curso da sua vida terrena, a Imaculada Mãe de Deus é elevada em corpo e alma à glória celeste, sinal de consolação e esperança para a Igreja."),
    new(5, "A Coroação de Maria como Rainha do Céu e da Terra", "Ap 12, 1; Jt 15, 9",
      "Perseverança final e confiança na intercessão de Maria",
      "A Santíssima Trindade coroa Maria como Rainha dos Anjos e dos Santos, nossa advogada e mãe solícita junto ao trono da graça.")
  ];

  private static readonly IReadOnlyList<RosaryMystery> Luminosos =
  [
    new(1, "O Batismo de Jesus no rio Jordão", "Mt 3, 13-17",
      "Fidelidade às promessas do nosso Batismo",
      "Ao descer às águas do Jordão, os céus se abrem, o Espírito desce como pomba e o Pai proclama: 'Este é o meu Filho amado, no qual eu pus o meu agrado'."),
    new(2, "A Autorrevelação de Jesus nas Bodas de Caná", "Jo 2, 1-12",
      "Confiança em Deus pela intercessão de Maria",
      "Atendendo ao pedido atento de Maria, Jesus transforma a água em vinho novo, inaugurando os sinais do Reino e ensinando-nos: 'Fazei tudo o que Ele vos disser'."),
    new(3, "O Anúncio do Reino de Deus e o Convite à Conversão", "Mc 1, 14-15",
      "Conversão sincera e acolhida do Evangelho",
      "Jesus percorre a Galileia proclamando a proximidade do Reino, curando os enfermos e perdoando os pecadores com infinita misericórdia."),
    new(4, "A Transfiguração de Jesus no Monte Tabor", "Lc 9, 28-36",
      "Vida de oração e contemplação da glória de Cristo",
      "Diante de Pedro, Tiago e João, o rosto de Jesus resplandece como o sol e o Pai nos convida a escutar o Seu Filho amado antes da subida à Cruz."),
    new(5, "A Instituição da Santíssima Eucaristia", "Mt 26, 26-29",
      "Amor ardente à Santa Missa e à Eucaristia",
      "Na Última Ceia, Jesus entrega-Se sob as espécies do pão e do vinho como alimento de vida eterna, permanecendo conosco até o fim dos tempos.")
  ];
}