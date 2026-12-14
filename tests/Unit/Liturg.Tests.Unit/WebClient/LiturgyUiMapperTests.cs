using Liturg.Client.Shared.ApiContracts;
using Liturg.Client.Shared.Services;
using Liturg.Modules.Liturgy.Domain;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Models;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Valida o mapeamento de leituras e aclamações finais por aba em <see cref="LiturgyUiMapper"/>.
/// </summary>
public sealed class LiturgyUiMapperTests
{
  [Fact]
  public void FromJson_evangelho_usa_aclamacao_palavra_da_salvacao()
  {
    var screen = LiturgyUiMapper.FromJson(SampleJson(), "evangelho", isSelectedDateToday: true);

    Assert.Equal(
      new AcclamationModel("Palavra da Salvação.", "Glória a vós, Senhor."),
      screen.Acclamation);
  }

  [Fact]
  public void FromDomain_evangelho_usa_aclamacao_palavra_da_salvacao()
  {
    var screen = LiturgyUiMapper.FromDomain(
      SampleDomain(),
      new DateOnly(2026, 6, 7),
      "evangelho",
      isSelectedDateToday: true);

    Assert.Equal(
      new AcclamationModel("Palavra da Salvação.", "Glória a vós, Senhor."),
      screen.Acclamation);
  }

  [Theory]
  [InlineData("primeira")]
  [InlineData("segunda")]
  public void Leituras_comuns_mantem_aclamacao_palavra_do_senhor(string tabId)
  {
    var screen = LiturgyUiMapper.FromJson(SampleJson(), tabId, isSelectedDateToday: true);

    Assert.Equal(
      new AcclamationModel("Palavra do Senhor.", "Graças a Deus."),
      screen.Acclamation);
  }

  [Theory]
  [InlineData("salmo")]
  [InlineData("oracoes")]
  public void Salmo_e_oracoes_nao_possuem_aclamacao(string tabId)
  {
    var screen = LiturgyUiMapper.FromJson(SampleJson(), tabId, isSelectedDateToday: true);

    Assert.Null(screen.Acclamation);
  }

  private static LiturgyDayJson SampleJson() =>
    new(
      "2026-06-07",
      "7 de junho de 2026",
      "Domingo",
      "Domingo",
      new LiturgyColorJson("Verde", "#2A6647"),
      new LiturgyReadingJson("Gn 1,1-5", "1ª Leitura", "Texto da primeira leitura"),
      new LiturgyPsalmJson("Sl 22", "O Senhor é o pastor que me conduz.", "Texto do salmo"),
      new LiturgyReadingJson("Rm 8,1-4", "2ª Leitura", "Texto da segunda leitura"),
      new LiturgyReadingJson("Jo 3,16-18", "Evangelho", "Texto do evangelho"),
      new LiturgyPrayersJson("", "Coleta", "", "", ""),
      "",
      "AoVivo");

  private static DailyLiturgy SampleDomain() =>
    new(
      "2026-06-07",
      "7 de junho de 2026",
      "Domingo",
      "Domingo",
      LiturgicalColor.Verde,
      new LiturgyReading("Gn 1,1-5", "1ª Leitura", "Texto da primeira leitura"),
      new LiturgyPsalm("Sl 22", "O Senhor é o pastor que me conduz.", "Texto do salmo"),
      new LiturgyReading("Rm 8,1-4", "2ª Leitura", "Texto da segunda leitura"),
      new LiturgyReading("Jo 3,16-18", "Evangelho", "Texto do evangelho"),
      new LiturgyPrayers("", "Coleta", "", "", ""),
      "",
      LiturgySource.CatalogoOffline);
}
