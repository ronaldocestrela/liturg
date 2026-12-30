namespace Liturg.Modules.Bible.Domain;

/// <summary>
/// Estado do ciclo de vida de um <see cref="BibleChallengeCycle"/> (ADR-0053).
/// </summary>
public enum BibleChallengeStatus
{
  /// <summary>
  /// Ciclo em andamento; apenas um ciclo ativo é permitido por usuário autenticado.
  /// </summary>
  Active = 1,

  /// <summary>
  /// Ciclo concluído automaticamente ao atingir todos os 1.301 capítulos canônicos.
  /// </summary>
  Completed = 2,

  /// <summary>
  /// Ciclo arquivado no histórico ao reiniciar o desafio antes da conclusão integral.
  /// </summary>
  Archived = 3
}

/// <summary>
/// Classificação do ritmo de leitura do usuário em relação ao cronograma atual do desafio.
/// </summary>
public enum BibleChallengePaceStatus
{
  /// <summary>
  /// O usuário está em dia com as leituras previstas até a data de referência.
  /// </summary>
  EmDia = 1,

  /// <summary>
  /// O usuário já concluiu leituras de dias futuros mantendo todos os dias anteriores em dia.
  /// </summary>
  Adiantado = 2,

  /// <summary>
  /// Existem dias anteriores à data de referência com capítulos ainda não concluídos, dentro do prazo final.
  /// </summary>
  Atrasado = 3,

  /// <summary>
  /// A data de referência ultrapassou a data final prevista do ciclo e ainda há capítulos pendentes.
  /// </summary>
  PrazoVencido = 4
}
