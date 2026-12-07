namespace Liturg.UI.Razor.Models;

/// <summary>
/// Item de oração favorita exibido na aba de Favoritos da tela de Conta.
/// </summary>
/// <param name="Id">Identificador estável da oração.</param>
/// <param name="CategoryLabel">Rótulo da categoria litúrgica ou devocional em destaque.</param>
/// <param name="Title">Título principal da oração em Português.</param>
/// <param name="LatinTitle">Título tradicional em latim, quando aplicável.</param>
public sealed record AccountFavoriteItemModel(
  string Id,
  string CategoryLabel,
  string Title,
  string? LatinTitle = null);
