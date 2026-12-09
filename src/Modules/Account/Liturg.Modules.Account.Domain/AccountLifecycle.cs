namespace Liturg.Modules.Account.Domain;

/// <summary>
/// Estado operacional de uma conta de usuário no LITURG (ADR-0043).
/// </summary>
public enum AccountStatus
{
  /// <summary>
  /// Conta ativa com permissão normal de acesso.
  /// </summary>
  Active = 0,

  /// <summary>
  /// Conta suspensa administrativamente; login, refresh e requisições autenticadas são bloqueados.
  /// </summary>
  Suspended = 1
}

/// <summary>
/// Papel de acesso atribuído à conta para segregação entre usuários finais e operadores do Backoffice (ADR-0043).
/// </summary>
public enum AccountRole
{
  /// <summary>
  /// Usuário final do aplicativo LITURG.
  /// </summary>
  User = 0,

  /// <summary>
  /// Operador analítico do Backoffice com acesso somente leitura.
  /// </summary>
  Analyst = 1,

  /// <summary>
  /// Operador de suporte do Backoffice (revogação de sessões, suspensão e ajuste temporário de cota).
  /// </summary>
  Support = 2,

  /// <summary>
  /// Administrador pleno do Backoffice (assinaturas manuais e gestão de papéis).
  /// </summary>
  Admin = 3
}
