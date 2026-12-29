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

  /// <summary>
  /// Identificador de usuário inválido ou vazio para operação do desafio bíblico.
  /// </summary>
  public static readonly Error InvalidUserId = new(
    "BibleChallenge.InvalidUserId",
    "O identificador do usuário autenticado é obrigatório.",
    ErrorType.Validation);

  /// <summary>
  /// O usuário já possui um ciclo ativo do Desafio da Bíblia em 1 Ano.
  /// </summary>
  public static readonly Error ActiveCycleAlreadyExists = new(
    "BibleChallenge.ActiveCycleAlreadyExists",
    "Já existe um ciclo ativo do Desafio da Bíblia em 1 Ano para esta conta. Utilize o fluxo de reinício para arquivar o ciclo atual.",
    ErrorType.Conflict);

  /// <summary>
  /// O usuário não possui um ciclo ativo do Desafio da Bíblia em 1 Ano.
  /// </summary>
  public static readonly Error ActiveCycleNotFound = new(
    "BibleChallenge.ActiveCycleNotFound",
    "Não há um ciclo ativo do Desafio da Bíblia em 1 Ano para esta conta.",
    ErrorType.NotFound);

  /// <summary>
  /// A operação exige que o ciclo do desafio esteja no status ativo.
  /// </summary>
  public static readonly Error ChallengeNotActive = new(
    "BibleChallenge.NotActive",
    "Este ciclo do Desafio da Bíblia não está ativo e não pode ser alterado.",
    ErrorType.Conflict);

  /// <summary>
  /// Índice canônico de capítulo fora do intervalo oficial (1 a 1.301).
  /// </summary>
  public static readonly Error InvalidCanonicalChapterIndex = new(
    "BibleChallenge.InvalidCanonicalChapterIndex",
    "O índice canônico do capítulo deve estar entre 1 e 1.301.",
    ErrorType.Validation);

  /// <summary>
  /// Número do dia do cronograma menor ou igual a zero.
  /// </summary>
  public static readonly Error InvalidDayNumber = new(
    "BibleChallenge.InvalidDayNumber",
    "O número do dia do cronograma deve ser maior ou igual a 1.",
    ErrorType.Validation);

  /// <summary>
  /// Dia solicitado não existe no cronograma atual do ciclo.
  /// </summary>
  public static readonly Error ScheduleDayNotFound = new(
    "BibleChallenge.ScheduleDayNotFound",
    "O dia informado não foi encontrado no cronograma atual do desafio.",
    ErrorType.NotFound);

  /// <summary>
  /// O prazo original do desafio já venceu e exige uma nova data final para recálculo do ritmo.
  /// </summary>
  public static readonly Error DeadlineExpired = new(
    "BibleChallenge.DeadlineExpired",
    "O prazo original do desafio já venceu. Informe uma nova data final para recalcular o ritmo.",
    ErrorType.Validation);

  /// <summary>
  /// Nova data final informada para recálculo é anterior à data de referência.
  /// </summary>
  public static readonly Error InvalidTargetEndDate = new(
    "BibleChallenge.InvalidTargetEndDate",
    "A nova data final deve ser igual ou posterior à data de referência.",
    ErrorType.Validation);

  /// <summary>
  /// Não há capítulos pendentes para redistribuir no cronograma do ciclo.
  /// </summary>
  public static readonly Error NoRemainingChaptersToRecalculate = new(
    "BibleChallenge.NoRemainingChapters",
    "Todos os capítulos do ciclo já foram concluídos; não há capítulos pendentes para recalcular.",
    ErrorType.Conflict);

  /// <summary>
  /// O catálogo canônico de 1.301 capítulos ainda não foi ingerido no banco de dados.
  /// </summary>
  public static readonly Error BibleCatalogNotIngested = new(
    "BibleChallenge.CatalogNotIngested",
    "O texto canônico da Bíblia Católica (1.301 capítulos) ainda não está disponível para iniciar ou recalcular o desafio.",
    ErrorType.Conflict);

  /// <summary>
  /// Conflito de concorrência ao atualizar o ciclo do desafio bíblico.
  /// </summary>
  public static readonly Error ConcurrencyConflict = new(
    "BibleChallenge.ConcurrencyConflict",
    "O ciclo do desafio foi atualizado por outra requisição simultânea. Recarregue os dados e tente novamente.",
    ErrorType.Conflict);
}
