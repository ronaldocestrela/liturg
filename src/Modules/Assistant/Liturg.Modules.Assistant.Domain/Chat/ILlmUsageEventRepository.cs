using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Domain.Chat;

/// <summary>
/// Repositório append-only para gravação de eventos imutáveis de consumo de LLM no schema <c>assistant</c> (ADR-0043).
/// </summary>
public interface ILlmUsageEventRepository
{
  /// <summary>
  /// Persiste um novo evento de consumo no ledger imutável <c>assistant.LlmUsageEvents</c>.
  /// </summary>
  /// <param name="usageEvent">Evento validado de consumo, latência, custo e desfecho.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result"/> indicando sucesso ou falha previsível de persistência.</returns>
  Task<Result> AppendAsync(LlmUsageEvent usageEvent, CancellationToken cancellationToken = default);
}
