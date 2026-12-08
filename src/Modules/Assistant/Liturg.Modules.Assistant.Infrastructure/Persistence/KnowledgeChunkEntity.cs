using Microsoft.Data.SqlTypes;

namespace Liturg.Modules.Assistant.Infrastructure.Persistence;

/// <summary>
/// Entidade de persistência EF Core para trechos vetorizados da Bíblia Católica e do CIC no SQL Server 2025.
/// </summary>
public sealed class KnowledgeChunkEntity
{
  /// <summary>
  /// Identificador único do trecho.
  /// </summary>
  public Guid Id { get; set; }

  /// <summary>
  /// Código canônico da origem (<c>"CIC"</c> ou <c>"Biblia"</c>).
  /// </summary>
  public string SourceType { get; set; } = string.Empty;

  /// <summary>
  /// Chave determinística estável do trecho dentro da fonte e versão do corpus.
  /// </summary>
  public string ChunkKey { get; set; } = string.Empty;

  /// <summary>
  /// Versão do corpus utilizado na ingestão.
  /// </summary>
  public string CorpusVersion { get; set; } = string.Empty;

  /// <summary>
  /// Referência canônica formatada (ex.: <c>CIC, n. 1324</c>, <c>Jo 6,51-58</c>).
  /// </summary>
  public string CanonicalReference { get; set; } = string.Empty;

  /// <summary>
  /// Texto original preservado para leitura e citação verificável.
  /// </summary>
  public string Content { get; set; } = string.Empty;

  /// <summary>
  /// Texto normalizado utilizado no cálculo do hash de idempotência.
  /// </summary>
  public string NormalizedContent { get; set; } = string.Empty;

  /// <summary>
  /// Hash SHA-256 em hexadecimal minúsculo para controle de idempotência.
  /// </summary>
  public string ContentHash { get; set; } = string.Empty;

  /// <summary>
  /// Nome do modelo de embedding que gerou o vetor armazenado.
  /// </summary>
  public string EmbeddingModel { get; set; } = string.Empty;

  /// <summary>
  /// Vetor nativo <c>VECTOR(1536)</c> do SQL Server 2025 (ADR-0033).
  /// </summary>
  public SqlVector<float> Embedding { get; set; }

  /// <summary>
  /// Número do parágrafo do Catecismo (1 a 2865), quando aplicável.
  /// </summary>
  public int? ParagraphNumber { get; set; }

  /// <summary>
  /// Título da Parte do Catecismo, quando aplicável.
  /// </summary>
  public string? PartTitle { get; set; }

  /// <summary>
  /// Título da Seção do Catecismo, quando aplicável.
  /// </summary>
  public string? SectionTitle { get; set; }

  /// <summary>
  /// Título do Capítulo do Catecismo, quando aplicável.
  /// </summary>
  public string? ChapterTitle { get; set; }

  /// <summary>
  /// Título do Artigo do Catecismo, quando aplicável.
  /// </summary>
  public string? ArticleTitle { get; set; }

  /// <summary>
  /// Rótulo do testamento bíblico, quando aplicável.
  /// </summary>
  public string? Testament { get; set; }

  /// <summary>
  /// Nome canônico do livro bíblico, quando aplicável.
  /// </summary>
  public string? BookName { get; set; }

  /// <summary>
  /// Abreviação canônica CNBB do livro bíblico, quando aplicável.
  /// </summary>
  public string? BookAbbreviation { get; set; }

  /// <summary>
  /// Ordem canônica do livro na Bíblia Católica (1 a 73), quando aplicável.
  /// </summary>
  public int? BookOrder { get; set; }

  /// <summary>
  /// Número do capítulo bíblico, quando aplicável.
  /// </summary>
  public int? Chapter { get; set; }

  /// <summary>
  /// Versículo inicial da janela contígua, quando aplicável.
  /// </summary>
  public int? VerseStart { get; set; }

  /// <summary>
  /// Versículo final da janela contígua, quando aplicável.
  /// </summary>
  public int? VerseEnd { get; set; }

  /// <summary>
  /// Instante UTC da última indexação ou atualização.
  /// </summary>
  public DateTimeOffset UpdatedAtUtc { get; set; }
}
