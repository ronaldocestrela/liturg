using Liturg.Modules.Account.Application;
using Liturg.Modules.Assistant.Application.Chat;
using Liturg.SharedKernel;

namespace Liturg.Modules.Backoffice.Application.Llm;

/// <summary>
/// Consulta a visão consolidada de custos, tokens, desfechos, guardrails e latências p95 do Assistente de IA (ADR-0045).
/// </summary>
public sealed class GetAdminLlmOverviewQuery(IAssistantUsageAnalyticsService analyticsService)
{
  /// <summary>
  /// Executa a consulta consolidada de consumo de LLM para a janela informada.
  /// </summary>
  public Task<Result<LlmUsageOverviewDto>> ExecuteAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    CancellationToken cancellationToken = default) =>
    analyticsService.GetOverviewAsync(fromUtc, toUtc, cancellationToken);
}

/// <summary>
/// Consulta a série temporal de custos, tokens e volume de requisições de LLM por hora ou dia (ADR-0045).
/// </summary>
public sealed class GetAdminLlmTimeseriesQuery(IAssistantUsageAnalyticsService analyticsService)
{
  /// <summary>
  /// Executa a consulta de série temporal para a janela e granularidade informadas.
  /// </summary>
  public Task<Result<LlmUsageTimeseriesDto>> ExecuteAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    string? granularity,
    CancellationToken cancellationToken = default) =>
    analyticsService.GetTimeseriesAsync(fromUtc, toUtc, granularity, cancellationToken);
}

/// <summary>
/// Consulta a quebra de consumo e custos de LLM por provedor, modelo de chat e modelo de embeddings (ADR-0045).
/// </summary>
public sealed class GetAdminLlmByModelQuery(IAssistantUsageAnalyticsService analyticsService)
{
  /// <summary>
  /// Executa a agregação por provedor e modelos na janela informada.
  /// </summary>
  public Task<Result<LlmUsageByModelDto>> ExecuteAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    CancellationToken cancellationToken = default) =>
    analyticsService.GetByModelAsync(fromUtc, toUtc, cancellationToken);
}

/// <summary>
/// Consulta o ranking de maiores consumidores de LLM enriquecido com e-mail e nome via <see cref="IAccountAdminService"/> (ADR-0041 e ADR-0045).
/// </summary>
public sealed class GetAdminLlmTopUsersQuery(
  IAssistantUsageAnalyticsService analyticsService,
  IAccountAdminService accountAdminService)
{
  /// <summary>
  /// Executa o ranking de maiores consumidores e enriquece os metadados básicos de conta sem acesso direto a outro DbContext.
  /// </summary>
  public async Task<Result<AdminLlmTopUsersResult>> ExecuteAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    int? limit,
    CancellationToken cancellationToken = default)
  {
    var topResult = await analyticsService.GetTopUsersAsync(fromUtc, toUtc, limit, cancellationToken);
    if (topResult.IsFailure)
    {
      return Result.Failure<AdminLlmTopUsersResult>(topResult.Error);
    }

    var top = topResult.Value;
    if (top.Items.Count == 0)
    {
      return Result.Success(new AdminLlmTopUsersResult(top.FromUtc, top.ToUtc, top.Limit, []));
    }

    var userIds = top.Items.Select(i => i.UserId).Distinct().ToArray();
    var usersById = new Dictionary<Guid, AccountAdminUserListItem>();

    var accountsResult = await accountAdminService.ListUsersAsync(
      new AccountAdminListQuery(
        IncludeUserIds: userIds,
        Page: 1,
        PageSize: userIds.Length),
      cancellationToken);

    if (accountsResult.IsSuccess)
    {
      foreach (var acc in accountsResult.Value.Items)
      {
        usersById[acc.UserId] = acc;
      }
    }

    var enriched = top.Items
      .Select(item =>
      {
        usersById.TryGetValue(item.UserId, out var acc);
        return new AdminLlmTopUserItem(
          item.UserId,
          acc?.Email,
          acc?.DisplayName,
          item.PeriodRequestCount,
          item.PeriodMessageCount,
          item.PeriodTotalTokens,
          item.PeriodEstimatedCostUsd,
          item.CurrentMonthTokensUsed,
          item.EffectiveMonthlyTokenQuota,
          item.MonthlyQuotaUsagePercent);
      })
      .ToList();

    return Result.Success(new AdminLlmTopUsersResult(top.FromUtc, top.ToUtc, top.Limit, enriched));
  }
}

/// <summary>
/// Lista paginadamente eventos de anomalias, erros de provedor e bloqueios de prompt injection (ADR-0045).
/// </summary>
public sealed class ListAdminLlmAnomaliesQuery(IAssistantUsageAnalyticsService analyticsService)
{
  /// <summary>
  /// Executa a listagem paginada de anomalias e eventos de segurança na janela informada.
  /// </summary>
  public Task<Result<LlmUsageAnomaliesPageDto>> ExecuteAsync(
    DateTimeOffset? fromUtc,
    DateTimeOffset? toUtc,
    string? outcome = null,
    string? anomalyFlag = null,
    Guid? userId = null,
    int page = 1,
    int pageSize = 50,
    CancellationToken cancellationToken = default) =>
    analyticsService.GetAnomaliesAsync(fromUtc, toUtc, outcome, anomalyFlag, userId, page, pageSize, cancellationToken);
}

/// <summary>
/// Valida a janela de exportação financeira e fornece o fluxo em streaming de eventos do ledger de LLM para CSV (ADR-0045).
/// </summary>
public sealed class ExportAdminLlmUsageCsvQuery(IAssistantUsageAnalyticsService analyticsService)
{
  /// <summary>
  /// Valida a janela temporal e gera o plano de exportação (com nome de arquivo padronizado) antes do início do stream HTTP.
  /// </summary>
  public Result<AdminLlmCsvExportPlan> Prepare(DateTimeOffset? fromUtc, DateTimeOffset? toUtc)
  {
    var windowResult = analyticsService.ValidateExportWindow(fromUtc, toUtc);
    if (windowResult.IsFailure)
    {
      return Result.Failure<AdminLlmCsvExportPlan>(windowResult.Error);
    }

    var window = windowResult.Value;
    var fileName = $"liturg-llm-usage-{window.FromUtc:yyyyMMdd}-{window.ToUtc:yyyyMMdd}.csv";
    return Result.Success(new AdminLlmCsvExportPlan(window.FromUtc, window.ToUtc, fileName));
  }

  /// <summary>
  /// Transmite sob demanda os eventos do ledger correspondentes ao plano validado.
  /// </summary>
  public IAsyncEnumerable<LlmUsageExportRowDto> StreamRowsAsync(
    AdminLlmCsvExportPlan plan,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(plan);
    return analyticsService.StreamExportRowsAsync(plan.FromUtc, plan.ToUtc, cancellationToken);
  }
}
