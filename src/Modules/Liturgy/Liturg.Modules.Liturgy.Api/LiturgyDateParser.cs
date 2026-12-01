using System.Globalization;
using Liturg.SharedKernel;

namespace Liturg.Modules.Liturgy.Api;

/// <summary>
/// Valida e interpreta o parâmetro de data do endpoint de liturgia.
/// </summary>
public static class LiturgyDateParser
{
  private const string Format = "yyyy-MM-dd";

  /// <summary>
  /// Converte o texto <c>yyyy-MM-dd</c> em <see cref="DateOnly"/> ou falha de validação.
  /// </summary>
  public static Result<DateOnly> Parse(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw))
    {
      return Validation("liturgy.date_required", "O parâmetro data é obrigatório.");
    }

    if (!DateOnly.TryParseExact(raw, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
    {
      return Validation("liturgy.date_invalid", "A data deve estar no formato yyyy-MM-dd.");
    }

    if (date.ToString(Format, CultureInfo.InvariantCulture) != raw)
    {
      return Validation("liturgy.date_invalid", "A data informada é inválida.");
    }

    return Result.Success(date);
  }

  /// <summary>
  /// Interpreta o parâmetro <c>atualizar</c> da query string.
  /// </summary>
  public static Result<bool> ParseForceRefresh(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw))
    {
      return Result.Success(false);
    }

    if (bool.TryParse(raw, out var value))
    {
      return Result.Success(value);
    }

    return ValidationBool("liturgy.refresh_invalid", "O parâmetro atualizar deve ser true ou false.");
  }

  private static Result<DateOnly> Validation(string code, string message) =>
    Result.Failure<DateOnly>(new Error(code, message, ErrorType.Validation));

  private static Result<bool> ValidationBool(string code, string message) =>
    Result.Failure<bool>(new Error(code, message, ErrorType.Validation));
}