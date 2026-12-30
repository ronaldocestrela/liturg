namespace Liturg.Modules.Bible.Domain;

/// <summary>
/// Versículo individual pertencente a um capítulo da Bíblia Católica.
/// </summary>
/// <param name="Number">Número do versículo dentro do capítulo (positivo).</param>
/// <param name="Text">Texto integral do versículo.</param>
public sealed record BibleVerse(int Number, string Text);
