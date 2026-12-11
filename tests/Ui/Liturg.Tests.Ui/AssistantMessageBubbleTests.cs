using Bunit;
using Liturg.UI.Razor.Components;
using Liturg.UI.Razor.Models;

namespace Liturg.Tests.Ui;

/// <summary>
/// Testes de interface (bUnit) da renderização segura de Markdown no balão de mensagem do Assistente (ADR-0048).
/// </summary>
public sealed class AssistantMessageBubbleTests
{
  [Fact]
  public void Resposta_do_assistente_interpreta_negrito_com_aspas_tipograficas_e_multiplos_paragrafos()
  {
    using var ctx = new BunitContext();
    const string content =
      "A expressão é **“praticar a castidade na continência”**. Nesse contexto, quer dizer que quem não é casado se abstém de relações sexuais. Para os noivos, isso também significa reservar para o casamento as manifestações de ternura próprias do amor conjugal (cf. CIC, nn. 2349–2350).\n\n" +
      "O Catecismo apresenta a continência no noivado como uma oportunidade de aprender a fidelidade, crescer no respeito mútuo e ajudar um ao outro a viver a castidade (cf. CIC, n. 2350).";

    var message = new AssistantMessageModel(Guid.NewGuid(), IsUser: false, content, []);
    var cut = ctx.Render<AssistantMessageBubble>(parameters => parameters.Add(p => p.Message, message));

    var container = cut.Find("[data-assistant-markdown=\"true\"]");
    var paragraphs = container.QuerySelectorAll("p");
    Assert.Equal(2, paragraphs.Length);

    var strong = container.QuerySelector("strong");
    Assert.NotNull(strong);
    Assert.Equal("“praticar a castidade na continência”", strong.TextContent);
    Assert.DoesNotContain("**", container.TextContent, StringComparison.Ordinal);
  }

  [Fact]
  public void Resposta_do_assistente_renderiza_elementos_markdown_comuns()
  {
    using var ctx = new BunitContext();
    const string content = """
      ### Ensinamento da Igreja

      A *caridade* é a virtude teologal suprema:

      - Amar a Deus sobre todas as coisas
      - Amar ao próximo como a si mesmo

      1. Primeiro passo
      2. Segundo passo

      > "Deus é amor" (1Jo 4,8).

      Consulte `CIC, n. 1822`.
      """;

    var message = new AssistantMessageModel(Guid.NewGuid(), IsUser: false, content, []);
    var cut = ctx.Render<AssistantMessageBubble>(parameters => parameters.Add(p => p.Message, message));

    var container = cut.Find("[data-assistant-markdown=\"true\"]");
    Assert.Equal("Ensinamento da Igreja", container.QuerySelector("h3")?.TextContent);
    Assert.Equal("caridade", container.QuerySelector("em")?.TextContent);
    Assert.Equal(2, container.QuerySelectorAll("ul > li").Length);
    Assert.Equal(2, container.QuerySelectorAll("ol > li").Length);
    Assert.NotNull(container.QuerySelector("blockquote"));
    Assert.Equal("CIC, n. 1822", container.QuerySelector("code")?.TextContent);
  }

  [Fact]
  public void Resposta_do_assistente_escapa_html_bruto_e_bloqueia_xss()
  {
    using var ctx = new BunitContext();
    const string content =
      "Texto seguro <script>alert('xss')</script> e <img src=\"x\" onerror=\"alert(1)\" />.\n\n" +
      "Link malicioso: [clique aqui](javascript:alert(1)) e [dados](data:text/html,<script>alert(1)</script>).\n\n" +
      "Imagem externa: ![logo](https://exemplo.test/tracker.png).";

    var message = new AssistantMessageModel(Guid.NewGuid(), IsUser: false, content, []);
    var cut = ctx.Render<AssistantMessageBubble>(parameters => parameters.Add(p => p.Message, message));

    var container = cut.Find("[data-assistant-markdown=\"true\"]");
    Assert.Empty(container.QuerySelectorAll("script"));
    Assert.Empty(container.QuerySelectorAll("img"));
    Assert.Empty(container.QuerySelectorAll("iframe"));

    foreach (var anchor in container.QuerySelectorAll("a"))
    {
      var href = anchor.GetAttribute("href") ?? string.Empty;
      Assert.DoesNotContain("javascript:", href, StringComparison.OrdinalIgnoreCase);
      Assert.DoesNotContain("data:", href, StringComparison.OrdinalIgnoreCase);
    }

    Assert.Contains("<script>", container.TextContent, StringComparison.Ordinal);
  }

  [Fact]
  public void Links_externos_validos_abrem_em_nova_aba_com_rel_seguro()
  {
    using var ctx = new BunitContext();
    const string content = "Consulte o [Catecismo no Vaticano](https://www.vatican.va/archive/cathechism_po/index_new/prima-pagina-cic_po.html).";

    var message = new AssistantMessageModel(Guid.NewGuid(), IsUser: false, content, []);
    var cut = ctx.Render<AssistantMessageBubble>(parameters => parameters.Add(p => p.Message, message));

    var link = cut.Find("[data-assistant-markdown=\"true\"] a");
    Assert.Equal("https://www.vatican.va/archive/cathechism_po/index_new/prima-pagina-cic_po.html", link.GetAttribute("href"));
    Assert.Equal("_blank", link.GetAttribute("target"));
    Assert.Equal("noopener noreferrer", link.GetAttribute("rel"));
  }

  [Fact]
  public void Mensagem_do_usuario_permanece_como_texto_puro_sem_interpretar_markdown()
  {
    using var ctx = new BunitContext();
    var message = new AssistantMessageModel(Guid.NewGuid(), IsUser: true, "O que significa **castidade** no CIC?", []);
    var cut = ctx.Render<AssistantMessageBubble>(parameters => parameters.Add(p => p.Message, message));

    Assert.Empty(cut.FindAll("[data-assistant-markdown=\"true\"]"));
    Assert.Empty(cut.FindAll("strong"));
    var text = cut.Find(".assistant-message-text");
    Assert.Equal("O que significa **castidade** no CIC?", text.TextContent);
  }

  [Fact]
  public void Streaming_progressivo_atualiza_markdown_e_preserva_indicador_ativo()
  {
    using var ctx = new BunitContext();
    var id = Guid.NewGuid();

    var partialMessage = new AssistantMessageModel(id, IsUser: false, "A expressão é **“praticar", [], IsStreaming: true);
    var cut = ctx.Render<AssistantMessageBubble>(parameters => parameters.Add(p => p.Message, partialMessage));

    Assert.NotNull(cut.Find(".assistant-streaming-dot"));
    Assert.Contains("praticar", cut.Find("[data-assistant-markdown=\"true\"]").TextContent, StringComparison.Ordinal);

    var completedMessage = new AssistantMessageModel(id, IsUser: false, "A expressão é **“praticar a castidade”**.", [], IsStreaming: false);
    cut.Render(parameters => parameters.Add(p => p.Message, completedMessage));

    Assert.Empty(cut.FindAll(".assistant-streaming-dot"));
    var strong = cut.Find("[data-assistant-markdown=\"true\"] strong");
    Assert.Equal("“praticar a castidade”", strong.TextContent);
  }
}
