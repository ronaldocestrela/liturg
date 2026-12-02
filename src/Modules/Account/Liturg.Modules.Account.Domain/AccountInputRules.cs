using System.Net.Mail;
using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Domain;

/// <summary>
/// Validações de entrada de cadastro e senha.
/// </summary>
public static class AccountInputRules
{
  /// <summary>
  /// Normaliza e valida e-mail.
  /// </summary>
  public static Result<string> NormalizeEmail(string? email)
  {
    if (string.IsNullOrWhiteSpace(email))
    {
      return Result.Failure<string>(AccountErrors.EmailInvalid);
    }

    var trimmed = email.Trim();
    try
    {
      _ = new MailAddress(trimmed);
    }
    catch
    {
      return Result.Failure<string>(AccountErrors.EmailInvalid);
    }

    return Result.Success(trimmed.ToLowerInvariant());
  }

  /// <summary>
  /// Valida senha de cadastro.
  /// </summary>
  public static Result ValidatePassword(string? password)
  {
    if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
    {
      return Result.Failure(AccountErrors.PasswordTooShort);
    }

    return Result.Success();
  }

  /// <summary>
  /// Valida nome de exibição.
  /// </summary>
  public static Result<string> ValidateDisplayName(string? displayName)
  {
    if (string.IsNullOrWhiteSpace(displayName))
    {
      return Result.Failure<string>(AccountErrors.DisplayNameRequired);
    }

  return Result.Success(displayName.Trim());
  }

  /// <summary>
  /// Interpreta token de aparência.
  /// </summary>
  public static Result<string> ValidateAppearance(string? appearance)
  {
    var token = appearance?.Trim().ToLowerInvariant();
    return token switch
    {
      "pergaminho" or "vigilia" or "sistema" => Result.Success(token),
      _ => Result.Failure<string>(new Error(
        "account.appearance_invalid",
        "Aparência inválida.",
        ErrorType.Validation))
    };
  }

  /// <summary>
  /// Interpreta escala de leitura permitida.
  /// </summary>
  public static Result<decimal> ValidateReadingScale(decimal scale)
  {
    var allowed = new[] { 0.92m, 1.0m, 1.15m, 1.3m };
    if (!allowed.Contains(scale))
    {
      return Result.Failure<decimal>(new Error(
        "account.reading_scale_invalid",
        "Escala de leitura inválida.",
        ErrorType.Validation));
    }

    return Result.Success(scale);
  }
}