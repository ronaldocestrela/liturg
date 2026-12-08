using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Domain.Knowledge;

/// <summary>
/// Repositório de escrita e manutenção idempotente da base de conhecimento no schema <c>assistant</c>.
/// </summary>
public interface IKnowledgeChunkRepository
{
  /// <summary>
  /// Obtém o mapa de chaves e hashes já indexados para uma combinação de fonte, versão do corpus e modelo de embedding.
  /// </summary>
  /// <param name="sourceType">Origem doutrinária (Bíblia ou CIC).</param>
  /// <param name="corpusVersion">Versão do corpus.</param>
  /// <param name="embeddingModel">Modelo de embedding atualmente ativo.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Dicionário mapeando <c>ChunkKey</c> para <c>ContentHash</c>.</returns>
  Task<IReadOnlyDictionary<string, string>> GetExistingHashesAsync(
    KnowledgeSourceType sourceType,
    string corpusVersion,
    string embeddingModel,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Insere ou atualiza um lote de trechos vetorizados de forma idempotente.
  /// </summary>
  /// <param name="chunks">Trechos validados com seus respectivos vetores de embedding.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a quantidade de registros gravados ou erro de persistência.</returns>
  Task<Result<int>> UpsertBatchAsync(
    IReadOnlyList<KnowledgeChunk> chunks,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Remove trechos obsoletos pertencentes à mesma fonte e versão de corpus que não estão mais no conjunto ativo.
  /// </summary>
  /// <param name="sourceType">Origem doutrinária.</param>
  /// <param name="corpusVersion">Versão do corpus.</param>
  /// <param name="activeChunkKeys">Chaves válidas após a nova ingestão.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a quantidade de registros removidos.</returns>
  Task<Result<int>> DeleteObsoleteAsync(
    KnowledgeSourceType sourceType,
    string corpusVersion,
    IReadOnlyCollection<string> activeChunkKeys,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Conta quantos trechos estão atualmente indexados na base de conhecimento.
  /// </summary>
  /// <param name="sourceType">Filtro opcional por origem doutrinária.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Total de trechos persistidos.</returns>
  Task<int> CountAsync(
    KnowledgeSourceType? sourceType = null,
    CancellationToken cancellationToken = default);
}
