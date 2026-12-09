namespace Liturg.Modules.Backoffice.Infrastructure.Security;

/// <summary>
/// Configuração externa de bootstrap do primeiro administrador do Backoffice (<c>Backoffice:BootstrapAdmin</c>, ADR-0042).
/// </summary>
public sealed class BackofficeBootstrapAdminOptions
{
  /// <summary>
  /// Nome da seção de configuração.
  /// </summary>
  public const string SectionName = "Backoffice:BootstrapAdmin";

  /// <summary>
  /// E-mail do primeiro administrador (se vazio, o bootstrap é ignorado).
  /// </summary>
  public string? Email { get; set; }

  /// <summary>
  /// Senha inicial fornecida exclusivamente via variável de ambiente quando a conta ainda não existir.
  /// </summary>
  public string? Password { get; set; }

  /// <summary>
  /// Nome de exibição opcional ao criar a conta administradora inicial.
  /// </summary>
  public string? DisplayName { get; set; }
}
