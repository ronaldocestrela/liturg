namespace Liturg.UI.Razor.Models;

/// <summary>
/// Seção estruturada de um documento legal exibido no LITURG.
/// </summary>
/// <param name="Heading">Título da seção.</param>
/// <param name="Paragraphs">Parágrafos explicativos da seção.</param>
/// <param name="Bullets">Itens em lista opcional da seção.</param>
public sealed record LegalSectionModel(
  string Heading,
  IReadOnlyList<string> Paragraphs,
  IReadOnlyList<string>? Bullets = null);

/// <summary>
/// Modelo visual completo de um documento legal (Termos de Serviço ou Política de Privacidade).
/// </summary>
/// <param name="Kicker">Sobretítulo curto exibido na barra superior.</param>
/// <param name="Title">Título principal do documento.</param>
/// <param name="LastUpdatedLabel">Rótulo com a data da última atualização.</param>
/// <param name="Intro">Parágrafo introdutório apresentado antes das seções.</param>
/// <param name="Sections">Seções numeradas do documento.</param>
/// <param name="RelatedLinkLabel">Rótulo do link para o documento legal complementar.</param>
/// <param name="RelatedLinkHref">Rota interna do documento legal complementar.</param>
public sealed record LegalDocumentModel(
  string Kicker,
  string Title,
  string LastUpdatedLabel,
  string Intro,
  IReadOnlyList<LegalSectionModel> Sections,
  string RelatedLinkLabel,
  string RelatedLinkHref);
