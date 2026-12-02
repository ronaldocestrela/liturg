using Liturg.SharedKernel;

namespace Liturg.Modules.Rosary.Domain;

/// <summary>
/// Estado de progresso em um roteiro de terço (regra pura, sem persistência).
/// </summary>
/// <param name="RosaryKind">Tipo do terço.</param>
/// <param name="MysterySet">Conjunto de mistérios (relevante ao Santo Terço).</param>
/// <param name="StepIndex">Índice atual; zera ao concluir.</param>
/// <param name="IsCompleted">Indica se o último passo foi concluído.</param>
public sealed record RosaryProgress(
  RosaryKind RosaryKind,
  MysterySetId MysterySet,
  int StepIndex,
  bool IsCompleted)
{
  /// <summary>
  /// Cria progresso no início do roteiro.
  /// </summary>
  public static RosaryProgress Start(RosaryKind kind, MysterySetId mysterySet) =>
    new(kind, mysterySet, 0, false);

  /// <summary>
  /// Posiciona o progresso em um passo válido.
  /// </summary>
  public Result<RosaryProgress> TryAt(int stepIndex, int totalSteps)
  {
    if (stepIndex < 0 || stepIndex >= totalSteps)
    {
      return Result.Failure<RosaryProgress>(RosaryErrors.StepOutOfRange);
    }

    return Result.Success(this with { StepIndex = stepIndex, IsCompleted = false });
  }

  /// <summary>
  /// Avança uma conta; no último passo conclui e zera o índice salvo.
  /// </summary>
  public RosaryProgress Advance(int totalSteps)
  {
    if (IsCompleted)
    {
      return this;
    }

    if (StepIndex >= totalSteps - 1)
    {
      return this with { StepIndex = 0, IsCompleted = true };
    }

    return this with { StepIndex = StepIndex + 1 };
  }

  /// <summary>
  /// Recua uma conta; da conclusão volta ao último passo.
  /// </summary>
  public RosaryProgress Retreat(int totalSteps)
  {
    if (IsCompleted)
    {
      return this with { StepIndex = totalSteps - 1, IsCompleted = false };
    }

    if (StepIndex <= 0)
    {
      return this;
    }

    return this with { StepIndex = StepIndex - 1 };
  }
}