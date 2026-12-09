using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Domain;

/// <summary>
/// Erros previsíveis do módulo Account.
/// </summary>
public static class AccountErrors
{
  /// <summary>
  /// E-mail já cadastrado em conta própria.
  /// </summary>
  public static readonly Error EmailTaken =
    new("account.email_taken", "Este e-mail já possui conta.", ErrorType.Conflict);

  /// <summary>
  /// Credenciais inválidas.
  /// </summary>
  public static readonly Error InvalidCredentials =
    new("account.invalid_credentials", "E-mail ou senha incorretos.", ErrorType.Validation);

  /// <summary>
  /// Refresh inválido ou expirado.
  /// </summary>
  public static readonly Error InvalidRefresh =
    new("account.invalid_refresh", "Sessão expirada. Entre novamente.", ErrorType.Validation);

  /// <summary>
  /// Provedor externo indisponível ou mal configurado.
  /// </summary>
  public static readonly Error ProviderUnavailable =
    new("account.provider_unavailable", "Entrada social indisponível no momento.", ErrorType.ExternalFailure);

  /// <summary>
  /// Token do provedor rejeitado.
  /// </summary>
  public static readonly Error ProviderTokenInvalid =
    new("account.provider_token_invalid", "Não foi possível validar a entrada social.", ErrorType.Validation);

  /// <summary>
  /// Provedor desconhecido na rota.
  /// </summary>
  public static readonly Error ProviderUnknown =
    new("account.provider_unknown", "Provedor de entrada não suportado.", ErrorType.Validation);

  /// <summary>
  /// Entrada sem identificação de usuário.
  /// </summary>
  public static readonly Error Unauthorized =
    new("account.unauthorized", "Autenticação necessária.", ErrorType.Validation);

  /// <summary>
  /// Conflito de versão na sincronização.
  /// </summary>
  public static readonly Error SyncConflict =
    new("account.sync_conflict", "A conta em outro aparelho está mais recente.", ErrorType.Conflict);

  /// <summary>
  /// E-mail em formato inválido.
  /// </summary>
  public static readonly Error EmailInvalid =
    new("account.email_invalid", "Informe um e-mail válido.", ErrorType.Validation);

  /// <summary>
  /// Senha insuficiente.
  /// </summary>
  public static readonly Error PasswordTooShort =
    new("account.password_too_short", "A senha deve ter pelo menos 8 caracteres.", ErrorType.Validation);

  /// <summary>
  /// Nome de exibição vazio.
  /// </summary>
  public static readonly Error DisplayNameRequired =
    new("account.display_name_required", "Informe o nome de exibição.", ErrorType.Validation);

  /// <summary>
  /// Entrada de atividade devocional inválida.
  /// </summary>
  public static readonly Error InvalidActivityEntry =
    new("account.invalid_activity_entry", "Registro de atividade devocional inválido.", ErrorType.Validation);

  /// <summary>
  /// Conta suspensa administrativamente, impedida de autenticar ou acessar recursos protegidos (ADR-0043).
  /// </summary>
  public static readonly Error AccountSuspended =
    new("account.suspended", "Esta conta está suspensa. Entre em contato com o suporte.", ErrorType.Forbidden);

  /// <summary>
  /// Motivo da suspensão não informado.
  /// </summary>
  public static readonly Error SuspensionReasonRequired =
    new("account.suspension_reason_required", "Informe o motivo da suspensão da conta.", ErrorType.Validation);

  /// <summary>
  /// Motivo da suspensão excede o tamanho máximo permitido.
  /// </summary>
  public static readonly Error SuspensionReasonTooLong =
    new("account.suspension_reason_too_long", "O motivo da suspensão excede o limite de caracteres permitido.", ErrorType.Validation);

  /// <summary>
  /// Tentativa de suspender uma conta que já se encontra suspensa.
  /// </summary>
  public static readonly Error AccountAlreadySuspended =
    new("account.already_suspended", "A conta já se encontra suspensa.", ErrorType.Conflict);

  /// <summary>
  /// Tentativa de reativar uma conta que já está ativa.
  /// </summary>
  public static readonly Error AccountNotSuspended =
    new("account.not_suspended", "A conta não está suspensa.", ErrorType.Conflict);

  /// <summary>
  /// Conta de usuário não localizada pelo identificador informado.
  /// </summary>
  public static readonly Error AccountNotFound =
    new("account.not_found", "Conta de usuário não encontrada.", ErrorType.NotFound);

  /// <summary>
  /// Papel operacional informado não é reconhecido.
  /// </summary>
  public static readonly Error InvalidRole =
    new("account.invalid_role", "Papel de conta inválido. Utilize User, Analyst, Support ou Admin.", ErrorType.Validation);

  /// <summary>
  /// Tentativa de rebaixar o último administrador ativo do sistema.
  /// </summary>
  public static readonly Error CannotDemoteLastAdmin =
    new("account.cannot_demote_last_admin", "Não é permitido rebaixar o último administrador ativo.", ErrorType.Conflict);
}