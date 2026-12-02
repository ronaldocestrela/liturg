using Liturg.Modules.Prayers.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Prayers.Application;

/// <summary>
/// Obtém uma oração do catálogo pelo identificador estável.
/// </summary>
public sealed class GetPrayerById(IPrayerRepository repository)
{
  /// <summary>
  /// Retorna a oração ou falha previsível de não encontrado.
  /// </summary>
  /// <param name="id">Identificador da oração.</param>
  public Result<Prayer> Execute(string id) => repository.GetById(id);
}