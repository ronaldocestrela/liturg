using Liturg.Backoffice.Contracts;
using Liturg.SharedKernel;

namespace Liturg.Backoffice.Services;

/// <summary>
/// Contrato tipado para comunicação HTTP do Backoffice com os endpoints <c>/api/v1/admin/*</c> do <c>Liturg.ApiHost</c>.
/// </summary>
public interface IBackofficeApiClient
{
  /// <summary>Autentica um operador administrativo.</summary>
  Task<Result<BackofficeSessionModel>> LoginAsync(string email, string password, CancellationToken ct = default);

  /// <summary>Encerra a sessão administrativa revogando o refresh token informado.</summary>
  Task<Result> LogoutAsync(string refreshToken, CancellationToken ct = default);

  /// <summary>Obtém o perfil e o papel atual do operador autenticado.</summary>
  Task<Result<BackofficeOperatorModel>> GetMeAsync(CancellationToken ct = default);

  /// <summary>Lista usuários de forma paginada e filtrada.</summary>
  Task<Result<AdminUserListPageModel>> ListUsersAsync(AdminUsersQueryFilter filter, CancellationToken ct = default);

  /// <summary>Obtém a visão 360° operacional de um usuário (sem texto de conversas).</summary>
  Task<Result<AdminUser360Model>> GetUserDetailAsync(Guid userId, CancellationToken ct = default);

  /// <summary>Suspende uma conta de usuário com motivo auditável.</summary>
  Task<Result<AdminUserLifecycleModel>> SuspendUserAsync(Guid userId, string reason, CancellationToken ct = default);

  /// <summary>Reativa uma conta previamente suspensa com motivo auditável.</summary>
  Task<Result<AdminUserLifecycleModel>> ReactivateUserAsync(Guid userId, string reason, CancellationToken ct = default);

  /// <summary>Força logout global revogando todos os refresh tokens do usuário.</summary>
  Task<Result<AdminUserSessionsRevokedModel>> RevokeUserSessionsAsync(Guid userId, string reason, CancellationToken ct = default);

  /// <summary>Altera o papel operacional de uma conta (restrito a Admin).</summary>
  Task<Result<AdminUserRoleChangedModel>> ChangeUserRoleAsync(Guid userId, string role, string reason, CancellationToken ct = default);

  /// <summary>Concede, ajusta ou revoga manualmente a assinatura de um usuário (restrito a Admin).</summary>
  Task<Result<AdminSubscriptionSummaryModel>> OverrideUserSubscriptionAsync(
    Guid userId,
    AdminSubscriptionOverrideRequest request,
    CancellationToken ct = default);

  /// <summary>Reconcilia a assinatura do usuário diretamente com a API do gateway (Stripe) com motivo auditável.</summary>
  Task<Result<AdminSubscriptionSummaryModel>> ReconcileUserSubscriptionAsync(
    Guid userId,
    string reason,
    CancellationToken ct = default);

  /// <summary>Define ou remove override temporário de cota diária/mensal de LLM.</summary>
  Task<Result<AdminUserAssistantQuotaModel>> SetUserLlmQuotaAsync(
    Guid userId,
    AdminLlmQuotaOverrideRequest request,
    CancellationToken ct = default);

  /// <summary>Consulta paginada e filtrável da trilha de auditoria administrativa.</summary>
  Task<Result<AdminAuditLogPageModel>> ListAuditLogsAsync(AdminAuditLogsQueryFilter filter, CancellationToken ct = default);

  /// <summary>Obtém KPIs consolidados de custos, tokens, desfechos e latências p95 de LLM.</summary>
  Task<Result<AdminLlmOverviewModel>> GetLlmOverviewAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    CancellationToken ct = default);

  /// <summary>Obtém série temporal de custos, tokens e volume de requisições de LLM.</summary>
  Task<Result<AdminLlmTimeseriesModel>> GetLlmTimeseriesAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    string granularity,
    CancellationToken ct = default);

  /// <summary>Obtém quebra de consumo e custos por provedor e modelos de IA.</summary>
  Task<Result<AdminLlmByModelModel>> GetLlmByModelAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    CancellationToken ct = default);

  /// <summary>Lista os maiores consumidores de LLM no período com percentual da cota mensal.</summary>
  Task<Result<AdminLlmTopUsersModel>> GetLlmTopUsersAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    int limit = 20,
    CancellationToken ct = default);

  /// <summary>Lista paginadamente anomalias, erros de provedor e bloqueios de segurança.</summary>
  Task<Result<AdminLlmAnomaliesPageModel>> ListLlmAnomaliesAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    string? outcome = null,
    string? anomalyFlag = null,
    Guid? userId = null,
    int page = 1,
    int pageSize = 20,
    CancellationToken ct = default);

  /// <summary>Baixa a exportação CSV do ledger de consumo de LLM para o período informado.</summary>
  Task<Result<BackofficeCsvExportFile>> ExportLlmCsvAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    CancellationToken ct = default);

  /// <summary>Obtém métricas consolidadas de cache, custos ElevenLabs e pré-geração diária de Áudio TTS.</summary>
  Task<Result<AdminAudioMetricsModel>> GetAudioMetricsAsync(CancellationToken ct = default);

  /// <summary>Invalida o cache e re-gera uma faixa específica de áudio (restrito a Support/Admin).</summary>
  Task<Result<AdminAudioTrackResultModel>> RegenerateAudioTrackAsync(
    AdminAudioRegenerateRequest request,
    CancellationToken ct = default);

  /// <summary>Dispara manualmente a pré-geração da Liturgia da Palavra para uma data (restrito a Support/Admin).</summary>
  Task<Result<AdminAudioPrewarmReportModel>> PrewarmLiturgyAudioAsync(
    string? date,
    CancellationToken ct = default);
}
