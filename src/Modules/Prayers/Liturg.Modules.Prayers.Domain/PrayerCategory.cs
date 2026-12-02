namespace Liturg.Modules.Prayers.Domain;

/// <summary>
/// Categorias do catálogo tradicional de orações.
/// </summary>
public enum PrayerCategory
{
  /// <summary>Orações fundamentais da fé católica.</summary>
  Essenciais,

  /// <summary>Devoções marianas.</summary>
  Marianas,

  /// <summary>Orações ligadas à Eucaristia.</summary>
  Eucaristicas,

  /// <summary>Orações para começar o dia ou encerrá-lo.</summary>
  ManhaENoite,

  /// <summary>Orações a santos.</summary>
  Santos
}

/// <summary>
/// Rótulos exibidos ao usuário para cada categoria.
/// </summary>
public static class PrayerCategoryDisplay
{
  /// <summary>
  /// Obtém o rótulo em português da categoria, como no protótipo Android.
  /// </summary>
  /// <param name="category">Categoria do catálogo.</param>
  public static string GetDisplayLabel(this PrayerCategory category) =>
    category switch
    {
      PrayerCategory.Essenciais => "Essenciais",
      PrayerCategory.Marianas => "Marianas",
      PrayerCategory.Eucaristicas => "Eucarísticas",
      PrayerCategory.ManhaENoite => "Manhã e Noite",
      PrayerCategory.Santos => "Santos",
      _ => throw new ArgumentOutOfRangeException(nameof(category), category, null)
    };
}