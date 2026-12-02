using Liturg.SharedKernel;

namespace Liturg.Modules.Prayers.Domain;

/// <summary>
/// Porta de acesso ao catálogo embutido de orações tradicionais.
/// </summary>
public interface IPrayerRepository
{
  /// <summary>
  /// Lista todas as orações na ordem do catálogo.
  /// </summary>
  IReadOnlyList<Prayer> GetAll();

  /// <summary>
  /// Obtém uma oração pelo identificador estável.
  /// </summary>
  /// <param name="id">Identificador da oração.</param>
  Result<Prayer> GetById(string id);
}