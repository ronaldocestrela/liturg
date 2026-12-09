using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Domain.Chat;

/// <summary>
/// Métricas operacionais agregadas de uso do Assistente por um usuário (sem conteúdo textual de mensagens, ADR-0044).
/// </summary>
/// <param name="SessionCount">Quantidade atual de sessões conversacionais ativas do usuário.</param>
/// <param name="DailyMessageCount">Quantidade de perguntas concluídas no dia UTC atual.</param>
/// <param name="MonthlyTokensUsed">Total de tokens consumidos no mês UTC atual.</param>
/// <param name="MonthlyEstimatedCostUsd">Custo estimado em USD acumulado no mês UTC atual.</param>
public sealed record AssistantUserOperationalMetrics(
  int SessionCount,
  int DailyMessageCount,
  long MonthlyTokensUsed,
  decimal MonthlyEstimatedCostUsd);

/// <summary>
/// Repositório de overrides individuais de cota de LLM e métricas operacionais no schema <c>assistant</c> (ADR-0044).
/// </summary>
public interface IAssistantQuotaOverrideRepository
{
  /// <summary>
  /// Obtém o override de cota configurado para o usuário, se existir.
  /// </summary>
  Task<Result<LlmQuotaOverride?>> GetByUserIdAsync(
    Guid userId,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Cria ou atualiza o override de cota de LLM para o usuário.
  /// </summary>
  Task<Result> UpsertAsync(
    LlmQuotaOverride quotaOverride,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Remove o override de cota de LLM do usuário, restaurando os limites globais padrão.
  /// </summary>
  Task<Result<bool>> DeleteByUserIdAsync(
    Guid userId,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Consulta métricas agregadas de sessões e consumo do usuário sem expor conteúdo de conversas.
  /// </summary>
  Task<Result<AssistantUserOperationalMetrics>> GetUserOperationalMetricsAsync(
    Guid userId,
    DateTimeOffset dayStartUtc,
    DateTimeOffset monthStartUtc,
    CancellationToken cancellationToken = default);
}
