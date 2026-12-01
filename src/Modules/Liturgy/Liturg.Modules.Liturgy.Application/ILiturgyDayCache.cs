using Liturg.Modules.Liturgy.Domain;

namespace Liturg.Modules.Liturgy.Application;

/// <summary>
/// Cache em memória da liturgia já resolvida por data.
/// </summary>
public interface ILiturgyDayCache
{
  /// <summary>
  /// Tenta obter uma entrada pelo <c>yyyy-MM-dd</c>.
  /// </summary>
  bool TryGet(string dateKey, out DailyLiturgy liturgy);

  /// <summary>
  /// Armazena ou substitui a liturgia da data.
  /// </summary>
  void Set(string dateKey, DailyLiturgy liturgy);
}