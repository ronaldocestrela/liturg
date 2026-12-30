using Liturg.Client.Shared.ApiContracts;
using Liturg.SharedKernel;

namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Cliente HTTP tipado para consumo dos endpoints <c>/api/v1/audio/*</c> do módulo <c>Audio</c> (ADR-0056 e ADR-0057).
/// </summary>
public interface IAudioApiClient
{
  /// <summary>
  /// Obtém a amostra gratuita fixa (~15s) para apresentação da voz no paywall (<c>GET /api/v1/audio/amostra</c>).
  /// Não exige autenticação nem assinatura.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com os metadados e URL da amostra ou erro tipado.</returns>
  Task<Result<FreeVoiceSampleJson>> GetFreeSampleAsync(CancellationToken ct = default);

  /// <summary>
  /// Obtém a playlist de áudio da Liturgia da Palavra para a data informada (<c>GET /api/v1/audio/liturgia/{data}</c>).
  /// Exclusivo para assinantes ativos.
  /// </summary>
  /// <param name="date">Data litúrgica desejada.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com a playlist ordenada da Liturgia da Palavra ou erro tipado.</returns>
  Task<Result<LiturgyWordAudioPlaylistJson>> GetLiturgyWordPlaylistAsync(DateOnly date, CancellationToken ct = default);

  /// <summary>
  /// Obtém ou gera sob demanda a faixa de áudio de um capítulo canônico da Bíblia (<c>GET /api/v1/audio/biblia/capitulos/{canonicalIndex}</c>).
  /// Exclusivo para assinantes ativos.
  /// </summary>
  /// <param name="canonicalIndex">Índice canônico global do capítulo (1 a 1.301).</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com a faixa pronta e Presigned URL ou erro tipado.</returns>
  Task<Result<AudioTrackJson>> GetBibleChapterAsync(int canonicalIndex, CancellationToken ct = default);

  /// <summary>
  /// Obtém a playlist de áudio dos capítulos de um dia do Desafio Bíblico ativo (<c>GET /api/v1/audio/biblia/dias/{dayNumber}</c>).
  /// Exclusivo para assinantes ativos.
  /// </summary>
  /// <param name="dayNumber">Número do dia no cronograma ativo do assinante.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com a playlist do dia ou erro tipado.</returns>
  Task<Result<BibleDayAudioPlaylistJson>> GetBibleDayPlaylistAsync(int dayNumber, CancellationToken ct = default);
}
