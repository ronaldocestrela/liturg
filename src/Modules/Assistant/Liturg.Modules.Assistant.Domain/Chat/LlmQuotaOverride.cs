using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Domain.Chat;

/// <summary>
/// Sobrescrita temporária ou permanente de cotas diária e mensal de LLM para um usuário específico (ADR-0044).
/// </summary>
/// <param name="UserId">Identificador do usuário afetado.</param>
/// <param name="DailyMessageQuota">Cota diária sobrescrita de perguntas; <c>null</c> mantém o padrão global.</param>
/// <param name="MonthlyTokenQuota">Cota mensal sobrescrita de tokens; <c>null</c> mantém o padrão global.</param>
/// <param name="ExpiresAtUtc">Instante UTC de expiração do override; <c>null</c> indica vigência sem expiração automática.</param>
/// <param name="Reason">Motivo administrativo auditável do ajuste.</param>
/// <param name="UpdatedAtUtc">Instante UTC da última alteração.</param>
/// <param name="UpdatedByUserId">Identificador do operador administrativo responsável pelo ajuste.</param>
public sealed record LlmQuotaOverride(
  Guid UserId,
  int? DailyMessageQuota,
  long? MonthlyTokenQuota,
  DateTimeOffset? ExpiresAtUtc,
  string Reason,
  DateTimeOffset UpdatedAtUtc,
  Guid UpdatedByUserId)
{
  /// <summary>
  /// Limite máximo de caracteres permitido para <see cref="Reason"/>.
  /// </summary>
  public const int MaxReasonLength = 500;

  /// <summary>
  /// Indica se o override está vigente no instante UTC informado.
  /// </summary>
  /// <param name="nowUtc">Instante UTC de avaliação.</param>
  /// <returns><c>true</c> quando não possui expiração ou ainda não expirou.</returns>
  public bool IsActiveAt(DateTimeOffset nowUtc) =>
    !ExpiresAtUtc.HasValue || ExpiresAtUtc.Value > nowUtc.ToUniversalTime();

  /// <summary>
  /// Cria e valida uma sobrescrita de cotas de LLM para um usuário.
  /// </summary>
  public static Result<LlmQuotaOverride> Create(
    Guid userId,
    int? dailyMessageQuota,
    long? monthlyTokenQuota,
    DateTimeOffset? expiresAtUtc,
    string? reason,
    DateTimeOffset updatedAtUtc,
    Guid updatedByUserId)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<LlmQuotaOverride>(ChatErrors.InvalidUserId);
    }

    if (!dailyMessageQuota.HasValue && !monthlyTokenQuota.HasValue)
    {
      return Result.Failure<LlmQuotaOverride>(ChatErrors.InvalidQuotaOverride);
    }

    if (dailyMessageQuota is <= 0 || monthlyTokenQuota is <= 0)
    {
      return Result.Failure<LlmQuotaOverride>(ChatErrors.InvalidQuotaOverride);
    }

    var now = updatedAtUtc.ToUniversalTime();
    var normalizedExpiry = expiresAtUtc?.ToUniversalTime();
    if (normalizedExpiry.HasValue && normalizedExpiry.Value <= now)
    {
      return Result.Failure<LlmQuotaOverride>(ChatErrors.InvalidQuotaOverride);
    }

    if (string.IsNullOrWhiteSpace(reason))
    {
      return Result.Failure<LlmQuotaOverride>(ChatErrors.InvalidQuotaOverride);
    }

    var trimmedReason = reason.Trim();
    if (trimmedReason.Length > MaxReasonLength)
    {
      trimmedReason = trimmedReason[..MaxReasonLength];
    }

    return Result.Success(new LlmQuotaOverride(
      userId,
      dailyMessageQuota,
      monthlyTokenQuota,
      normalizedExpiry,
      trimmedReason,
      now,
      updatedByUserId));
  }
}
