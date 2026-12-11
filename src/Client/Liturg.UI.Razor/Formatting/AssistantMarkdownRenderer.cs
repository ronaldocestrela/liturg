using Markdig;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.AspNetCore.Components;

namespace Liturg.UI.Razor.Formatting;

/// <summary>
/// Renderizador seguro de Markdown para respostas do Assistente LITURG, utilizando Markdig
/// com bloqueio de HTML bruto e sanitização de links/imagens na AST contra XSS (ADR-0048).
/// </summary>
public static class AssistantMarkdownRenderer
{
  private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
    .DisableHtml()
    .UsePipeTables()
    .UseEmphasisExtras()
    .Build();

  /// <summary>
  /// Converte texto Markdown em HTML seguro para exibição na interface do Assistente.
  /// </summary>
  /// <param name="markdown">Conteúdo em Markdown retornado pelo Assistente.</param>
  /// <returns>HTML sanitizado pronto para renderização.</returns>
  public static string RenderToHtml(string? markdown)
  {
    if (string.IsNullOrWhiteSpace(markdown))
    {
      return string.Empty;
    }

    var document = Markdown.Parse(markdown, Pipeline);
    SanitizeDocument(document);

    using var writer = new StringWriter();
    var renderer = new HtmlRenderer(writer);
    Pipeline.Setup(renderer);
    renderer.Render(document);
    writer.Flush();

    return writer.ToString();
  }

  /// <summary>
  /// Converte texto Markdown em <see cref="MarkupString"/> seguro para uso em componentes Blazor.
  /// </summary>
  /// <param name="markdown">Conteúdo em Markdown retornado pelo Assistente.</param>
  /// <returns><see cref="MarkupString"/> contendo o HTML sanitizado.</returns>
  public static MarkupString RenderToMarkupString(string? markdown) =>
    new(RenderToHtml(markdown));

  private static void SanitizeDocument(MarkdownDocument document)
  {
    // Materializa antes de mutar a árvore para evitar invalidação de iteradores.
    foreach (var link in document.Descendants<LinkInline>().ToList())
    {
      if (link.IsImage || !IsSafeUrl(link.Url))
      {
        UnwrapInline(link);
        continue;
      }

      ApplySafeLinkAttributes(link);
    }

    foreach (var autolink in document.Descendants<AutolinkInline>().ToList())
    {
      if (autolink.IsEmail)
      {
        continue;
      }

      if (!IsSafeUrl(autolink.Url))
      {
        autolink.InsertBefore(new LiteralInline(autolink.Url));
        autolink.Remove();
        continue;
      }

      ApplySafeLinkAttributes(autolink);
    }
  }

  private static bool IsSafeUrl(string? rawUrl)
  {
    if (string.IsNullOrWhiteSpace(rawUrl))
    {
      return false;
    }

    if (!Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out var uri))
    {
      return false;
    }

    return string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
      || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
      || string.Equals(uri.Scheme, Uri.UriSchemeMailto, StringComparison.OrdinalIgnoreCase);
  }

  private static void ApplySafeLinkAttributes(MarkdownObject node)
  {
    var attributes = node.GetAttributes();
    attributes.AddPropertyIfNotExist("target", "_blank");
    attributes.AddPropertyIfNotExist("rel", "noopener noreferrer");
  }

  private static void UnwrapInline(ContainerInline container)
  {
    var child = container.FirstChild;
    while (child is not null)
    {
      var next = child.NextSibling;
      child.Remove();
      container.InsertBefore(child);
      child = next;
    }

    container.Remove();
  }
}
