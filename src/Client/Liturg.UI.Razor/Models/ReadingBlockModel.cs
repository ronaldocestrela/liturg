namespace Liturg.UI.Razor.Models;

/// <summary>
/// Bloco de leitura sagrada com kicker, título e corpo.
/// </summary>
public sealed record ReadingBlockModel(string Kicker, string Title, string Body);