using Liturg.SharedKernel;
using Liturg.SharedKernel.Bible;

namespace Liturg.Modules.Bible.Domain;

/// <summary>
/// Representação de domínio de um livro canônico da Bíblia Católica ingerido no módulo <c>Bible</c>.
/// </summary>
/// <param name="Order">Ordem canônica do livro no cânon católico (1 a 73).</param>
/// <param name="Abbreviation">Abreviação canônica CNBB (ex.: <c>Gn</c>, <c>Jo</c>, <c>2Mc</c>).</param>
/// <param name="CanonicalName">Nome oficial em Português do Brasil (ex.: <c>Gênesis</c>).</param>
/// <param name="Testament">Testamento ao qual o livro pertence (Antigo ou Novo Testamento).</param>
/// <param name="IsDeuterocanonical">Indica se o livro pertence ao conjunto deuterocanônico do Antigo Testamento.</param>
/// <param name="ChapterCount">Quantidade total de capítulos do livro.</param>
/// <param name="VerseCount">Quantidade total de versículos do livro.</param>
public sealed record BibleBook(
  int Order,
  string Abbreviation,
  string CanonicalName,
  Testament Testament,
  bool IsDeuterocanonical,
  int ChapterCount,
  int VerseCount)
{
  /// <summary>
  /// Cria uma instância validada de <see cref="BibleBook"/> respeitando os limites do cânon católico.
  /// </summary>
  /// <param name="order">Ordem canônica do livro (1 a 73).</param>
  /// <param name="abbreviation">Abreviação canônica CNBB.</param>
  /// <param name="canonicalName">Nome oficial em Português do Brasil.</param>
  /// <param name="testament">Testamento bíblico.</param>
  /// <param name="isDeuterocanonical">Indica se o livro é deuterocanônico.</param>
  /// <param name="chapterCount">Total de capítulos do livro (positivo).</param>
  /// <param name="verseCount">Total de versículos do livro (positivo).</param>
  /// <returns><see cref="Result{T}"/> com o livro validado ou falha de validação.</returns>
  public static Result<BibleBook> Create(
    int order,
    string abbreviation,
    string canonicalName,
    Testament testament,
    bool isDeuterocanonical,
    int chapterCount,
    int verseCount)
  {
    if (order is < 1 or > BibleModule.ExpectedBookCount ||
      string.IsNullOrWhiteSpace(abbreviation) ||
      string.IsNullOrWhiteSpace(canonicalName) ||
      chapterCount <= 0 ||
      verseCount <= 0)
    {
      return Result.Failure<BibleBook>(BibleErrors.InvalidBookStructure);
    }

    return Result.Success(
      new BibleBook(
        order,
        abbreviation.Trim(),
        canonicalName.Trim(),
        testament,
        isDeuterocanonical,
        chapterCount,
        verseCount));
  }
}
