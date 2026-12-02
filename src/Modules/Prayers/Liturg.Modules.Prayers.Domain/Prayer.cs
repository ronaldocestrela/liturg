namespace Liturg.Modules.Prayers.Domain;

/// <summary>
/// Oração tradicional do catálogo embutido.
/// </summary>
/// <param name="Id">Identificador estável (ex.: <c>pai_nosso</c>).</param>
/// <param name="Title">Título em português.</param>
/// <param name="Subtitle">Descrição curta devocional.</param>
/// <param name="Category">Categoria de agrupamento na interface.</param>
/// <param name="LatinTitle">Título latino opcional.</param>
/// <param name="Text">Texto integral da oração.</param>
public sealed record Prayer(
  string Id,
  string Title,
  string Subtitle,
  PrayerCategory Category,
  string? LatinTitle,
  string Text);