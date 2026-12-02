using Liturg.Modules.Liturgy.Domain;

namespace Liturg.Modules.Liturgy.Application;

/// <summary>
/// Cache em memória da liturgia já resolvida por data.
/// </summary>
public interface ILiturgyDayCache
{
  /// <summary>
  /// Busca uma entrada pelo <c>yyyy-MM-dd</c>.
  /// </summary>
  Task<DailyLiturgy?> FindAsync(string dateKey, CancellationToken cancellationToken = default);

  /// <summary>
  /// Armazena ou substitui a liturgia da data.
  /// </summary>
  Task StoreAsync(string dateKey, DailyLiturgy liturgy, CancellationToken cancellationToken = default);
}