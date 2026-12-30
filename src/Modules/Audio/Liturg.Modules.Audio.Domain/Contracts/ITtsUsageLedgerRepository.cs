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
}
