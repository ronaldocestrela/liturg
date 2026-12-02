using Liturg.Modules.Prayers.Domain;

namespace Liturg.Modules.Prayers.Application;

/// <summary>
/// Lista orações do catálogo com filtro opcional por categoria e termo de busca.
/// </summary>
public sealed class ListPrayers(IPrayerRepository repository)
{
  /// <summary>
  /// Filtra por categoria e busca em título, subtítulo e texto, sem diferenciar maiúsculas.
  /// </summary>
  /// <param name="category">Categoria opcional; nula devolve todas as categorias elegíveis.</param>
  /// <param name="searchTerm">Termo opcional; vazio ignora a busca textual.</param>
  public IReadOnlyList<Prayer> Execute(PrayerCategory? category, string? searchTerm)
  {
    var query = searchTerm?.Trim() ?? string.Empty;
    return repository.GetAll()
      .Where(prayer => MatchesCategory(prayer, category))
      .Where(prayer => MatchesSearch(prayer, query))
      .ToList();
  }

  private static bool MatchesCategory(Prayer prayer, PrayerCategory? category) =>
    category is null || prayer.Category == category;

  private static bool MatchesSearch(Prayer prayer, string query)
  {
    if (string.IsNullOrEmpty(query))
    {
      return true;
    }

    return prayer.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
      || prayer.Subtitle.Contains(query, StringComparison.OrdinalIgnoreCase)
      || prayer.Text.Contains(query, StringComparison.OrdinalIgnoreCase);
  }
}