using Liturg.Modules.Prayers.Domain;
using Liturg.Web.Client.Services;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Garante que o filtro offline reproduz a regra da Fase 4.
/// </summary>
public sealed class OfflinePrayerFilterTests
{
  /// <summary>
  /// Busca por Salve encontra Salve Rainha.
  /// </summary>
  [Fact]
  public void Search_salve_finds_salve_rainha()
  {
    var items = OfflinePrayerFilter.Execute(null, "Salve");
    Assert.Contains(items, p => p.Id == "salve_rainha");
  }

  /// <summary>
  /// Catálogo completo sem filtros contém 16 orações.
  /// </summary>
  [Fact]
  public void No_filters_returns_all_16()
  {
    var items = OfflinePrayerFilter.Execute(null, null);
    Assert.Equal(16, items.Count);
  }

  /// <summary>
  /// Chip TODAS não envia categoria para parsing.
  /// </summary>
  [Fact]
  public void Todas_chip_parses_as_null_category()
  {
    Assert.True(OfflinePrayerFilter.CategoryIds.TryParseChip("TODAS", out var category));
    Assert.Null(category);
  }

  /// <summary>
  /// Filtro MARIANAS retorna apenas categoria mariana.
  /// </summary>
  [Fact]
  public void Marianas_chip_filters_category()
  {
    Assert.True(
      OfflinePrayerFilter.CategoryIds.TryParseChip("MARIANAS", out var category));
    var items = OfflinePrayerFilter.Execute(category, null);
    Assert.All(items, p => Assert.Equal(PrayerCategory.Marianas, p.Category));
  }
}