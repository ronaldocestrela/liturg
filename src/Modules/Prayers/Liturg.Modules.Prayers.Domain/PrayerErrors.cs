using Liturg.SharedKernel;

namespace Liturg.Modules.Prayers.Domain;

/// <summary>
/// Erros previsíveis do módulo Prayers.
/// </summary>
public static class PrayerErrors
{
  /// <summary>
  /// Oração solicitada não existe no catálogo.
  /// </summary>
  public static Error NotFound { get; } =
    new("prayers.not_found", "Oração não encontrada.", ErrorType.NotFound);

  /// <summary>
  /// Categoria informada na consulta é inválida.
  /// </summary>
  public static Error InvalidCategory { get; } =
    new("prayers.category_invalid", "Categoria de oração inválida.", ErrorType.Validation);
}