using Liturg.Modules.Prayers.Domain;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Filtra o catálogo embutido com a mesma regra de <c>ListPrayers</c>, sem referenciar Application.
/// </summary>
public static class OfflinePrayerFilter
{
  /// <summary>
  /// Identificadores públicos de categoria na API.
  /// </summary>
  public static class CategoryIds
  {
    /// <summary>
    /// Chip “todas as categorias”.
    /// </summary>
    public const string Todas = "TODAS";

    /// <summary>
    /// Converte categoria de domínio para id de API.
    /// </summary>
    public static string ToPublicId(PrayerCategory category) =>
      category switch
      {
        PrayerCategory.Essenciais => "ESSENCIAIS",
        PrayerCategory.Marianas => "MARIANAS",
        PrayerCategory.Eucaristicas => "EUCARISTICAS",
        PrayerCategory.ManhaENoite => "MANHA_E_NOITE",
        PrayerCategory.Santos => "SANTOS",
        _ => category.ToString().ToUpperInvariant()
      };

    /// <summary>
    /// Tenta resolver categoria a partir do id de chip.
    /// </summary>
    public static bool TryParseChip(string? chip, out PrayerCategory? category)
    {
      category = null;
      if (string.IsNullOrWhiteSpace(chip) || string.Equals(chip, Todas, StringComparison.OrdinalIgnoreCase))
      {
        return true;
      }

      foreach (var value in Enum.GetValues<PrayerCategory>())
      {
        if (string.Equals(ToPublicId(value), chip, StringComparison.OrdinalIgnoreCase))
        {
          category = value;
          return true;
        }
      }

      return false;
    }
  }

  /// <summary>
  /// Lista todas as categorias como chips, incluindo “TODAS”.
  /// </summary>
  public static IReadOnlyList<string> AllChipIds() =>
  [
    CategoryIds.Todas,
    .. Enum.GetValues<PrayerCategory>().Select(CategoryIds.ToPublicId)
  ];

  /// <summary>
  /// Filtra orações do catálogo.
  /// </summary>
  public static IReadOnlyList<Prayer> Execute(PrayerCategory? category, string? search)
  {
    var query = search?.Trim();
    IEnumerable<Prayer> source = PrayerCatalog.AllPrayers;

    if (category is not null)
    {
      source = source.Where(p => p.Category == category);
    }

    if (!string.IsNullOrWhiteSpace(query))
    {
      source = source.Where(p =>
        p.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
        || p.Subtitle.Contains(query, StringComparison.OrdinalIgnoreCase)
        || p.Text.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    return source.ToList();
  }
}