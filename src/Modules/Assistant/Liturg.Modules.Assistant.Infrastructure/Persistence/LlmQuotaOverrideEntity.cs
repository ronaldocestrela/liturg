namespace Liturg.Modules.Assistant.Infrastructure.Persistence;

/// <summary>
/// Entidade EF Core para overrides individuais de cota de LLM em <c>assistant.LlmQuotaOverrides</c> (ADR-0044).
/// </summary>
public sealed class LlmQuotaOverrideEntity
{
  /// <summary>
  /// Identificador do usuário (chave primária).
  /// </summary>
  public Guid UserId { get; set; }

  /// <summary>
  /// Limite diário sobrescrito de perguntas concluídas; <c>null</c> mantém o padrão global.
  /// </summary>
  public int? DailyMessageQuota { get; set; }

  /// <summary>
  /// Limite mensal sobrescrito de tokens; <c>null</c> mantém o padrão global.
  /// </summary>
  public long? MonthlyTokenQuota { get; set; }

  /// <summary>
  /// Instante UTC de expiração do override; <c>null</c> para vigência indefinida.
  /// </summary>
  public DateTimeOffset? ExpiresAtUtc { get; set; }

  /// <summary>
  /// Motivo administrativo auditável do ajuste.
  /// </summary>
  public string Reason { get; set; } = string.Empty;

  /// <summary>
  /// Instante UTC da última alteração.
  /// </summary>
  public DateTimeOffset UpdatedAtUtc { get; set; }

  /// <summary>
  /// Identificador do operador administrativo que aplicou o override.
  /// </summary>
  public Guid UpdatedByUserId { get; set; }
}
