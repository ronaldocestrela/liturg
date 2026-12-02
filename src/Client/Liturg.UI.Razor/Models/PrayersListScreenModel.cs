namespace Liturg.UI.Razor.Models;

/// <summary>
/// Estado da lista de orações com busca e filtro recebidos.
/// </summary>
public sealed record PrayersListScreenModel(
  string SearchQuery,
  string SelectedCategoryId,
  IReadOnlyList<string> CategoryIds,
  IReadOnlyList<PrayerListItemModel> Items);