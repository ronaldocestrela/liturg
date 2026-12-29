using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Domain;

/// <summary>
/// Catálogo centralizado de erros previsíveis do domínio e da ingestão do módulo <c>Bible</c>.
/// </summary>
public static class BibleErrors
{
  /// <summary>
  /// Versão do corpus bíblico ausente ou em branco.
  /// </summary>
  public static readonly Error InvalidCorpusVersion = new(
    "Bible.InvalidCorpusVersion",
    "A versão do corpus bíblico deve ser informada.",
    ErrorType.Validation);

  /// <summary>
  /// Nome da tradução bíblica ausente ou em branco.
  /// </summary>
  public static readonly Error InvalidTranslationName = new(
    "Bible.InvalidTranslationName",
    "O nome da tradução bíblica deve ser informado.",
    ErrorType.Validation);

  /// <summary>
  /// Documento do corpus bíblico ausente ou sem livros.
  /// </summary>
  public static readonly Error EmptyCorpus = new(
    "Bible.EmptyCorpus",
    "O documento do corpus bíblico não pode estar vazio.",
    ErrorType.Validation);

  /// <summary>
  /// Livro informado não pertence ao cânon católico de 73 livros.
  /// </summary>
  public static readonly Error UnknownBook = new(
    "Bible.UnknownBook",
    "Foi encontrado um livro que não pertence ao cânon católico de 73 livros.",
    ErrorType.Validation);

  /// <summary>
  /// Livro canônico duplicado no documento de ingestão.
  /// </summary>
  public static readonly Error DuplicateBook = new(
    "Bible.DuplicateBook",
    "O documento do corpus bíblico contém livros canônicos duplicados.",
    ErrorType.Validation);

  /// <summary>
  /// O corpus não contém todos os 73 livros do cânon católico.
  /// </summary>
  public static readonly Error IncompleteCanon = new(
    "Bible.IncompleteCanon",
    "O corpus bíblico deve conter exatamente os 73 livros do cânon católico.",
    ErrorType.Validation);

  /// <summary>
  /// Metadados ou estrutura de um livro bíblico inválidos.
  /// </summary>
  public static readonly Error InvalidBookStructure = new(
    "Bible.InvalidBookStructure",
    "Os metadados ou a estrutura de capítulos do livro bíblico são inválidos.",
    ErrorType.Validation);

  /// <summary>
  /// Estrutura de capítulo bíblico inválida (número não positivo, duplicado ou sem versículos).
  /// </summary>
  public static readonly Error InvalidChapterStructure = new(
    "Bible.InvalidChapterStructure",
    "A estrutura de capítulos bíblicos é inválida ou contém capítulos vazios ou duplicados.",
    ErrorType.Validation);

  /// <summary>
  /// Estrutura de versículo bíblico inválida (número não positivo, duplicado ou texto vazio).
  /// </summary>
  public static readonly Error InvalidVerseStructure = new(
    "Bible.InvalidVerseStructure",
    "A estrutura de versículos bíblicos é inválida ou contém textos vazios ou números duplicados.",
    ErrorType.Validation);

  /// <summary>
  /// Quantidade total de capítulos diferente dos 1.301 capítulos esperados.
  /// </summary>
  public static readonly Error UnexpectedChapterCount = new(
    "Bible.UnexpectedChapterCount",
    "O corpus bíblico deve conter exatamente 1.301 capítulos.",
    ErrorType.Validation);

  /// <summary>
  /// Quantidade total de versículos diferente dos 34.746 versículos esperados.
  /// </summary>
  public static readonly Error UnexpectedVerseCount = new(
    "Bible.UnexpectedVerseCount",
    "O corpus bíblico deve conter exatamente 34.746 versículos.",
    ErrorType.Validation);

  /// <summary>
  /// Quantidade de dias informada ao agendador é menor que 1.
  /// </summary>
  public static readonly Error InvalidScheduleDays = new(
    "Bible.InvalidScheduleDays",
    "A quantidade de dias disponíveis para o plano de leitura deve ser maior ou igual a 1.",
    ErrorType.Validation);

  /// <summary>
  /// Lista de capítulos informada ao agendador está ausente ou vazia.
  /// </summary>
  public static readonly Error EmptyScheduleChapters = new(
    "Bible.EmptyScheduleChapters",
    "É necessário informar ao menos um capítulo para calcular o plano de leitura.",
    ErrorType.Validation);

  /// <summary>
  /// Capítulo com índice canônico ou contagem de versículos menor ou igual a zero.
  /// </summary>
  public static readonly Error InvalidChapterVerseCount = new(
    "Bible.InvalidChapterVerseCount",
    "Cada capítulo informado ao plano deve possuir índice canônico e contagem de versículos positivos.",
    ErrorType.Validation);

  /// <summary>
  /// Carga JSON do corpus bíblico malformada ou ilegível.
  /// </summary>
  public static readonly Error InvalidJsonPayload = new(
    "Bible.InvalidJsonPayload",
    "Não foi possível interpretar o arquivo JSON do corpus bíblico.",
    ErrorType.Validation);

  /// <summary>
  /// Capítulo bíblico solicitado não foi encontrado.
  /// </summary>
  public static readonly Error ChapterNotFound = new(
    "Bible.ChapterNotFound",
    "O capítulo bíblico solicitado não foi encontrado.",
    ErrorType.NotFound);

  /// <summary>
  /// Livro bíblico solicitado não foi encontrado.
  /// </summary>
  public static readonly Error BookNotFound = new(
    "Bible.BookNotFound",
    "O livro bíblico solicitado não foi encontrado.",
    ErrorType.NotFound);
}
