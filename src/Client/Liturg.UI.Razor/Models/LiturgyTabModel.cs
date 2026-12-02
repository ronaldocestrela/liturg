namespace Liturg.UI.Razor.Models;

/// <summary>
/// Aba visível na tela de liturgia.
/// </summary>
public sealed record LiturgyTabModel(string Id, string Label, bool IsSelected);