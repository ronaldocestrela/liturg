namespace Liturg.Modules.Account.Domain;

/// <summary>
/// Conta de usuário no LITURG.
/// </summary>
/// <param name="Id">Identificador interno.</param>
/// <param name="Email">E-mail normalizado em minúsculas.</param>
/// <param name="DisplayName">Nome exibido na interface.</param>
/// <param name="PasswordHash">Hash da senha; nulo se a conta só usa provedor externo.</param>
public sealed record AccountUser(
  Guid Id,
  string Email,
  string DisplayName,
  string? PasswordHash);