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
  /// Busca a faixa pronta (<see cref="AudioTrackStatus.Ready"/>) mais recente para o recurso e a identidade de síntese informados
  /// (<paramref name="voiceId"/>, <paramref name="modelId"/> e <paramref name="normalizerVersion"/>), independentemente de microvariações em <c>ContentHash</c>.
  /// </summary>
  /// <param name="resourceKey">Chave canônica do recurso.</param>
  /// <param name="voiceId">Identificador da voz TTS.</param>
  /// <param name="modelId">Identificador do modelo TTS.</param>
  /// <param name="normalizerVersion">Versão do normalizador.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>A faixa pronta correspondente ou <c>null</c>.</returns>
  Task<AudioTrack?> GetReadyByResourceAndIdentityAsync(
    string resourceKey,
    string voiceId,
    string modelId,
    string normalizerVersion,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Remove uma faixa do catálogo pelo identificador único (utilizado na higienização de re-geração administrativa).
  /// </summary>
  /// <param name="trackId">Identificador da faixa.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  Task DeleteAsync(Guid trackId, CancellationToken cancellationToken = default);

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

  /// <summary>
  /// Obtém contadores consolidados das faixas cacheadas por escopo, falhas, volume em bytes e status da Liturgia de hoje.
  /// </summary>
  /// <param name="todayLiturgyPrefix">Prefixo das chaves de recurso da Liturgia do dia (ex.: <c>liturgy:2026-12-30:</c>).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Resumo consolidado do catálogo de faixas.</returns>
  Task<AudioTrackCacheSummary> GetCacheSummaryAsync(
    string todayLiturgyPrefix,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Lista as faixas mais recentes do catálogo (priorizando falhas e últimos acessos/criações) para inspeção no Backoffice.
  /// </summary>
  /// <param name="limit">Quantidade máxima de registros retornados.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Lista ordenada de resumos de faixas.</returns>
  Task<IReadOnlyList<AudioTrackSummaryItem>> ListRecentAsync(
    int limit,
    CancellationToken cancellationToken = default);
}

/// <summary>
/// Resumo agregado do catálogo persistido de faixas de áudio no schema <c>audio</c>.
/// </summary>
/// <param name="LiturgyReadyCount">Total de faixas de Liturgia em estado <see cref="AudioTrackStatus.Ready"/>.</param>
/// <param name="BibleReadyCount">Total de faixas de capítulos bíblicos em estado <see cref="AudioTrackStatus.Ready"/>.</param>
/// <param name="FreeSampleReadyCount">Total de amostras gratuitas em estado <see cref="AudioTrackStatus.Ready"/>.</param>
/// <param name="FailedCount">Total de faixas atualmente em estado <see cref="AudioTrackStatus.Failed"/>.</param>
/// <param name="TotalFileSizeBytes">Soma de tamanho em bytes de todas as faixas prontas no armazenamento.</param>
/// <param name="TodayLiturgySections">Sufixos das seções da Liturgia do dia já prontas no cache (ex.: <c>first-reading</c>, <c>psalm</c>, <c>gospel</c>).</param>
public sealed record AudioTrackCacheSummary(
  int LiturgyReadyCount,
  int BibleReadyCount,
  int FreeSampleReadyCount,
  int FailedCount,
  long TotalFileSizeBytes,
  IReadOnlyList<string> TodayLiturgySections);

/// <summary>
/// Projeção enxuta de uma faixa de áudio para monitoramento e re-geração no Backoffice.
/// </summary>
/// <param name="Id">Identificador único da faixa.</param>
/// <param name="Scope">Escopo funcional da faixa.</param>
/// <param name="ResourceKey">Chave canônica do recurso narrado.</param>
/// <param name="Status">Estado atual da faixa.</param>
/// <param name="CharacterCount">Quantidade de caracteres sintetizados.</param>
/// <param name="FileSizeBytes">Tamanho do arquivo MP3 em bytes.</param>
/// <param name="DurationSeconds">Duração estimada em segundos.</param>
/// <param name="ErrorMessage">Mensagem de erro quando em estado <see cref="AudioTrackStatus.Failed"/>.</param>
/// <param name="CreatedAtUtc">Instante UTC de criação.</param>
/// <param name="LastAccessedAtUtc">Instante UTC do último acesso ou atualização.</param>
public sealed record AudioTrackSummaryItem(
  Guid Id,
  AudioTrackScope Scope,
  string ResourceKey,
  AudioTrackStatus Status,
  int CharacterCount,
  long FileSizeBytes,
  int? DurationSeconds,
  string? ErrorMessage,
  DateTimeOffset CreatedAtUtc,
  DateTimeOffset LastAccessedAtUtc);
