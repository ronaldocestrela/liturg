using Liturg.Client.Shared.Services;
using Liturg.UI.Razor;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes de montagem dos textos compartilháveis com CTA contextual e feedback de cópia.
/// </summary>
public sealed class ShareTextBuilderTests
{
  /// <summary>
  /// Oração inclui título, corpo e rodapé contextual de orações com link oficial.
  /// </summary>
  [Fact]
  public void BuildPrayer_appends_prayer_cta_and_app_url()
  {
    var text = ShareTextBuilder.BuildPrayer("Ave Maria", "Ave Maria, cheia de graça...");

    Assert.Equal(
      "Ave Maria\n\nAve Maria, cheia de graça...\n\n— Reze e encontre outras orações no LITURG\nhttps://liturg.app",
      text);
  }

  /// <summary>
  /// Conclusão do Santo Terço inclui os mistérios rezados e o CTA do terço.
  /// </summary>
  [Fact]
  public void BuildRosaryCompletion_formats_santo_terco_with_mysteries()
  {
    var text = ShareTextBuilder.BuildRosaryCompletion("Santo Terço", "Mistérios Gozosos");

    Assert.Equal(
      "Acabei de rezar o Santo Terço (Mistérios Gozosos).\nQue a paz de Cristo permaneça em seu coração.\n\n— Reze o Terço guiado no LITURG\nhttps://liturg.app",
      text);
  }

  /// <summary>
  /// Conclusão de terço devocional omite parênteses quando não há conjunto de mistérios.
  /// </summary>
  [Fact]
  public void BuildRosaryCompletion_formats_devotional_without_mysteries()
  {
    var text = ShareTextBuilder.BuildRosaryCompletion("Terço da Divina Misericórdia");

    Assert.Equal(
      "Acabei de rezar o Terço da Divina Misericórdia.\nQue a paz de Cristo permaneça em seu coração.\n\n— Reze o Terço guiado no LITURG\nhttps://liturg.app",
      text);
  }

  /// <summary>
  /// Convite do Hub de Terços inclui mistérios do dia, dias da semana, descrição e CTA.
  /// </summary>
  [Fact]
  public void BuildRosaryHubInvite_formats_today_mysteries_and_cta()
  {
    var text = ShareTextBuilder.BuildRosaryHubInvite(
      "Mistérios Gloriosos",
      "Quartas e domingos",
      "Contemplação da Ressurreição e da glória de Cristo.");

    Assert.Equal(
      "Hoje é dia de meditar os Mistérios Gloriosos (Quartas e domingos).\nContemplação da Ressurreição e da glória de Cristo.\n\n— Reze o Terço guiado no LITURG\nhttps://liturg.app",
      text);
    Assert.EndsWith(ProductMark.RosaryShareFooter, text);
  }

  /// <summary>
  /// Serviço de feedback exibe mensagem e permite ocultação manual.
  /// </summary>
  [Fact]
  public void ShareFeedbackService_shows_and_dismisses_message()
  {
    using var service = new ShareFeedbackService(TimeSpan.Zero);
    var notifications = 0;
    service.Changed += () => notifications++;

    service.Show("Copiado para a área de transferência");
    Assert.Equal("Copiado para a área de transferência", service.Message);
    Assert.Equal(1, notifications);

    service.Dismiss();
    Assert.Null(service.Message);
    Assert.Equal(2, notifications);
  }
}
