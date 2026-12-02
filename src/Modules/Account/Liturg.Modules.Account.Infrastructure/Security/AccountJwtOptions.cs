namespace Liturg.Modules.Account.Infrastructure.Security;

/// <summary>
/// Configuração de JWT do módulo Account.
/// </summary>
public sealed class AccountJwtOptions
{
  /// <summary>
  /// Chave de assinatura simétrica.
  /// </summary>
  public string SigningKey { get; set; } = "liturg-dev-signing-key-minimum-32-chars!!";

  /// <summary>
  /// Minutos de vida do access token.
  /// </summary>
  public int AccessLifetimeMinutes { get; set; } = 15;

  /// <summary>
  /// Dias de vida do refresh token.
  /// </summary>
  public int RefreshLifetimeDays { get; set; } = 30;
}