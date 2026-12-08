using System.Text.Json;
using System.Text.Json.Serialization;
using Liturg.Modules.Assistant.Domain.Knowledge;

namespace Liturg.Modules.Assistant.Application.Knowledge;

/// <summary>
/// Documento JSON canônico de entrada para ingestão do Catecismo da Igreja Católica (CIC §§ 1–2865).
/// </summary>
/// <param name="CorpusVersion">Identificador de versão do corpus (ex.: <c>cic-ptbr-v1</c>).</param>
/// <param name="TranslationName">Nome oficial da edição/tradução utilizada.</param>
/// <param name="LicenseReference">Referência documental da licença ou permissão de uso.</param>
/// <param name="Paragraphs">Lista de parágrafos numerados do Catecismo.</param>
public sealed record CatechismCorpusDocument(
  string CorpusVersion,
  string TranslationName,
  string LicenseReference,
  IReadOnlyList<CatechismParagraphDocument> Paragraphs)
{
  /// <summary>
  /// Converte os parágrafos do documento JSON para o contrato de entrada do chunker de domínio.
  /// </summary>
  /// <returns>Sequência de <see cref="CatechismParagraphInput"/>.</returns>
  public IReadOnlyList<CatechismParagraphInput> ToDomainInputs() =>
    Paragraphs
      .Select(p => new CatechismParagraphInput(
        p.ParagraphNumber,
        p.PartTitle,
        p.SectionTitle,
        p.ChapterTitle,
        p.ArticleTitle,
        p.Text))
      .ToArray();
}

/// <summary>
/// Registro JSON de um parágrafo individual do Catecismo da Igreja Católica.
/// </summary>
public sealed record CatechismParagraphDocument(
  int ParagraphNumber,
  string? PartTitle,
  string? SectionTitle,
  string? ChapterTitle,
  string? ArticleTitle,
  string Text);

/// <summary>
/// Documento JSON canônico de entrada para ingestão da Bíblia Católica Apostólica Romana (73 livros).
/// </summary>
/// <param name="CorpusVersion">Identificador de versão do corpus (ex.: <c>biblia-cnbb-v1</c>).</param>
/// <param name="TranslationName">Nome oficial da tradução bíblica católica.</param>
/// <param name="LicenseReference">Referência documental da licença ou permissão de uso.</param>
/// <param name="Books">Livros da Bíblia Católica com capítulos e versículos.</param>
public sealed record BibleCorpusDocument(
  string CorpusVersion,
  string TranslationName,
  string LicenseReference,
  IReadOnlyList<BibleBookDocument> Books)
{
  /// <summary>
  /// Converte os livros do documento JSON para o contrato de entrada do chunker de domínio.
  /// </summary>
  /// <returns>Sequência de <see cref="BibleBookInput"/>.</returns>
  public IReadOnlyList<BibleBookInput> ToDomainInputs() =>
    Books
      .Select(b => new BibleBookInput(
        b.Abbreviation,
        b.Chapters
          .Select(c => new BibleChapterInput(
            c.Number,
            c.Verses.Select(v => new BibleVerseInput(v.Number, v.Text)).ToArray()))
          .ToArray()))
      .ToArray();
}

/// <summary>
/// Registro JSON de um livro bíblico canônico.
/// </summary>
public sealed record BibleBookDocument(
  string Abbreviation,
  IReadOnlyList<BibleChapterDocument> Chapters);

/// <summary>
/// Registro JSON de um capítulo bíblico.
/// </summary>
public sealed record BibleChapterDocument(
  int Number,
  IReadOnlyList<BibleVerseDocument> Verses);

/// <summary>
/// Registro JSON de um versículo bíblico.
/// </summary>
public sealed record BibleVerseDocument(int Number, string Text);

/// <summary>
/// Opções padronizadas de serialização JSON para leitura de arquivos do corpus e datasets de avaliação.
/// </summary>
public static class CorpusJsonSerializer
{
  /// <summary>
  /// Opções compartilhadas (camelCase, case-insensitive, enums como string).
  /// </summary>
  public static JsonSerializerOptions DefaultOptions { get; } = new()
  {
    PropertyNameCaseInsensitive = true,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
  };
}
