using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Domain;

/// <summary>
/// Entidade pertencente ao agregado <see cref="BibleChallengeCycle"/> que representa um dia alocado no cronograma de leitura.
/// Armazena a lista explícita de índices canônicos para suportar leituras fora de ordem antes de uma compressão (ADR-0053).
/// </summary>
public sealed class BibleChallengeScheduleDay
{
  private BibleChallengeScheduleDay(
    Guid cycleId,
    int dayNumber,
    DateOnly scheduledDate,
    IReadOnlyList<int> canonicalChapterIndices,
    int totalVerses)
  {
    CycleId = cycleId;
    DayNumber = dayNumber;
    ScheduledDate = scheduledDate;
    CanonicalChapterIndices = Array.AsReadOnly(canonicalChapterIndices.ToArray());
    TotalVerses = totalVerses;
  }

  /// <summary>
  /// Identificador do ciclo do desafio ao qual este dia pertence.
  /// </summary>
  public Guid CycleId { get; }

  /// <summary>
  /// Número sequencial do dia no cronograma atual (1..D).
  /// </summary>
  public int DayNumber { get; }

  /// <summary>
  /// Data prevista para a leitura deste dia no calendário.
  /// </summary>
  public DateOnly ScheduledDate { get; }

  /// <summary>
  /// Lista ordenada e imutável de índices canônicos de capítulos (1 a 1.301) atribuídos a este dia.
  /// </summary>
  public IReadOnlyList<int> CanonicalChapterIndices { get; }

  /// <summary>
  /// Soma total de versículos dos capítulos atribuídos a este dia.
  /// </summary>
  public int TotalVerses { get; }

  /// <summary>
  /// Cria e valida uma instância de <see cref="BibleChallengeScheduleDay"/>.
  /// </summary>
  /// <param name="cycleId">Identificador do ciclo proprietário.</param>
  /// <param name="dayNumber">Número sequencial do dia (<c>&gt;= 1</c>).</param>
  /// <param name="scheduledDate">Data prevista no calendário.</param>
  /// <param name="canonicalChapterIndices">Índices canônicos dos capítulos atribuídos ao dia.</param>
  /// <param name="totalVerses">Soma de versículos dos capítulos do dia (positivo).</param>
  /// <returns><see cref="Result{T}"/> com o dia validado ou erro de validação.</returns>
  public static Result<BibleChallengeScheduleDay> Create(
    Guid cycleId,
    int dayNumber,
    DateOnly scheduledDate,
    IReadOnlyList<int>? canonicalChapterIndices,
    int totalVerses)
  {
    if (cycleId == Guid.Empty)
    {
      return Result.Failure<BibleChallengeScheduleDay>(BibleErrors.InvalidChapterStructure);
    }

    if (dayNumber <= 0)
    {
      return Result.Failure<BibleChallengeScheduleDay>(BibleErrors.InvalidDayNumber);
    }

    if (canonicalChapterIndices is null || canonicalChapterIndices.Count == 0 || totalVerses <= 0)
    {
      return Result.Failure<BibleChallengeScheduleDay>(BibleErrors.EmptyScheduleChapters);
    }

    var seen = new HashSet<int>(canonicalChapterIndices.Count);
    foreach (var index in canonicalChapterIndices)
    {
      if (index is < 1 or > BibleModule.ExpectedChapterCount)
      {
        return Result.Failure<BibleChallengeScheduleDay>(BibleErrors.InvalidCanonicalChapterIndex);
      }

      if (!seen.Add(index))
      {
        return Result.Failure<BibleChallengeScheduleDay>(BibleErrors.InvalidChapterStructure);
      }
    }

    return Result.Success(
      new BibleChallengeScheduleDay(
        cycleId,
        dayNumber,
        scheduledDate,
        canonicalChapterIndices,
        totalVerses));
  }

  /// <summary>
  /// Reidrata um <see cref="BibleChallengeScheduleDay"/> a partir de dados já persistidos no banco.
  /// </summary>
  /// <param name="cycleId">Identificador do ciclo proprietário.</param>
  /// <param name="dayNumber">Número sequencial do dia.</param>
  /// <param name="scheduledDate">Data prevista no calendário.</param>
  /// <param name="canonicalChapterIndices">Índices canônicos atribuídos ao dia.</param>
  /// <param name="totalVerses">Total de versículos do dia.</param>
  /// <returns>Instância reidratada de <see cref="BibleChallengeScheduleDay"/>.</returns>
  public static BibleChallengeScheduleDay Rehydrate(
    Guid cycleId,
    int dayNumber,
    DateOnly scheduledDate,
    IReadOnlyList<int> canonicalChapterIndices,
    int totalVerses) =>
    new(cycleId, dayNumber, scheduledDate, canonicalChapterIndices, totalVerses);

  /// <summary>
  /// Verifica se o capítulo informado está alocado neste dia do cronograma.
  /// </summary>
  /// <param name="canonicalChapterIndex">Índice canônico do capítulo (1 a 1.301).</param>
  /// <returns><c>true</c> se o capítulo pertence a este dia; caso contrário, <c>false</c>.</returns>
  public bool ContainsChapter(int canonicalChapterIndex)
  {
    for (var i = 0; i < CanonicalChapterIndices.Count; i++)
    {
      if (CanonicalChapterIndices[i] == canonicalChapterIndex)
      {
        return true;
      }
    }

    return false;
  }

  /// <summary>
  /// Verifica se todos os capítulos atribuídos a este dia estão presentes no conjunto de capítulos concluídos.
  /// </summary>
  /// <param name="completedChapterIndices">Conjunto de índices canônicos já concluídos no ciclo.</param>
  /// <returns><c>true</c> quando 100% dos capítulos do dia foram concluídos.</returns>
  public bool IsCompletedBy(IReadOnlySet<int> completedChapterIndices)
  {
    ArgumentNullException.ThrowIfNull(completedChapterIndices);
    if (CanonicalChapterIndices.Count == 0)
    {
      return false;
    }

    for (var i = 0; i < CanonicalChapterIndices.Count; i++)
    {
      if (!completedChapterIndices.Contains(CanonicalChapterIndices[i]))
      {
        return false;
      }
    }

    return true;
  }

  /// <summary>
  /// Retorna uma cópia deste dia com novo <see cref="DayNumber"/> preservando data e capítulos originais.
  /// </summary>
  internal BibleChallengeScheduleDay WithDayNumber(int newDayNumber) =>
    new(CycleId, newDayNumber, ScheduledDate, CanonicalChapterIndices, TotalVerses);
}
