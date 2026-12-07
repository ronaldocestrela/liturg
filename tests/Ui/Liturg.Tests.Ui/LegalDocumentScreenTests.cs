using Bunit;
using Liturg.UI.Razor.Models;
using Liturg.UI.Razor.Screens;

namespace Liturg.Tests.Ui;

/// <summary>
/// Testes de renderização da tela de documentos legais (Termos de Serviço e Política de Privacidade).
/// </summary>
public sealed class LegalDocumentScreenTests : BunitContext
{
  [Fact]
  public void LegalDocumentScreen_renderiza_titulo_secoes_e_link_complementar()
  {
    var backClicked = false;
    var document = new LegalDocumentModel(
      Kicker: "DOCUMENTO LEGAL",
      Title: "Termos de Serviço",
      LastUpdatedLabel: "Última atualização: 7 de dezembro de 2026",
      Intro: "Introdução de teste.",
      Sections:
      [
        new LegalSectionModel(
          "1. Sobre o serviço",
          ["Parágrafo principal."],
          ["Item de lista A", "Item de lista B"])
      ],
      RelatedLinkLabel: "Ler Política de Privacidade",
      RelatedLinkHref: "/privacidade");

    var cut = Render<LegalDocumentScreen>(parameters => parameters
      .Add(p => p.Document, document)
      .Add(p => p.OnBack, () => { backClicked = true; }));

    Assert.Equal("Termos de Serviço", cut.Find("h1").TextContent);
    Assert.Contains("1. Sobre o serviço", cut.Markup, StringComparison.Ordinal);
    Assert.Contains("Item de lista A", cut.Markup, StringComparison.Ordinal);

    var relatedLink = cut.Find("a.legal-link");
    Assert.Equal("/privacidade", relatedLink.GetAttribute("href"));
    Assert.Equal("Ler Política de Privacidade", relatedLink.TextContent);

    cut.Find("button[aria-label='Voltar']").Click();
    Assert.True(backClicked);
  }
}
