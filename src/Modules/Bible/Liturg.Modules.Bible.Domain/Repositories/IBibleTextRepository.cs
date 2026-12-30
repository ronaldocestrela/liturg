namespace Liturg.Modules.Bible.Domain;

/// <summary>
/// Repositório de leitura dos livros e capítulos canônicos da Bíblia Católica persistidos no schema <c>bible</c>.
/// </summary>
public interface IBibleTextRepository
{
  /// <summary>
  /// Obtém todos os livros da Bíblia Católica em ordem canônica (1 a 73).
  /// </summary>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Lista ordenada dos livros canônicos.</returns>
  Task<IReadOnlyList<BibleBook>> GetAllBooksAsync(CancellationToken cancellationToken = default);

  /// <summary>
  /// Obtém um livro canônico pela sua ordem no cânon católico (1 a 73).
  /// </summary>
  /// <param name="bookOrder">Ordem canônica do livro.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>O livro correspondente ou <c>null</c> quando não encontrado.</returns>
  Task<BibleBook?> GetBookByOrderAsync(int bookOrder, CancellationToken cancellationToken = default);

  /// <summary>
  /// Obtém um livro canônico pela sua abreviação CNBB (ex.: <c>Gn</c>, <c>Jo</c>, <c>2Mc</c>).
  /// </summary>
  /// <param name="abbreviation">Abreviação canônica do livro.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>O livro correspondente ou <c>null</c> quando não encontrado.</returns>
  Task<BibleBook?> GetBookByAbbreviationAsync(string abbreviation, CancellationToken cancellationToken = default);

  /// <summary>
  /// Obtém um capítulo bíblico completo (com versículos) pelo seu índice canônico global (1 a 1.301).
  /// </summary>
  /// <param name="canonicalIndex">Índice sequencial canônico global do capítulo.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>O capítulo encontrado ou <c>null</c> quando inexistente.</returns>
  Task<BibleChapter?> GetChapterByCanonicalIndexAsync(int canonicalIndex, CancellationToken cancellationToken = default);

  /// <summary>
  /// Obtém um capítulo bíblico completo pela ordem canônica do livro e número do capítulo.
  /// </summary>
  /// <param name="bookOrder">Ordem canônica do livro (1 a 73).</param>
  /// <param name="chapterNumber">Número do capítulo dentro do livro.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>O capítulo encontrado ou <c>null</c> quando inexistente.</returns>
  Task<BibleChapter?> GetChapterAsync(int bookOrder, int chapterNumber, CancellationToken cancellationToken = default);

  /// <summary>
  /// Obtém um capítulo bíblico completo pela abreviação canônica do livro e número do capítulo.
  /// </summary>
  /// <param name="bookAbbreviation">Abreviação canônica CNBB do livro.</param>
  /// <param name="chapterNumber">Número do capítulo dentro do livro.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>O capítulo encontrado ou <c>null</c> quando inexistente.</returns>
  Task<BibleChapter?> GetChapterByAbbreviationAsync(
    string bookAbbreviation,
    int chapterNumber,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Obtém em lote múltiplos capítulos bíblicos pelos seus índices canônicos, preservando a ordem canônica.
  /// </summary>
  /// <param name="canonicalIndices">Coleção de índices canônicos desejados.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Lista ordenada dos capítulos encontrados.</returns>
  Task<IReadOnlyList<BibleChapter>> GetChaptersByCanonicalIndicesAsync(
    IReadOnlyCollection<int> canonicalIndices,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Obtém os pesos (contagem de versículos) de todos os capítulos em ordem canônica para cálculo de cronogramas.
  /// </summary>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Lista ordenada de <see cref="BibleChapterWeight"/>.</returns>
  Task<IReadOnlyList<BibleChapterWeight>> GetAllChapterWeightsAsync(CancellationToken cancellationToken = default);

  /// <summary>
  /// Obtém o catálogo leve (sem versículos) de todos os capítulos canônicos em ordem crescente de índice global.
  /// </summary>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Lista ordenada de <see cref="BibleChapterCatalogEntry"/>.</returns>
  Task<IReadOnlyList<BibleChapterCatalogEntry>> GetChapterCatalogAsync(CancellationToken cancellationToken = default);
}
