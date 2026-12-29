using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Domain;

/// <summary>
/// Repositório de escrita e manutenção idempotente do texto bíblico canônico no schema <c>bible</c>.
/// </summary>
public interface IBibleIngestionRepository
{
  /// <summary>
  /// Obtém o mapa de <see cref="BibleChapter.CanonicalIndex"/> para <see cref="BibleChapter.ContentHash"/>
  /// atualmente persistidos no banco de dados.
  /// </summary>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Dicionário mapeando índice canônico para o hash SHA-256 armazenado.</returns>
  Task<IReadOnlyDictionary<int, string>> GetExistingChapterHashesAsync(
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Insere ou atualiza de forma idempotente os metadados dos 73 livros canônicos da Bíblia Católica.
  /// </summary>
  /// <param name="books">Coleção validada de livros canônicos ordenados (1 a 73).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a quantidade de livros persistidos ou erro de persistência.</returns>
  Task<Result<int>> UpsertBooksAsync(
    IReadOnlyList<BibleBook> books,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Insere ou atualiza de forma idempotente um conjunto de capítulos bíblicos novos ou modificados.
  /// </summary>
  /// <param name="chapters">Capítulos validados com seus respectivos versículos e <see cref="BibleChapter.ContentHash"/>.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a quantidade de capítulos persistidos ou erro de persistência.</returns>
  Task<Result<int>> UpsertChaptersAsync(
    IReadOnlyList<BibleChapter> chapters,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Retorna a quantidade total de capítulos bíblicos atualmente persistidos no schema <c>bible</c>.
  /// </summary>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Total de capítulos persistidos.</returns>
  Task<int> CountChaptersAsync(CancellationToken cancellationToken = default);
}
