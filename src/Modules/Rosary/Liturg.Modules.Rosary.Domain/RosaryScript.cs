namespace Liturg.Modules.Rosary.Domain;

/// <summary>
/// Monta o roteiro passo a passo de cada tipo de terço.
/// </summary>
public static class RosaryScript
{
  /// <summary>
  /// Constrói os passos do roteiro para o tipo e conjunto informados.
  /// </summary>
  public static IReadOnlyList<RosaryStep> Build(RosaryKind kind, MysterySetId mysterySet) =>
    kind switch
    {
      RosaryKind.SantoTerco => BuildHolyRosary(mysterySet),
      RosaryKind.DivinaMisericordia => BuildDivineMercy(),
      RosaryKind.SaoJose => BuildSaintJoseph(),
      _ => BuildHolyRosary(mysterySet)
    };

  private static string MysteryAdjective(MysterySetId set) => set switch
  {
    MysterySetId.Gozosos => "Gozoso",
    MysterySetId.Dolorosos => "Doloroso",
    MysterySetId.Gloriosos => "Glorioso",
    MysterySetId.Luminosos => "Luminoso",
    _ => "Gozoso"
  };

  private static IReadOnlyList<RosaryStep> BuildHolyRosary(MysterySetId mysterySet)
  {
    var steps = new List<RosaryStep>();
    var idx = 0;
    var adjective = MysteryAdjective(mysterySet);

    void Add(
      string section,
      string title,
      string text,
      BeadKind kind,
      int decade,
      int aveIndex = 0,
      RosaryMystery? mystery = null)
    {
      steps.Add(new RosaryStep(idx++, section, title, text, kind, decade, aveIndex, mystery));
    }

    Add("Início", "Sinal da Cruz e Oferecimento",
      $"{RosaryPrayerTexts.SinalDaCruz}\n\n{RosaryPrayerTexts.OferecimentoTerco}",
      BeadKind.IntroCross, 0);
    Add("Início • Cruz", "Creio (Símbolo dos Apóstolos)", RosaryPrayerTexts.Creio, BeadKind.IntroCross, 0);
    Add("Início • 1ª Conta Grande", "Pai-Nosso", RosaryPrayerTexts.PaiNosso, BeadKind.IntroBead, 0);
    Add("Início • 1ª Ave-Maria", "Em honra a Deus Pai (Fé)", RosaryPrayerTexts.AveMaria, BeadKind.IntroBead, 0, 1);
    Add("Início • 2ª Ave-Maria", "Em honra a Deus Filho (Esperança)", RosaryPrayerTexts.AveMaria, BeadKind.IntroBead, 0, 2);
    Add("Início • 3ª Ave-Maria", "Em honra ao Espírito Santo (Caridade)", RosaryPrayerTexts.AveMaria, BeadKind.IntroBead, 0, 3);
    Add("Início", "Glória ao Pai", RosaryPrayerTexts.Gloria, BeadKind.IntroBead, 0);

    foreach (var mystery in RosaryMysteryCatalog.ForSet(mysterySet))
    {
      var decadeLabel = $"{mystery.Number}º Mistério {adjective}";

      Add(
        decadeLabel,
        $"{mystery.Number}º Mistério: {mystery.Title}",
        $"{mystery.Meditation}\n\nReferência Bíblica: {mystery.ScriptureRef}\nFruto do Mistério: {mystery.Fruit}",
        BeadKind.MysteryAnnounce,
        mystery.Number,
        0,
        mystery);
      Add($"{decadeLabel} • Pai-Nosso", "Pai-Nosso", RosaryPrayerTexts.PaiNosso,
        BeadKind.DecadePater, mystery.Number, 0, mystery);
      for (var ave = 1; ave <= 10; ave++)
      {
        Add($"{decadeLabel} • Ave-Maria {ave} de 10", $"Ave-Maria ({ave}/10)", RosaryPrayerTexts.AveMaria,
          BeadKind.DecadeAve, mystery.Number, ave, mystery);
      }

      Add($"{decadeLabel} • Encerramento", "Glória ao Pai e Ó Meu Jesus",
        $"{RosaryPrayerTexts.Gloria}\n\n{RosaryPrayerTexts.JaculatoriaFatima}",
        BeadKind.DecadeGlory, mystery.Number, 10, mystery);
    }

    Add("Encerramento", "Agradecimento e Salve Rainha",
      $"{RosaryPrayerTexts.Agradecimento}\n\n{RosaryPrayerTexts.SalveRainha}",
      BeadKind.Closing, 6);

    return steps;
  }

