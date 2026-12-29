using Liturg.Modules.Bible.Domain;

namespace Liturg.Modules.Bible.Infrastructure.Persistence;

/// <summary>
/// Entidade de persistência EF Core para a tabela <c>bible.BibleChallengeCycles</c>.
/// </summary>
public sealed class BibleChallengeCycleEntity
{
  /// <summary>
  /// Identificador único do ciclo — chave primária.
  /// </summary>
  public Guid Id { get; set; }

  /// <summary>
  /// Identificador lógico do usuário autenticado (sem FK cross-schema para preservar isolamento modular).
  /// </summary>
  public Guid UserId { get; set; }

  /// <summary>
  /// Status atual do ciclo (<c>Active</c>, <c>Completed</c> ou <c>Archived</c>).
  /// </summary>
  public BibleChallengeStatus Status { get; set; }

  /// <summary>
  /// Data de início configurada pelo usuário.
  /// </summary>
  public DateOnly StartDate { get; set; }

  /// <summary>
  /// Data final prevista para conclusão do ciclo.
  /// </summary>
  public DateOnly TargetEndDate { get; set; }

  /// <summary>
  /// Versão incremental do cronograma atual.
  /// </summary>
  public int CurrentScheduleVersion { get; set; }

  /// <summary>
  /// Quantidade de recálculos de ritmo aplicados neste ciclo.
  /// </summary>
  public int RecalculationCount { get; set; }

  /// <summary>
  /// Instante UTC em que o ciclo foi iniciado.
  /// </summary>
  public DateTimeOffset StartedAtUtc { get; set; }

  /// <summary>
  /// Instante UTC de conclusão automática do ciclo, quando concluído.
  /// </summary>
  public DateTimeOffset? CompletedAtUtc { get; set; }

  /// <summary>
  /// Instante UTC de arquivamento do ciclo, quando arquivado.
  /// </summary>
  public DateTimeOffset? ArchivedAtUtc { get; set; }

  /// <summary>
  /// Instante UTC da última alteração registrada no ciclo.
  /// </summary>
  public DateTimeOffset UpdatedAtUtc { get; set; }

  /// <summary>
  /// Token nativo <c>rowversion</c> do SQL Server para controle de concorrência otimista.
  /// </summary>
  public byte[] RowVersion { get; set; } = [];

  /// <summary>
  /// Dias alocados no cronograma atual deste ciclo.
  /// </summary>
  public ICollection<BibleChallengeScheduleDayEntity> ScheduleDays { get; set; } = [];

  /// <summary>
  /// Conclusões individuais de capítulos pertencentes a este ciclo.
  /// </summary>
  public ICollection<BibleChapterCompletionEntity> Completions { get; set; } = [];
}
