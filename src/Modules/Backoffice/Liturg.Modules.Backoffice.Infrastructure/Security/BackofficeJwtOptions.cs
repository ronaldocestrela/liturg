namespace Liturg.Modules.Backoffice.Infrastructure.Security;

/// <summary>
/// Configuração de JWT segregado do módulo Backoffice (<c>Backoffice:Jwt</c>, ADR-0042).
/// </summary>
public sealed class BackofficeJwtOptions
{
  /// <summary>
  /// Nome da seção de configuração.
  /// </summary>
  public const string SectionName = "Backoffice:Jwt";

  /// <summary>
  /// Chave de assinatura simétrica exclusiva do Backoffice (independente de <c>Account:Jwt:SigningKey</c>).
  /// </summary>
  public string SigningKey { get; set; } = "liturg-backoffice-dev-signing-key-32-chars!!";

  /// <summary>
  /// Tempo de vida do access token administrativo em minutos (TTL curto).
  /// </summary>
  public int AccessLifetimeMinutes { get; set; } = 15;

  /// <summary>
  /// Tempo de vida do refresh token administrativo em dias.
  /// </summary>
  public int RefreshLifetimeDays { get; set; } = 7;
}
