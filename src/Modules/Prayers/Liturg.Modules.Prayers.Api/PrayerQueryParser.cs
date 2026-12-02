using Liturg.Modules.Prayers.Application;
using Liturg.Modules.Prayers.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Prayers.Api;

/// <summary>
/// Valida parâmetros de consulta dos endpoints de orações.
/// </summary>
public static class PrayerQueryParser
{
  /// <summary>
  /// Converte categoria opcional da query.
  /// </summary>
  public static Result<PrayerCategory?> ParseOptionalCategory(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw))
    {
      return Result.Success<PrayerCategory?>(null);
    }

    return PrayerCategoryIds.TryParse(raw, out var category)
      ? Result.Success<PrayerCategory?>(category)
      : Result.Failure<PrayerCategory?>(PrayerErrors.InvalidCategory);
  }
}