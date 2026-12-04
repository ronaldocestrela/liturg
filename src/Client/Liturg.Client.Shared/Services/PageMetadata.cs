namespace Liturg.Client.Shared.Services;

/// <summary>
/// Metadados de SEO, Open Graph, Twitter Card e dados estruturados de uma rota do LITURG.
/// </summary>
/// <param name="Title">Título completo da página exibido na aba do navegador e em cartões sociais.</param>
/// <param name="Description">Descrição sóbria e concisa do conteúdo da rota.</param>
/// <param name="CanonicalPath">Caminho canônico normalizado da rota (iniciado por <c>/</c>).</param>
/// <param name="OgType">Tipo Open Graph (<c>website</c> ou <c>article</c>).</param>
/// <param name="Robots">Diretiva de indexação (<c>index, follow</c> ou <c>noindex, nofollow</c>).</param>
/// <param name="ImagePath">Caminho relativo da imagem de compartilhamento social.</param>
/// <param name="ImageAlt">Texto alternativo acessível da imagem de compartilhamento.</param>
/// <param name="StructuredDataType">Tipo Schema.org para JSON-LD (<c>WebApplication</c> ou <c>Article</c>).</param>
public sealed record PageMetadata(
  string Title,
  string Description,
  string CanonicalPath,
  string OgType,
  string Robots,
  string ImagePath,
  string ImageAlt,
  string StructuredDataType);
