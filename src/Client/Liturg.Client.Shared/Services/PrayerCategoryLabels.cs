using Liturg.Modules.Prayers.Domain;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Rótulos amigáveis dos chips de categoria de oração.
/// </summary>
public static class PrayerCategoryLabels
{
  /// <summary>
  /// Resolve o texto exibido do chip.
  /// </summary>
  public static string ForChipId(string chipId)
  {
    if (string.Equals(chipId, OfflinePrayerFilter.CategoryIds.Todas, StringComparison.OrdinalIgnoreCase))
    {
      return "Todas";
    }

    if (OfflinePrayerFilter.CategoryIds.TryParseChip(chipId, out var category) && category is not null)
    {
      return category.Value.GetDisplayLabel();
    }

    return chipId;
  }

  /// <summary>
  /// Lista chips com rótulos para a UI.
  /// </summary>
  public static IReadOnlyList<(string Id, string Label)> AllChips() =>
    OfflinePrayerFilter.AllChipIds()
      .Select(id => (id, ForChipId(id)))
      .ToList();
}