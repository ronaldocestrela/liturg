using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Domain;

/// <summary>
/// Regras de validação pura para entradas do log de atividades devocionais.
/// </summary>
public static class DevotionalActivityRules
{
  /// <summary>
  /// Token estável para registro de leitura diária concluída.
  /// </summary>
  public const string LiturgyKind = "LEITURA_DIARIA";

  /// <summary>
  /// Token estável para registro de oração realizada.
  /// </summary>
  public const string PrayerKind = "ORACAO";

  /// <summary>
  /// Token estável para registro de dia concluído no Desafio da Bíblia em 1 Ano.
  /// </summary>
  public const string BibleChallengeKind = "DESAFIO_BIBLIA";

  /// <summary>
  /// Comprimento máximo permitido para o título da atividade.
  /// </summary>
  public const int MaxTitleLength = 200;

  /// <summary>
  /// Comprimento máximo permitido para o identificador de referência opcional.
  /// </summary>
  public const int MaxReferenceIdLength = 128;

  /// <summary>
  /// Valida uma entrada proposta antes da gravação no log append-only.
  /// </summary>
  /// <param name="entry">Entrada proposta pelo cliente.</param>
  /// <returns>Um <see cref="Result"/> indicando sucesso ou falha de validação.</returns>
  public static Result Validate(DevotionalActivityEntry entry)
  {
    if (entry.Id == Guid.Empty)
    {
      return Result.Failure(AccountErrors.InvalidActivityEntry);
    }

    var normalizedKind = entry.ActivityKind?.Trim().ToUpperInvariant();
    if (normalizedKind is not (LiturgyKind or PrayerKind or BibleChallengeKind))
    {
      return Result.Failure(AccountErrors.InvalidActivityEntry);
    }

    if (string.IsNullOrWhiteSpace(entry.Title) || entry.Title.Trim().Length > MaxTitleLength)
    {
      return Result.Failure(AccountErrors.InvalidActivityEntry);
    }

    if (entry.ReferenceId is not null && entry.ReferenceId.Trim().Length > MaxReferenceIdLength)
    {
      return Result.Failure(AccountErrors.InvalidActivityEntry);
    }

    return Result.Success();
  }
}
