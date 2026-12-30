namespace Liturg.Modules.Bible.Infrastructure.Persistence;

/// <summary>
/// Entidade de persistência EF Core para a tabela <c>bible.BibleChallengeScheduleDays</c>.
/// </summary>
public sealed class BibleChallengeScheduleDayEntity
{
  /// <summary>
  /// Identificador do ciclo proprietário (parte 1 da chave primária composta).
  /// </summary>
  public Guid CycleId { get; set; }

  /// <summary>
  /// Número sequencial do dia no cronograma (parte 2 da chave primária composta).
  /// </summary>
  public int DayNumber { get; set; }

  /// <summary>
  /// Data prevista para a leitura deste dia no calendário.
  /// </summary>
  public DateOnly ScheduledDate { get; set; }

  /// <summary>
  /// Lista ordenada de índices canônicos dos capítulos atribuídos ao dia serializada em JSON (<c>nvarchar(max)</c>).
  /// </summary>
  public string ChapterIndicesJson { get; set; } = "[]";

  /// <summary>
  /// Soma total de versículos dos capítulos atribuídos ao dia.
  /// </summary>
  public int TotalVerses { get; set; }
}
