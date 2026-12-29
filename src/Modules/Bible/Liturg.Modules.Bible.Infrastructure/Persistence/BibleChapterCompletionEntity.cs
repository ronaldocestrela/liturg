namespace Liturg.Modules.Bible.Infrastructure.Persistence;

/// <summary>
/// Entidade de persistência EF Core para a tabela <c>bible.BibleChapterCompletions</c>.
/// </summary>
public sealed class BibleChapterCompletionEntity
{
  /// <summary>
  /// Identificador do ciclo proprietário (parte 1 da chave primária composta).
  /// </summary>
  public Guid CycleId { get; set; }

  /// <summary>
  /// Índice sequencial canônico global do capítulo concluído (parte 2 da chave primária composta).
  /// </summary>
  public int CanonicalChapterIndex { get; set; }

  /// <summary>
  /// Data local em que o capítulo foi concluído.
  /// </summary>
  public DateOnly CompletedOnDate { get; set; }

  /// <summary>
  /// Instante UTC em que a conclusão foi registrada.
  /// </summary>
  public DateTimeOffset CompletedAtUtc { get; set; }
}
