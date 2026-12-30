using Liturg.SharedKernel.Bible;

namespace Liturg.Modules.Bible.Infrastructure.Persistence;

/// <summary>
/// Entidade de persistência EF Core para a tabela <c>bible.BibleBooks</c>.
/// </summary>
public sealed class BibleBookEntity
{
  /// <summary>
  /// Ordem canônica do livro no cânon católico (1 a 73) — chave primária.
  /// </summary>
  public int Order { get; set; }

  /// <summary>
  /// Abreviação canônica CNBB do livro (ex.: <c>Gn</c>, <c>Jo</c>, <c>2Mc</c>).
  /// </summary>
  public string Abbreviation { get; set; } = string.Empty;

  /// <summary>
  /// Nome oficial em Português do Brasil do livro.
  /// </summary>
  public string CanonicalName { get; set; } = string.Empty;

  /// <summary>
  /// Testamento ao qual o livro pertence.
  /// </summary>
  public Testament Testament { get; set; }

  /// <summary>
  /// Indica se o livro pertence ao conjunto deuterocanônico do Antigo Testamento.
  /// </summary>
  public bool IsDeuterocanonical { get; set; }

  /// <summary>
  /// Quantidade total de capítulos do livro.
  /// </summary>
  public int ChapterCount { get; set; }

  /// <summary>
  /// Quantidade total de versículos do livro.
  /// </summary>
  public int VerseCount { get; set; }

  /// <summary>
  /// Carimbo temporal UTC da última atualização do registro.
  /// </summary>
  public DateTimeOffset UpdatedAtUtc { get; set; }
}
