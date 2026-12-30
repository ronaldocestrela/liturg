using Liturg.SharedKernel;

namespace Liturg.Modules.Bible.Domain;

/// <summary>
/// Repositório de domínio para persistência e consulta dos ciclos do Desafio da Bíblia em 1 Ano (schema <c>bible</c>).
/// </summary>
public interface IBibleChallengeRepository
{
  /// <summary>
  /// Obtém o ciclo ativo completo (com dias do cronograma e capítulos concluídos) de um usuário autenticado.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>O ciclo ativo ou <c>null</c> quando o usuário não possui ciclo ativo.</returns>
  Task<BibleChallengeCycle?> GetActiveCycleByUserIdAsync(
    Guid userId,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Lista o resumo de todos os ciclos pertencentes ao usuário autenticado, ordenados do mais recente ao mais antigo.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Lista ordenada de resumos de ciclos sem carregar cronogramas completos.</returns>
  Task<IReadOnlyList<BibleChallengeCycleSummary>> ListCyclesByUserIdAsync(
    Guid userId,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Carrega todos os ciclos do usuário (ativos, concluídos e arquivados) com seus dias e conclusões
  /// para cálculo de métricas acumuladas de conquistas.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Lista de ciclos reidratados ordenados do mais recente ao mais antigo.</returns>
  Task<IReadOnlyList<BibleChallengeCycle>> ListCyclesWithDetailsByUserIdAsync(
    Guid userId,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Persiste um novo ciclo do desafio e todos os dias iniciais do seu cronograma em operação atômica.
  /// </summary>
  /// <param name="cycle">Agregado do novo ciclo ativo.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result"/> indicando sucesso ou conflito caso já exista ciclo ativo simultâneo.</returns>
  Task<Result> AddCycleAsync(
    BibleChallengeCycle cycle,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Persiste as alterações de um ciclo existente (metadados, conclusões de capítulos e nova versão do cronograma)
  /// com controle de concorrência otimista.
  /// </summary>
  /// <param name="cycle">Agregado atualizado do ciclo.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result"/> indicando sucesso ou falha previsível (ex.: <c>BibleChallenge.ConcurrencyConflict</c>).</returns>
  Task<Result> SaveCycleAsync(
    BibleChallengeCycle cycle,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Arquiva o ciclo ativo anterior (quando informado) e persiste um novo ciclo ativo em uma única transação atômica,
  /// respeitando a restrição de unicidade de 1 ciclo ativo por usuário.
  /// </summary>
  /// <param name="activeCycleToArchive">Ciclo ativo já marcado como <see cref="BibleChallengeStatus.Archived"/>, ou <c>null</c> quando não havia ciclo ativo.</param>
  /// <param name="newCycle">Novo ciclo ativo a inserir.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result"/> indicando sucesso ou erro previsível de conflito/concorrência.</returns>
  Task<Result> ArchiveAndStartNewCycleAsync(
    BibleChallengeCycle? activeCycleToArchive,
    BibleChallengeCycle newCycle,
    CancellationToken cancellationToken = default);
}
