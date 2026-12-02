using Liturg.Client.Shared.Services;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Filtro offline de orações espelhando a API.
/// </summary>
public sealed class OfflinePrayerFilterTests
{
  /// <summary>
  /// Busca por título encontra oração conhecida.
  /// </summary>
  [Fact]
  public void Execute_finds_by_title()
  {
    var items = OfflinePrayerFilter.Execute(category: null, search: "Salve");
    Assert.Contains(items, p => p.Id == "salve_rainha");
  }
}