using System.Text;
using Liturg.Modules.Assistant.Application.Chat;
using Liturg.Modules.Backoffice.Application;
using Liturg.Modules.Backoffice.Application.Llm;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Liturg.Modules.Backoffice.Api;

/// <summary>
/// Registro de endpoints Minimal API da Fase 4 do Backoffice: consumo, custos, anomalias e exportação CSV de LLM (ADR-0045).
/// </summary>
internal static class BackofficeLlmEndpoints
{
  /// <summary>
  /// Mapeia o grupo <c>/llm</c> sob o grupo raiz <c>/api/v1/admin</c> protegido por <c>BackofficeRead</c>.
  /// </summary>
  public static void MapLlmAnalyticsEndpoints(RouteGroupBuilder admin)
  {
    var llmRead = admin
      .MapGroup("/llm")
      .WithTags("Backoffice LLM Analytics")
      .RequireAuthorization(BackofficeAuthConstants.PolicyRead)
      .RequireRateLimiting(BackofficeAuthConstants.RateLimitPolicyName)
      .AddEndpointFilter(BackofficeEndpointFilters.EnforceActiveOperatorAsync);

    llmRead.MapGet(
        "/overview",
        async (
          [FromQuery] DateTimeOffset? from,
          [FromQuery] DateTimeOffset? to,
          GetAdminLlmOverviewQuery query,
          CancellationToken ct) =>
        {
          var result = await query.ExecuteAsync(from, to, ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : BackofficeEndpoints.ToProblem(result.Error);
        })
      .WithName("BackofficeLlmOverview")
      .WithSummary("Obtém visão consolidada de custos, tokens, desfechos e latências p95 de LLM")
      .WithDescription("Agrega o ledger assistant.LlmUsageEvents no período informado com custo total USD, tokens por tipo, taxa de abstenção, bloqueios de prompt injection e latências média/p95.")
      .Produces<AdminLlmOverviewContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    llmRead.MapGet(
        "/timeseries",
        async (
          [FromQuery] DateTimeOffset? from,
          [FromQuery] DateTimeOffset? to,
          [FromQuery] string? granularity,
          GetAdminLlmTimeseriesQuery query,
          CancellationToken ct) =>
        {
          var result = await query.ExecuteAsync(from, to, granularity, ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : BackofficeEndpoints.ToProblem(result.Error);
        })
      .WithName("BackofficeLlmTimeseries")
      .WithSummary("Obtém série temporal de custos, tokens e volume de requisições de LLM")
      .WithDescription("Agrega eventos por hora (granularity=hour, até 31 dias) ou por dia (granularity=day, até 366 dias).")
      .Produces<AdminLlmTimeseriesContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    llmRead.MapGet(
        "/by-model",
        async (
          [FromQuery] DateTimeOffset? from,
          [FromQuery] DateTimeOffset? to,
          GetAdminLlmByModelQuery query,
          CancellationToken ct) =>
        {
          var result = await query.ExecuteAsync(from, to, ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : BackofficeEndpoints.ToProblem(result.Error);
        })
      .WithName("BackofficeLlmByModel")
      .WithSummary("Obtém quebra de consumo e custos por provedor e modelos de IA")
      .WithDescription("Agrupa requisições, tokens, custo USD e latência média por combinação de Provider, ChatModel e EmbeddingModel.")
      .Produces<AdminLlmByModelContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    llmRead.MapGet(
        "/top-users",
        async (
          [FromQuery] DateTimeOffset? from,
          [FromQuery] DateTimeOffset? to,
          [FromQuery] int? limit,
          GetAdminLlmTopUsersQuery query,
          CancellationToken ct) =>
        {
          var result = await query.ExecuteAsync(from, to, limit, ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : BackofficeEndpoints.ToProblem(result.Error);
        })
      .WithName("BackofficeLlmTopUsers")
      .WithSummary("Lista os maiores consumidores de LLM no período com percentual da cota mensal")
      .WithDescription("Ordena usuários por custo estimado decrescente no período e informa o consumo do mês vigente frente à cota mensal efetiva.")
      .Produces<AdminLlmTopUsersContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    llmRead.MapGet(
        "/anomalies",
        async (
          [FromQuery] DateTimeOffset? from,
          [FromQuery] DateTimeOffset? to,
          [FromQuery] string? outcome,
          [FromQuery] string? anomalyFlag,
          [FromQuery] Guid? userId,
          [FromQuery] int? page,
          [FromQuery] int? pageSize,
          ListAdminLlmAnomaliesQuery query,
          CancellationToken ct) =>
        {
          var result = await query.ExecuteAsync(
            from,
            to,
            outcome,
            anomalyFlag,
            userId,
            page ?? 1,
            pageSize ?? 50,
            ct);
          return result.IsSuccess ? Results.Ok(ToContract(result.Value)) : BackofficeEndpoints.ToProblem(result.Error);
        })
      .WithName("BackofficeLlmAnomalies")
      .WithSummary("Lista paginadamente eventos anômalos, erros de provedor e bloqueios de segurança")
      .WithDescription("Retorna eventos do ledger com AnomalyFlags preenchido, provider_error ou rejected_injection (sem conteúdo textual de conversas).")
      .Produces<AdminLlmAnomaliesPageContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);

    llmRead.MapGet(
        "/export.csv",
        async (
          [FromQuery] DateTimeOffset? from,
          [FromQuery] DateTimeOffset? to,
          HttpContext httpContext,
          ExportAdminLlmUsageCsvQuery query,
          CancellationToken ct) =>
        {
          var planResult = query.Prepare(from, to);
          if (planResult.IsFailure)
          {
            return BackofficeEndpoints.ToProblem(planResult.Error);
          }

          var plan = planResult.Value;
          httpContext.Response.StatusCode = StatusCodes.Status200OK;
          httpContext.Response.ContentType = "text/csv; charset=utf-8";
          httpContext.Response.Headers.ContentDisposition = $"attachment; filename=\"{plan.FileName}\"";

          await using var writer = new StreamWriter(
            httpContext.Response.Body,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            bufferSize: 16_384,
            leaveOpen: true);

          await writer.WriteLineAsync(LlmCsvFormatter.HeaderLine);

          var written = 0;
          await foreach (var row in query.StreamRowsAsync(plan, ct))
          {
            await writer.WriteLineAsync(LlmCsvFormatter.FormatRow(row));
            written++;
            if (written % 100 == 0)
            {
              await writer.FlushAsync(ct);
            }
          }

          await writer.FlushAsync(ct);
          return Results.Empty;
        })
      .WithName("BackofficeLlmExportCsv")
      .WithSummary("Exporta em streaming CSV os eventos do ledger de consumo de LLM para conciliação financeira")
      .WithDescription("Transmite os registros de assistant.LlmUsageEvents no período em formato text/csv (RFC 4180, sem texto de conversas e com proteção contra formula injection).")
      .Produces(StatusCodes.Status200OK, contentType: "text/csv")
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests);
  }

  private static AdminLlmOverviewContract ToContract(LlmUsageOverviewDto dto) =>
    new(
      dto.FromUtc,
      dto.ToUtc,
      dto.TotalRequests,
      dto.TotalEstimatedCostUsd,
      dto.InputTokens,
      dto.OutputTokens,
      dto.EmbeddingTokens,
      dto.TotalTokens,
      dto.RequestsByOutcome,
      dto.AbstentionCount,
      dto.AbstentionRate,
      dto.PromptInjectionBlockedCount,
      dto.ProviderErrorCount,
      dto.AnomalyEventCount,
      dto.AvgRetrievalMs,
      dto.P95RetrievalMs,
      dto.AvgTtftMs,
      dto.P95TtftMs);

  private static AdminLlmTimeseriesContract ToContract(LlmUsageTimeseriesDto dto) =>
    new(
      dto.FromUtc,
      dto.ToUtc,
      dto.Granularity,
      dto.Buckets
        .Select(b => new AdminLlmTimeseriesBucketContract(
          b.BucketStartUtc,
          b.RequestCount,
          b.CompletedCount,
          b.ErrorCount,
          b.TotalTokens,
          b.EstimatedCostUsd))
        .ToList());

  private static AdminLlmByModelContract ToContract(LlmUsageByModelDto dto) =>
    new(
      dto.FromUtc,
      dto.ToUtc,
      dto.Items
        .Select(i => new AdminLlmByModelItemContract(
          i.Provider,
          i.ChatModel,
          i.EmbeddingModel,
          i.RequestCount,
          i.CompletedCount,
          i.ErrorCount,
          i.InputTokens,
          i.OutputTokens,
          i.EmbeddingTokens,
          i.TotalTokens,
          i.EstimatedCostUsd,
          i.AvgTotalMs))
        .ToList());

  private static AdminLlmTopUsersContract ToContract(AdminLlmTopUsersResult result) =>
    new(
      result.FromUtc,
      result.ToUtc,
      result.Limit,
      result.Items
        .Select(i => new AdminLlmTopUserItemContract(
          i.UserId,
          i.Email,
          i.DisplayName,
          i.PeriodRequestCount,
          i.PeriodMessageCount,
          i.PeriodTotalTokens,
          i.PeriodEstimatedCostUsd,
          i.CurrentMonthTokensUsed,
          i.EffectiveMonthlyTokenQuota,
          i.MonthlyQuotaUsagePercent))
        .ToList());

  private static AdminLlmAnomaliesPageContract ToContract(LlmUsageAnomaliesPageDto dto) =>
    new(
      dto.FromUtc,
      dto.ToUtc,
      dto.Items
        .Select(i => new AdminLlmAnomalyItemContract(
          i.Id,
          i.OccurredAtUtc,
          i.UserId,
          i.SessionId,
          i.Provider,
          i.ChatModel,
          i.TotalTokens,
          i.EstimatedCostUsd,
          i.RetrievalMs,
          i.TtftMs,
          i.TotalMs,
          i.Outcome,
          i.AnomalyFlags,
          i.ErrorCode))
        .ToList(),
      dto.Page,
      dto.PageSize,
      dto.TotalCount);
}
