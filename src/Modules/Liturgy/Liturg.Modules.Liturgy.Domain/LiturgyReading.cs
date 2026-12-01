namespace Liturg.Modules.Liturgy.Domain;

/// <summary>
/// Leitura bíblica (1ª, 2ª ou Evangelho).
/// </summary>
/// <param name="Reference">Referência canônica.</param>
/// <param name="Title">Título editorial da leitura.</param>
/// <param name="Text">Texto integral para leitura.</param>
public sealed record LiturgyReading(string Reference, string Title, string Text);