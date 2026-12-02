using System.Globalization;
using Liturg.Modules.Rosary.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Rosary.Api;

/// <summary>
/// Valida parâmetros de consulta dos endpoints de terço.
/// </summary>
public static class RosaryQueryParser
{
  private const string DateFormat = "yyyy-MM-dd";

  /// <summary>
  /// Converte texto de data opcional em <see cref="DateOnly"/>.
  /// </summary>
  public static Result<DateOnly?> ParseOptionalDate(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw))
    {
      return Result.Success<DateOnly?>(null);
    }

    if (!DateOnly.TryParseExact(raw, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
    {
      return ValidationDate("rosary.date_invalid", "A data deve estar no formato yyyy-MM-dd.");
    }

    if (date.ToString(DateFormat, CultureInfo.InvariantCulture) != raw)
    {
      return ValidationDate("rosary.date_invalid", "A data informada é inválida.");
    }

    return Result.Success<DateOnly?>(date);
  }

  /// <summary>
  /// Converte o segmento de rota de data obrigatória.
  /// </summary>
  public static Result<DateOnly> ParseRequiredDate(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw))
    {
      return Validation("rosary.date_required", "O parâmetro data é obrigatório.");
    }

    if (!DateOnly.TryParseExact(raw, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
    {
      return Validation("rosary.date_invalid", "A data deve estar no formato yyyy-MM-dd.");
    }

    if (date.ToString(DateFormat, CultureInfo.InvariantCulture) != raw)
    {
      return Validation("rosary.date_invalid", "A data informada é inválida.");
    }

    return Result.Success(date);
  }

  /// <summary>
  /// Converte o tipo de terço da rota.
  /// </summary>
  public static Result<RosaryKind> ParseRosaryType(string? raw)
  {
    var def = string.IsNullOrWhiteSpace(raw)
      ? null
      : RosaryDefinitions.FindRosaryByPublicId(raw);
    if (def is null)
    {
      return Result.Failure<RosaryKind>(RosaryErrors.UnknownRosaryType);
    }

    return Result.Success(def.Kind);
  }

  /// <summary>
  /// Converte conjunto de mistérios opcional da query.
  /// </summary>
  public static Result<MysterySetId?> ParseOptionalMysterySet(string? raw)
  {
    if (string.IsNullOrWhiteSpace(raw))
    {
      return Result.Success<MysterySetId?>(null);
    }

    var def = RosaryDefinitions.FindMysterySetByPublicId(raw);
    if (def is null)
    {
      return Result.Failure<MysterySetId?>(RosaryErrors.UnknownMysterySet);
    }

    return Result.Success<MysterySetId?>(def.Set);
  }

  private static Result<DateOnly> Validation(string code, string message) =>
    Result.Failure<DateOnly>(new Error(code, message, ErrorType.Validation));

  private static Result<DateOnly?> ValidationDate(string code, string message) =>
    Result.Failure<DateOnly?>(new Error(code, message, ErrorType.Validation));
}