using System.Text;
using System.Text.Json;
using Liturg.Modules.Bible.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Application.Ingestion;

/// <summary>
/// Documento JSON de entrada compatível com <c>docs/data_fonts/biblia-catolica.json</c> para ingestão no módulo <c>Bible</c>.
/// </summary>
/// <param name="CorpusVersion">Identificador de versão do corpus (ex.: <c>biblia-salve-rainha-v1</c>).</param>
/// <param name="TranslationName">Nome oficial da tradução bíblica católica.</param>
/// <param name="LicenseReference">Referência documental opcional da licença de uso.</param>
/// <param name="Books">Livros presentes no documento JSON.</param>
public sealed record BibleCorpusDocument(
  string CorpusVersion,
  string TranslationName,
  string? LicenseReference,
  IReadOnlyList<BibleBookDocument> Books);

/// <summary>
/// Registro JSON de um livro bíblico com sua coleção de capítulos.
/// </summary>
/// <param name="Abbreviation">Abreviação ou nome do livro (ex.: <c>Gn</c>, <c>Jo</c>, <c>2Mc</c>).</param>
/// <param name="Chapters">Capítulos do livro.</param>
public sealed record BibleBookDocument(
  string Abbreviation,
  IReadOnlyList<BibleChapterDocument> Chapters);

/// <summary>
/// Registro JSON de um capítulo bíblico com sua coleção de versículos.
/// </summary>
/// <param name="Number">Número do capítulo dentro do livro.</param>
/// <param name="Verses">Versículos pertencentes ao capítulo.</param>
public sealed record BibleChapterDocument(
  int Number,
  IReadOnlyList<BibleVerseDocument> Verses);

/// <summary>
/// Registro JSON de um versículo bíblico.
/// </summary>
/// <param name="Number">Número do versículo dentro do capítulo.</param>
/// <param name="Text">Texto integral do versículo.</param>
public sealed record BibleVerseDocument(int Number, string Text);

/// <summary>
/// Utilitário de deserialização JSON para o corpus bíblico com tolerância explícita a UTF-8 BOM.
/// </summary>
public static class BibleCorpusJsonSerializer
{
  private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

  /// <summary>
  /// Opções padronizadas de deserialização JSON (case-insensitive para suportar campos camelCase e PascalCase).
  /// </summary>
  public static JsonSerializerOptions DefaultOptions { get; } = new()
  {
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true
  };

  /// <summary>
  /// Deserializa um buffer UTF-8 (com ou sem BOM) em <see cref="BibleCorpusDocument"/> retornando <see cref="Result{T}"/>.
  /// </summary>
  /// <param name="utf8Json">Conteúdo bruto em UTF-8.</param>
  /// <returns><see cref="Result{T}"/> com o documento deserializado ou erro de validação.</returns>
  public static Result<BibleCorpusDocument> Deserialize(ReadOnlySpan<byte> utf8Json)
  {
    if (utf8Json.IsEmpty)
    {
      return Result.Failure<BibleCorpusDocument>(BibleErrors.EmptyCorpus);
    }

    var payload = utf8Json.StartsWith(Utf8Bom) ? utf8Json[Utf8Bom.Length..] : utf8Json;

    try
    {
      var document = JsonSerializer.Deserialize<BibleCorpusDocument>(payload, DefaultOptions);
      return document is null
        ? Result.Failure<BibleCorpusDocument>(BibleErrors.EmptyCorpus)
        : Result.Success(document);
    }
    catch (JsonException)
    {
      return Result.Failure<BibleCorpusDocument>(BibleErrors.InvalidJsonPayload);
    }
  }

  /// <summary>
  /// Deserializa uma string JSON (com ou sem caractere BOM <c>\uFEFF</c> inicial) em <see cref="BibleCorpusDocument"/>.
  /// </summary>
  /// <param name="json">Texto JSON do corpus bíblico.</param>
  /// <returns><see cref="Result{T}"/> com o documento deserializado ou erro de validação.</returns>
  public static Result<BibleCorpusDocument> Deserialize(string? json)
  {
    if (string.IsNullOrWhiteSpace(json))
    {
      return Result.Failure<BibleCorpusDocument>(BibleErrors.EmptyCorpus);
    }

    var normalized = json.Length > 0 && json[0] == '\uFEFF' ? json[1..] : json;

    try
    {
      var document = JsonSerializer.Deserialize<BibleCorpusDocument>(normalized, DefaultOptions);
      return document is null
        ? Result.Failure<BibleCorpusDocument>(BibleErrors.EmptyCorpus)
        : Result.Success(document);
    }
    catch (JsonException)
    {
      return Result.Failure<BibleCorpusDocument>(BibleErrors.InvalidJsonPayload);
    }
  }

  /// <summary>
  /// Deserializa assincronamente um stream UTF-8 (com ou sem BOM) em <see cref="BibleCorpusDocument"/>.
  /// </summary>
  /// <param name="utf8Stream">Stream de leitura do arquivo JSON.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com o documento deserializado ou erro de validação.</returns>
  public static async Task<Result<BibleCorpusDocument>> DeserializeAsync(
    Stream utf8Stream,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(utf8Stream);

    using var reader = new StreamReader(
      utf8Stream,
      Encoding.UTF8,
      detectEncodingFromByteOrderMarks: true,
      leaveOpen: true);

    var text = await reader.ReadToEndAsync(cancellationToken);
    return Deserialize(text);
  }
}
