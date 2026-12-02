using Liturg.Modules.Prayers.Domain;

namespace Liturg.Modules.Prayers.Application;

/// <summary>
/// Contrato HTTP de uma oração tradicional.
/// </summary>
public sealed record PrayerResponse(
  string Id,
  string Title,
  string Subtitle,
  string CategoryId,
  string CategoryLabel,
  string? LatinTitle,
  string Text);

/// <summary>
/// Lista de orações na resposta HTTP.
/// </summary>
public sealed record PrayerListResponse(IReadOnlyList<PrayerResponse> Items);

/// <summary>
/// Converte orações de domínio para DTOs da API.
/// </summary>
public static class PrayerResponseMapping
{
  /// <summary>
  /// Mapeia uma oração para o contrato público.
  /// </summary>
  public static PrayerResponse FromDomain(Prayer prayer) =>
    new(
      prayer.Id,
      prayer.Title,
      prayer.Subtitle,
      PrayerCategoryIds.ToPublicId(prayer.Category),
      prayer.Category.GetDisplayLabel(),
      prayer.LatinTitle,
      prayer.Text);

  /// <summary>
  /// Mapeia uma lista de orações.
  /// </summary>
  public static PrayerListResponse FromDomain(IReadOnlyList<Prayer> prayers) =>
    new(prayers.Select(FromDomain).ToList());
}

/// <summary>
/// Identificadores públicos das categorias de oração.
/// </summary>
public static class PrayerCategoryIds
{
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
  /// Resolve categoria a partir do id público ou do rótulo exibido.
  /// </summary>
  public static bool TryParse(string? raw, out PrayerCategory category)
  {
    category = default;
    if (string.IsNullOrWhiteSpace(raw))
    {
      return false;
    }

    var normalized = raw.Trim();
    if (Enum.TryParse<PrayerCategory>(normalized, ignoreCase: true, out category))
    {
      return true;
    }

    foreach (var value in Enum.GetValues<PrayerCategory>())
    {
      if (string.Equals(ToPublicId(value), normalized, StringComparison.OrdinalIgnoreCase))
      {
        category = value;
        return true;
      }

      if (string.Equals(value.GetDisplayLabel(), normalized, StringComparison.OrdinalIgnoreCase))
      {
        category = value;
        return true;
      }
    }

    return false;
  }
}