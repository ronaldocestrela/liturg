using Liturg.Client.Shared.ApiContracts;

namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Cache local da liturgia já exibida da fonte ao vivo (por data).
/// </summary>
public interface ILiturgyDayCache
{
  /// <summary>
  /// Tenta obter liturgia ao vivo previamente gravada para a data.
  /// </summary>
  Task<LiturgyDayJson?> TryGetLiveAsync(DateOnly date, CancellationToken cancellationToken);

  /// <summary>
  /// Grava liturgia obtida da API com origem ao vivo.
  /// </summary>
  Task SaveLiveAsync(LiturgyDayJson json, CancellationToken cancellationToken);
}