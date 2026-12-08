using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Domain.Knowledge;

/// <summary>
/// Repositório de consulta híbrida (lookup exato por referência canônica + busca vetorial) sobre a base de conhecimento.
/// </summary>
public interface IKnowledgeSearchRepository
{
  /// <summary>
  /// Recupera parágrafos exatos do Catecismo da Igreja Católica no intervalo informado (Camada 1 da ADR-0033).
  /// </summary>
  /// <param name="startParagraph">Número do parágrafo inicial.</param>
  /// <param name="endParagraph">Número do parágrafo final.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com os trechos encontrados ordenados por parágrafo.</returns>
  Task<Result<IReadOnlyList<KnowledgeSearchHit>>> FindByCatechismParagraphsAsync(
    int startParagraph,
    int endParagraph,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Recupera trechos bíblicos que intersectam o capítulo e intervalo de versículos solicitados (Camada 1 da ADR-0033).
  /// </summary>
  /// <param name="bookAbbreviation">Abreviação canônica CNBB do livro.</param>
  /// <param name="chapter">Número do capítulo.</param>
  /// <param name="verseStart">Versículo inicial opcional.</param>
  /// <param name="verseEnd">Versículo final opcional.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com os trechos encontrados ordenados por versículo inicial.</returns>
  Task<Result<IReadOnlyList<KnowledgeSearchHit>>> FindByBibleReferenceAsync(
    string bookAbbreviation,
    int chapter,
    int? verseStart,
    int? verseEnd,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Executa busca semântica vetorial por distância de cosseno no SQL Server 2025 filtrada por modelo e limiar (Camada 2 da ADR-0033).
  /// </summary>
  /// <param name="queryVector">Vetor de embedding da consulta do usuário.</param>
  /// <param name="embeddingModel">Identificador do modelo de embedding para garantir comparação no mesmo espaço vetorial.</param>
  /// <param name="topK">Quantidade máxima de trechos a retornar.</param>
  /// <param name="minimumSimilarity">Limiar mínimo de similaridade de cosseno (0 a 1) para sustentar o modo fail-closed.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com os trechos acima do limiar ordenados por relevância decrescente.</returns>
  Task<Result<IReadOnlyList<KnowledgeSearchHit>>> SearchByVectorAsync(
    ReadOnlyMemory<float> queryVector,
    string embeddingModel,
    int topK,
    double minimumSimilarity,
    CancellationToken cancellationToken = default);
}
