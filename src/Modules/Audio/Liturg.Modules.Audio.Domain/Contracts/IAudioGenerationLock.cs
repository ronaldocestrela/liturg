using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Domain.Contracts;

/// <summary>
/// Lock distribuído single-flight para impedir sínteses concorrentes duplicadas da mesma faixa (ADR-0056).
/// </summary>
public interface IAudioGenerationLock
{
  /// <summary>
  /// Tenta adquirir um lock exclusivo para a chave informada dentro do tempo limite especificado.
  /// </summary>
  /// <param name="lockKey">Chave determinística que identifica a faixa em geração.</param>
  /// <param name="timeout">Tempo máximo de espera pela liberação do lock.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>
  /// <see cref="Result{T}"/> contendo o handle <see cref="IAsyncDisposable"/> que libera o lock ao ser descartado,
  /// ou erro <see cref="AudioErrors.LockTimeout"/> / <see cref="AudioErrors.LockFailure"/>.
  /// </returns>
  Task<Result<IAsyncDisposable>> TryAcquireAsync(
    string lockKey,
    TimeSpan timeout,
    CancellationToken cancellationToken = default);
}