  private static IReadOnlyList<RosaryStep> BuildDivineMercy()
  {
    var steps = new List<RosaryStep>();
    var idx = 0;

    void Add(string section, string title, string text, BeadKind kind, int decade, int ave = 0) =>
      steps.Add(new RosaryStep(idx++, section, title, text, kind, decade, ave, null));

    Add("Início", "Sinal da Cruz", RosaryPrayerTexts.SinalDaCruz, BeadKind.IntroCross, 0);
    Add("Início • 1ª Conta", "Pai-Nosso", RosaryPrayerTexts.PaiNosso, BeadKind.IntroBead, 0, 1);
    Add("Início • 2ª Conta", "Ave-Maria", RosaryPrayerTexts.AveMaria, BeadKind.IntroBead, 0, 2);
    Add("Início • 3ª Conta", "Creio (Símbolo dos Apóstolos)", RosaryPrayerTexts.Creio, BeadKind.IntroBead, 0, 3);

    var intentions = new[]
    {
      "Oferecemos esta dezena pela conversão dos pecadores e pela paz no mundo.",
      "Oferecemos esta dezena pelos enfermos, aflitos e agonizantes.",
      "Oferecemos esta dezena pela Santa Igreja, pelo Papa, bispos e sacerdotes.",
      "Oferecemos esta dezena pelas famílias e pelos jovens.",
      "Oferecemos esta dezena pelas almas do Purgatório e em ação de graças."
    };

    for (var decade = 1; decade <= 5; decade++)
    {
      Add(
        $"{decade}ª Dezena • Conta Grande",
        "Eterno Pai",
        $"{RosaryPrayerTexts.MisericordiaEternoPai}\n\nIntenção: {intentions[decade - 1]}",
        BeadKind.DecadePater,
        decade);
      for (var bead = 1; bead <= 10; bead++)
      {
        Add(
          $"{decade}ª Dezena • Conta {bead} de 10",
          $"Pela Sua dolorosa Paixão ({bead}/10)",
          RosaryPrayerTexts.MisericordiaPaixao,
          BeadKind.DecadeAve,
          decade,
          bead);
      }
    }

    Add("Encerramento", "Oração Final da Misericórdia", RosaryPrayerTexts.MisericordiaTrisagio, BeadKind.Closing, 6);
    return steps;
  }

  private static IReadOnlyList<RosaryStep> BuildSaintJoseph()
  {
    var steps = new List<RosaryStep>();
    var idx = 0;

    void Add(string section, string title, string text, BeadKind kind, int decade, int ave = 0) =>
      steps.Add(new RosaryStep(idx++, section, title, text, kind, decade, ave, null));

    Add("Início", "Sinal da Cruz e Creio",
      $"{RosaryPrayerTexts.SinalDaCruz}\n\n{RosaryPrayerTexts.Creio}",
      BeadKind.IntroCross, 0);
    Add("Início", "Pai-Nosso", RosaryPrayerTexts.PaiNosso, BeadKind.IntroBead, 0);

    var themes = new[]
    {
      "1º Mistério: São José, Esposo fiel da Virgem Maria",
      "2º Mistério: São José, Protetor do Menino Jesus em Belém",
      "3º Mistério: São José, Guardião na fuga para o Egito",
      "4º Mistério: São José, Modelo dos trabalhadores em Nazaré",
      "5º Mistério: São José, Patrono da boa morte e da Santa Igreja"
    };

    for (var decade = 1; decade <= 5; decade++)
    {
      Add(
        $"{decade}ª Dezena • Conta Grande",
        themes[decade - 1],
        RosaryPrayerTexts.SaoJoseContaGrande,
        BeadKind.DecadePater,
        decade);
      for (var bead = 1; bead <= 10; bead++)
      {
        Add(
          $"{decade}ª Dezena • Conta {bead} de 10",
          $"São José, valei-me! ({bead}/10)",
          RosaryPrayerTexts.SaoJoseContaPequena,
          BeadKind.DecadeAve,
          decade,
          bead);
      }

      Add(
        $"{decade}ª Dezena • Glória",
        "Glória ao Pai",
        $"{RosaryPrayerTexts.Gloria}\n\nSão José, rogai por nós!",
        BeadKind.DecadeGlory,
        decade,
        10);
    }

    Add("Encerramento", "Oração a São José", RosaryPrayerTexts.SaoJoseOracaoFinal, BeadKind.Closing, 6);
    return steps;
  }
}