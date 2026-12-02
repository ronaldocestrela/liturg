using Liturg.Modules.Prayers.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Prayers.Infrastructure;

/// <summary>
/// Catálogo embutido delegando aos records do domínio.
/// </summary>
public sealed class EmbeddedPrayerRepository : IPrayerRepository
{
  /// <inheritdoc />
  public IReadOnlyList<Prayer> GetAll() => PrayerCatalog.AllPrayers;

  /// <inheritdoc />
  public Result<Prayer> GetById(string id) => PrayerCatalog.GetById(id);
}