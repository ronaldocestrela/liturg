namespace Liturg.SharedKernel;

/// <summary>
/// Fator de escala tipográfica para leitura de Escritura e orações.
/// </summary>
public readonly record struct ReadingScale
{
  private static readonly decimal[] AllowedFactors = [0.92m, 1.0m, 1.15m, 1.3m];

  private ReadingScale(decimal factor)
  {
    Factor = factor;
  }

  /// <summary>
  /// Multiplicador aplicado ao corpo de leitura (0,92, 1,0, 1,15 ou 1,3).
  /// </summary>
  public decimal Factor { get; }

  /// <summary>
  /// Valida e cria uma escala permitida pelo produto.
  /// </summary>
  /// <param name="factor">Fator solicitado pelo usuário.</param>
  public static Result<ReadingScale> Create(decimal factor)
  {
    foreach (var allowed in AllowedFactors)
    {
      if (factor == allowed)
      {
        return Result.Success(new ReadingScale(factor));
      }
    }

    var error = new Error(
      "reading_scale.not_allowed",
      "Escala de leitura inválida. Valores permitidos: 0,92, 1,0, 1,15 e 1,3.",
      ErrorType.Validation);

    return Result.Failure<ReadingScale>(error);
  }
}