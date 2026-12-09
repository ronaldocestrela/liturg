namespace Liturg.Modules.Account.Infrastructure.Persistence;

/// <summary>
/// Linha de usuário.
/// </summary>
public sealed class UserEntity
{
  /// <summary>
  /// Chave.
  /// </summary>
  public Guid Id { get; set; }

  /// <summary>
  /// E-mail único.
  /// </summary>
  public string Email { get; set; } = string.Empty;

  /// <summary>
  /// Nome de exibição.
  /// </summary>
  public string DisplayName { get; set; } = string.Empty;

  /// <summary>
  /// Hash de senha opcional.
  /// </summary>
  public string? PasswordHash { get; set; }

  /// <summary>
  /// Instante UTC de criação da conta (ADR-0043).
  /// </summary>
  public DateTimeOffset CreatedAtUtc { get; set; }

  /// <summary>
  /// Instante UTC do último login concluído (ADR-0043).
  /// </summary>
  public DateTimeOffset? LastLoginAtUtc { get; set; }

  /// <summary>
  /// Status operacional da conta (<c>Active</c> ou <c>Suspended</c>).
  /// </summary>
  public string Status { get; set; } = "Active";

  /// <summary>
  /// Instante UTC em que a conta foi suspensa.
  /// </summary>
  public DateTimeOffset? SuspendedAtUtc { get; set; }

  /// <summary>
  /// Motivo auditado da suspensão administrativa.
  /// </summary>
  public string? SuspensionReason { get; set; }

  /// <summary>
  /// Papel atribuído à conta (<c>User</c>, <c>Analyst</c>, <c>Support</c> ou <c>Admin</c>).
  /// </summary>
  public string Role { get; set; } = "User";
}

/// <summary>
/// Vínculo com provedor social.
/// </summary>
public sealed class ExternalLoginEntity
{
  /// <summary>
  /// Usuário associado.
  /// </summary>
  public Guid UserId { get; set; }

  /// <summary>
  /// Código do provedor.
  /// </summary>
  public int Provider { get; set; }

  /// <summary>
  /// Subject no provedor.
  /// </summary>
  public string ProviderSubject { get; set; } = string.Empty;
}

/// <summary>
/// Refresh token armazenado.
/// </summary>
public sealed class RefreshTokenEntity
{
  /// <summary>
  /// Chave.
  /// </summary>
  public Guid Id { get; set; }

  /// <summary>
  /// Dono.
  /// </summary>
  public Guid UserId { get; set; }

  /// <summary>
  /// Hash do token.
  /// </summary>
  public string TokenHash { get; set; } = string.Empty;

  /// <summary>
  /// Expiração.
  /// </summary>
  public DateTimeOffset ExpiresAt { get; set; }
}

/// <summary>
/// Documento de favoritos.
/// </summary>
public sealed class FavoriteDocumentEntity
{
  /// <summary>
  /// Usuário.
  /// </summary>
  public Guid UserId { get; set; }

  /// <summary>
  /// Versão.
  /// </summary>
  public long Version { get; set; }

  /// <summary>
  /// Ids serializados.
  /// </summary>
  public string PrayerIdsJson { get; set; } = "[]";
}

/// <summary>
/// Documento de preferências.
/// </summary>
public sealed class PreferenceDocumentEntity
{
  /// <summary>
  /// Usuário.
  /// </summary>
  public Guid UserId { get; set; }

  /// <summary>
  /// Versão.
  /// </summary>
  public long Version { get; set; }

  /// <summary>
  /// Token de aparência.
  /// </summary>
  public string Appearance { get; set; } = "pergaminho";

  /// <summary>
  /// Escala de leitura.
  /// </summary>
  public decimal ReadingScale { get; set; } = 1.0m;
}

/// <summary>
/// Progresso por terço.
/// </summary>
public sealed class RosaryProgressEntity
{
  /// <summary>
  /// Usuário.
  /// </summary>
  public Guid UserId { get; set; }

  /// <summary>
  /// Tipo.
  /// </summary>
  public string RosaryKind { get; set; } = string.Empty;

  /// <summary>
  /// Conjunto.
  /// </summary>
  public string MysterySet { get; set; } = string.Empty;

  /// <summary>
  /// Versão.
  /// </summary>
  public long Version { get; set; }

  /// <summary>
  /// Passo atual.
  /// </summary>
  public int StepIndex { get; set; }

  /// <summary>
  /// Concluído.
  /// </summary>
  public bool IsCompleted { get; set; }
}

/// <summary>
/// Log de conclusões serializado.
/// </summary>
public sealed class CompletionLogEntity
{
  /// <summary>
  /// Usuário.
  /// </summary>
  public Guid UserId { get; set; }

  /// <summary>
  /// Versão.
  /// </summary>
  public long Version { get; set; }

  /// <summary>
  /// Entradas em JSON.
  /// </summary>
  public string EntriesJson { get; set; } = "[]";
}

/// <summary>
/// Log serializado de atividades devocionais (leituras diárias e orações feitas).
/// </summary>
public sealed class DevotionalActivityLogEntity
{
  /// <summary>
  /// Usuário dono do log.
  /// </summary>
  public Guid UserId { get; set; }

  /// <summary>
  /// Versão atual do log.
  /// </summary>
  public long Version { get; set; }

  /// <summary>
  /// Entradas serializadas em JSON.
  /// </summary>
  public string EntriesJson { get; set; } = "[]";
}