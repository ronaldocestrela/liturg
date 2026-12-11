using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Application.Chat;

/// <summary>
/// Detalhes de um override temporário de cota ativo para um usuário.
/// </summary>
/// <param name="DailyMessageQuota">Limite diário sobrescrito de mensagens (ou <c>null</c> para manter padrão).</param>
/// <param name="MonthlyTokenQuota">Limite mensal sobrescrito de tokens (ou <c>null</c> para manter padrão).</param>
/// <param name="ExpiresAtUtc">Instante UTC de expiração do override, se temporário.</param>
/// <param name="Reason">Motivo administrativo registrado.</param>
/// <param name="UpdatedAtUtc">Instante UTC da última alteração.</param>
/// <param name="UpdatedByUserId">Identificador do operador que aplicou o override.</param>
public sealed record AssistantActiveQuotaOverrideDto(
  int? DailyMessageQuota,
  long? MonthlyTokenQuota,
  DateTimeOffset? ExpiresAtUtc,
  string Reason,
  DateTimeOffset UpdatedAtUtc,
  Guid UpdatedByUserId);

/// <summary>
/// Resumo de consumo, sessões e status de cotas de LLM de um usuário para o Backoffice (sem conteúdo de mensagens, ADR-0044).
/// </summary>
/// <param name="UserId">Identificador do usuário.</param>
/// <param name="SessionCount">Quantidade de sessões conversacionais ativas.</param>
/// <param name="DailyMessageCount">Perguntas concluídas no dia UTC atual.</param>
/// <param name="MonthlyTokensUsed">Tokens consumidos no mês UTC atual.</param>
/// <param name="MonthlyEstimatedCostUsd">Custo estimado em USD no mês UTC atual.</param>
/// <param name="DefaultDailyMessageQuota">Cota diária padrão configurada globalmente.</param>
/// <param name="DefaultMonthlyTokenQuota">Cota mensal padrão configurada globalmente.</param>
/// <param name="EffectiveDailyMessageQuota">Cota diária efetivamente aplicada ao usuário.</param>
/// <param name="EffectiveMonthlyTokenQuota">Cota mensal efetivamente aplicada ao usuário.</param>
/// <param name="ActiveOverride">Override ativo, ou <c>null</c> se não houver override vigente.</param>
public sealed record AssistantUserQuotaStatusDto(
  Guid UserId,
  int SessionCount,
  int DailyMessageCount,
  long MonthlyTokensUsed,
  decimal MonthlyEstimatedCostUsd,
  int DefaultDailyMessageQuota,
  long DefaultMonthlyTokenQuota,
  int EffectiveDailyMessageQuota,
  long EffectiveMonthlyTokenQuota,
  AssistantActiveQuotaOverrideDto? ActiveOverride);

/// <summary>
/// Requisição para definir ou limpar o override temporário de cota de LLM de um usuário.
/// </summary>
/// <param name="DailyMessageQuota">Nova cota diária de mensagens; <c>null</c> mantém o padrão global (se ambos forem nulos, remove o override).</param>
/// <param name="MonthlyTokenQuota">Nova cota mensal de tokens; <c>null</c> mantém o padrão global (se ambos forem nulos, remove o override).</param>
/// <param name="ExpiresAtUtc">Instante UTC opcional de expiração do override (deve ser futuro quando informado).</param>
/// <param name="Reason">Motivo administrativo obrigatório.</param>
/// <param name="ActorUserId">Identificador do operador que realizou a alteração.</param>
public sealed record SetAssistantQuotaOverrideRequest(
  int? DailyMessageQuota,
  long? MonthlyTokenQuota,
  DateTimeOffset? ExpiresAtUtc,
  string Reason,
  Guid ActorUserId);

/// <summary>
/// Contrato público da camada Application do módulo Assistant para consulta de consumo/cotas e override individual pelo Backoffice (ADR-0041 e ADR-0044).
/// </summary>
public interface IAssistantQuotaOverrideService
{
  /// <summary>
  /// Consulta métricas de uso do dia/mês, quantidade de sessões e cotas efetivas de um usuário (sem conteúdo textual).
  /// </summary>
  Task<Result<AssistantUserQuotaStatusDto>> GetUserQuotaAndUsageAsync(
    Guid userId,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Aplica ou limpa um override temporário de cota diária/mensal para um usuário.
  /// </summary>
  Task<Result<AssistantUserQuotaStatusDto>> SetQuotaOverrideAsync(
    Guid userId,
    SetAssistantQuotaOverrideRequest request,
    CancellationToken cancellationToken = default);
}
