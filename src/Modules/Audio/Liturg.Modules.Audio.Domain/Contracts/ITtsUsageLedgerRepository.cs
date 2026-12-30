using Liturg.Modules.Audio.Domain.Entities;

namespace Liturg.Modules.Audio.Domain.Contracts;

/// <summary>
/// Repositório append-only do ledger de uso e custos TTS <c>audio.TtsUsageEvents</c> (ADR-0056).
/// </summary>
public interface ITtsUsageLedgerRepository
{
  /// <summary>
  /// Registra um novo evento de uso/custo TTS no ledger.
  /// </summary>
  /// <param name="usageEvent">Evento a persistir.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  Task RecordAsync(TtsUsageEvent usageEvent, CancellationToken cancellationToken = default);

  /// <summary>
  /// Conta quantas novas gerações sob demanda (cache miss) o usuário realizou a partir de <paramref name="sinceUtc"/>.
  /// </summary>
  /// <param name="userId">Identificador do assinante.</param>
  /// <param name="sinceUtc">Início da janela UTC.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Total de gerações sob demanda no período.</returns>
  Task<int> CountUserOnDemandGenerationsAsync(
    Guid userId,
    DateTimeOffset sinceUtc,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Soma o total global de caracteres sintetizados (somente cache miss) no intervalo informado.
  /// </summary>
  /// <param name="fromUtc">Início inclusivo da janela UTC.</param>
  /// <param name="toUtcExclusive">Fim exclusivo da janela UTC.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Soma de caracteres sintetizados.</returns>
  Task<long> SumSynthesizedCharactersAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtcExclusive,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Agrega métricas de volume, cache hit, caracteres sintetizados, custo estimado e último job diário na janela informada.
  /// </summary>
  /// <param name="fromUtc">Início inclusivo da janela UTC.</param>
  /// <param name="toUtcExclusive">Fim exclusivo da janela UTC.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Resumo operacional de uso e custos TTS no período.</returns>
  Task<TtsUsagePeriodSummary> GetPeriodSummaryAsync(
    DateTimeOffset fromUtc,
    DateTimeOffset toUtcExclusive,
    CancellationToken cancellationToken = default);
}

/// <summary>
/// Resumo consolidado do ledger <c>audio.TtsUsageEvents</c> em uma janela temporal.
/// </summary>
/// <param name="TotalRequests">Total de resoluções registradas (cache hits + cache misses).</param>
/// <param name="CacheHits">Total de requisições atendidas diretamente do cache global.</param>
/// <param name="CacheMisses">Total de novas sínteses disparadas no provedor TTS.</param>
/// <param name="SynthesizedCharacters">Total de caracteres sintetizados em cache miss.</param>
/// <param name="EstimatedCostUsd">Custo estimado acumulado em USD no período.</param>
/// <param name="LastDailyPrewarmAtUtc">Instante UTC do último evento originado pelo job diário (<see cref="TtsTriggerSource.DailyJob"/>), quando houver.</param>
public sealed record TtsUsagePeriodSummary(
  long TotalRequests,
  long CacheHits,
  long CacheMisses,
  long SynthesizedCharacters,
  decimal EstimatedCostUsd,
  DateTimeOffset? LastDailyPrewarmAtUtc);
