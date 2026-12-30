using Liturg.Modules.Audio.Domain.Entities;

namespace Liturg.Modules.Audio.Domain.Contracts;

/// <summary>
/// Repositório de persistência do agregado <see cref="AudioTrack"/> no schema <c>audio</c> (ADR-0055).
/// </summary>
public interface IAudioTrackRepository
{
  /// <summary>
  /// Busca uma faixa pela chave determinística completa <see cref="AudioCacheKey"/>.
  /// </summary>
  /// <param name="cacheKey">Chave composta de cache global.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>A faixa encontrada ou <c>null</c> quando ausente.</returns>
  Task<AudioTrack?> GetByCacheKeyAsync(AudioCacheKey cacheKey, CancellationToken cancellationToken = default);

  /// <summary>
  /// Busca uma faixa pelo identificador único.
  /// </summary>
  /// <param name="id">Identificador da faixa.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>A faixa encontrada ou <c>null</c>.</returns>
  Task<AudioTrack?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

  /// <summary>
  /// Busca a faixa pronta (<see cref="AudioTrackStatus.Ready"/>) mais recente para a chave de recurso informada.
  /// </summary>
  /// <param name="resourceKey">Chave do recurso (ex.: <c>sample:default</c> ou <c>bible:chapter:1</c>).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>A faixa pronta mais recente ou <c>null</c>.</returns>
  Task<AudioTrack?> GetLatestReadyByResourceKeyAsync(string resourceKey, CancellationToken cancellationToken = default);

  /// <summary>
  /// Persiste uma nova faixa no catálogo.
  /// </summary>
  /// <param name="track">Faixa a ser adicionada.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  Task AddAsync(AudioTrack track, CancellationToken cancellationToken = default);

  /// <summary>
  /// Persiste alterações de estado e metadados de uma faixa existente.
  /// </summary>
  /// <param name="track">Faixa atualizada.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  Task UpdateAsync(AudioTrack track, CancellationToken cancellationToken = default);

  /// <summary>
  /// Atualiza o carimbo <see cref="AudioTrack.LastAccessedAtUtc"/> de uma faixa existente.
  /// </summary>
  /// <param name="trackId">Identificador da faixa.</param>
  /// <param name="accessedAtUtc">Instante UTC do acesso.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  Task TouchLastAccessedAsync(Guid trackId, DateTimeOffset accessedAtUtc, CancellationToken cancellationToken = default);
}
