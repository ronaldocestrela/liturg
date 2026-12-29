namespace Liturg.Modules.Bible.Infrastructure.Persistence;

/// <summary>
/// Entidade de persistência EF Core para a tabela <c>bible.BibleChapters</c>,
/// armazenando os versículos serializados em <see cref="VersesJson"/> (<c>nvarchar(max)</c>) para leitura sem JOIN.
/// </summary>
public sealed class BibleChapterEntity
{
  /// <summary>
  /// Índice sequencial canônico global do capítulo (1 a 1.301) — chave primária.
  /// </summary>
  public int CanonicalIndex { get; set; }

  /// <summary>
  /// Ordem canônica do livro ao qual o capítulo pertence (1 a 73).
  /// </summary>
  public int BookOrder { get; set; }

  /// <summary>
  /// Abreviação canônica CNBB do livro.
  /// </summary>
  public string BookAbbreviation { get; set; } = string.Empty;

  /// <summary>
  /// Nome oficial em Português do Brasil do livro.
  /// </summary>
  public string BookName { get; set; } = string.Empty;

  /// <summary>
  /// Número do capítulo dentro do livro.
  /// </summary>
  public int ChapterNumber { get; set; }

  /// <summary>
  /// Quantidade total de versículos no capítulo.
  /// </summary>
  public int VerseCount { get; set; }

  /// <summary>
  /// Identificador de versão do corpus ingerido.
  /// </summary>
  public string CorpusVersion { get; set; } = string.Empty;

  /// <summary>
  /// Nome oficial da tradução bíblica.
  /// </summary>
  public string TranslationName { get; set; } = string.Empty;

  /// <summary>
  /// Hash SHA-256 determinístico do conteúdo do capítulo para controle de idempotência.
  /// </summary>
  public string ContentHash { get; set; } = string.Empty;

  /// <summary>
  /// Coleção ordenada de versículos serializada em JSON (<c>nvarchar(max)</c>).
  /// </summary>
  public string VersesJson { get; set; } = "[]";

  /// <summary>
  /// Carimbo temporal UTC da última atualização do registro.
  /// </summary>
  public DateTimeOffset UpdatedAtUtc { get; set; }
}
