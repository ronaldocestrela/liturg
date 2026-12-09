using Liturg.Modules.Assistant.Application.Options;
using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Application.Chat;

/// <summary>
/// Implementação do contrato administrativo de consulta e override de cotas de LLM exposto ao Backoffice (ADR-0041 e ADR-0044).
/// </summary>
public sealed class AssistantQuotaOverrideService(
  IAssistantQuotaOverrideRepository repository,
  AssistantAiOptions options,
  TimeProvider? timeProvider = null) : IAssistantQuotaOverrideService
{
  private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

  /// <inheritdoc />
  public async Task<Result<AssistantUserQuotaStatusDto>> GetUserQuotaAndUsageAsync(
    Guid userId,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<AssistantUserQuotaStatusDto>(ChatErrors.InvalidUserId);
    }

    var nowUtc = _timeProvider.GetUtcNow();
    var dayStartUtc = new DateTimeOffset(nowUtc.Year, nowUtc.Month, nowUtc.Day, 0, 0, 0, TimeSpan.Zero);
    var monthStartUtc = new DateTimeOffset(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, TimeSpan.Zero);

    var metricsResult = await repository.GetUserOperationalMetricsAsync(
      userId,
      dayStartUtc,
      monthStartUtc,
      cancellationToken);
    if (metricsResult.IsFailure)
    {
      return Result.Failure<AssistantUserQuotaStatusDto>(metricsResult.Error);
    }

    var overrideResult = await repository.GetByUserIdAsync(userId, cancellationToken);
    if (overrideResult.IsFailure)
    {
      return Result.Failure<AssistantUserQuotaStatusDto>(overrideResult.Error);
    }

    var activeOverride = overrideResult.Value is { } existing && existing.IsActiveAt(nowUtc)
      ? existing
      : null;

    var effectiveDaily = activeOverride?.DailyMessageQuota ?? options.DailyMessageQuotaPerUser;
    var effectiveMonthly = activeOverride?.MonthlyTokenQuota ?? options.MonthlyTokenQuotaPerUser;
    var metrics = metricsResult.Value;

    return Result.Success(new AssistantUserQuotaStatusDto(
      userId,
      metrics.SessionCount,
      metrics.DailyMessageCount,
      metrics.MonthlyTokensUsed,
      metrics.MonthlyEstimatedCostUsd,
      options.DailyMessageQuotaPerUser,
      options.MonthlyTokenQuotaPerUser,
      effectiveDaily,
      effectiveMonthly,
      activeOverride is null
        ? null
        : new AssistantActiveQuotaOverrideDto(
          activeOverride.DailyMessageQuota,
          activeOverride.MonthlyTokenQuota,
          activeOverride.ExpiresAtUtc,
          activeOverride.Reason,
          activeOverride.UpdatedAtUtc,
          activeOverride.UpdatedByUserId)));
  }

  /// <inheritdoc />
  public async Task<Result<AssistantUserQuotaStatusDto>> SetQuotaOverrideAsync(
    Guid userId,
    SetAssistantQuotaOverrideRequest request,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(request);

    if (userId == Guid.Empty)
    {
      return Result.Failure<AssistantUserQuotaStatusDto>(ChatErrors.InvalidUserId);
    }

    // Quando ambos os limites são nulos, remove o override existente retornando o usuário aos limites globais.
    if (!request.DailyMessageQuota.HasValue && !request.MonthlyTokenQuota.HasValue)
    {
      var deleteResult = await repository.DeleteByUserIdAsync(userId, cancellationToken);
      if (deleteResult.IsFailure)
      {
        return Result.Failure<AssistantUserQuotaStatusDto>(deleteResult.Error);
      }

      return await GetUserQuotaAndUsageAsync(userId, cancellationToken);
    }

    var nowUtc = _timeProvider.GetUtcNow();
    var created = LlmQuotaOverride.Create(
      userId,
      request.DailyMessageQuota,
      request.MonthlyTokenQuota,
      request.ExpiresAtUtc,
      request.Reason,
      nowUtc,
      request.ActorUserId);

    if (created.IsFailure)
    {
      return Result.Failure<AssistantUserQuotaStatusDto>(created.Error);
    }

    var upsertResult = await repository.UpsertAsync(created.Value, cancellationToken);
    if (upsertResult.IsFailure)
    {
      return Result.Failure<AssistantUserQuotaStatusDto>(upsertResult.Error);
    }

    return await GetUserQuotaAndUsageAsync(userId, cancellationToken);
  }
}
