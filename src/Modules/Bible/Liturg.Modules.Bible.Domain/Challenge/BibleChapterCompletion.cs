using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Domain;

/// <summary>
/// Entidade pertencente ao agregado <see cref="BibleChallengeCycle"/> que registra a conclusão individual de um capítulo canônico.
/// A unicidade é garantida pelo par <c>(CycleId, CanonicalChapterIndex)</c>.
/// </summary>
public sealed class BibleChapterCompletion
{
  private BibleChapterCompletion(
    Guid cycleId,
    int canonicalChapterIndex,
    DateOnly completedOnDate,
    DateTimeOffset completedAtUtc)
  {
    CycleId = cycleId;
    CanonicalChapterIndex = canonicalChapterIndex;
    CompletedOnDate = completedOnDate;
    CompletedAtUtc = completedAtUtc;
  }

  /// <summary>
  /// Identificador do ciclo do desafio ao qual esta conclusão pertence.
  /// </summary>
  public Guid CycleId { get; }

  /// <summary>
  /// Índice sequencial canônico global do capítulo concluído (1 a 1.301).
  /// </summary>
  public int CanonicalChapterIndex { get; }

  /// <summary>
  /// Data local de referência em que o usuário registrou a conclusão do capítulo (usada no cálculo de sequência).
  /// </summary>
  public DateOnly CompletedOnDate { get; }

  /// <summary>
  /// Instante UTC em que a conclusão foi registrada.
  /// </summary>
  public DateTimeOffset CompletedAtUtc { get; }

  /// <summary>
  /// Cria e valida uma conclusão de capítulo canônico.
  /// </summary>
  /// <param name="cycleId">Identificador do ciclo proprietário.</param>
  /// <param name="canonicalChapterIndex">Índice canônico global do capítulo (1 a 1.301).</param>
  /// <param name="completedOnDate">Data local da conclusão.</param>
  /// <param name="completedAtUtc">Instante UTC do registro.</param>
  /// <returns><see cref="Result{T}"/> com a conclusão validada ou erro de validação.</returns>
  public static Result<BibleChapterCompletion> Create(
    Guid cycleId,
    int canonicalChapterIndex,
    DateOnly completedOnDate,
    DateTimeOffset completedAtUtc)
  {
    if (cycleId == Guid.Empty)
    {
      return Result.Failure<BibleChapterCompletion>(BibleErrors.InvalidChapterStructure);
    }

    if (canonicalChapterIndex is < 1 or > BibleModule.ExpectedChapterCount)
    {
      return Result.Failure<BibleChapterCompletion>(BibleErrors.InvalidCanonicalChapterIndex);
    }

    return Result.Success(
      new BibleChapterCompletion(cycleId, canonicalChapterIndex, completedOnDate, completedAtUtc));
  }

  /// <summary>
  /// Reidrata uma instância de <see cref="BibleChapterCompletion"/> a partir de dados persistidos.
  /// </summary>
  /// <param name="cycleId">Identificador do ciclo proprietário.</param>
  /// <param name="canonicalChapterIndex">Índice canônico global do capítulo.</param>
  /// <param name="completedOnDate">Data local da conclusão.</param>
  /// <param name="completedAtUtc">Instante UTC do registro.</param>
  /// <returns>Instância reidratada de <see cref="BibleChapterCompletion"/>.</returns>
  public static BibleChapterCompletion Rehydrate(
    Guid cycleId,
    int canonicalChapterIndex,
    DateOnly completedOnDate,
    DateTimeOffset completedAtUtc) =>
    new(cycleId, canonicalChapterIndex, completedOnDate, completedAtUtc);
}
