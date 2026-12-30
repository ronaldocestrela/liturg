using Liturg.Client.Shared.ApiContracts;

namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Abstração de cache local inteligente (LRU) para capítulos da Bíblia Católica nos clientes Web/PWA e Mobile.
/// </summary>
public interface IBibleChapterCacheStore
{
  /// <summary>
  /// Capacidade máxima de capítulos mantidos simultaneamente no cache local desta plataforma.
  /// </summary>
  int MaxCachedChapters { get; }

  /// <summary>
  /// Quantidade de dias futuros pré-carregados em segundo plano ao abrir a leitura do dia.
  /// </summary>
  int PreloadDaysAhead { get; }

  /// <summary>
  /// Tenta recuperar um capítulo já armazenado localmente pelo seu índice canônico global (1 a 1.301).
  /// </summary>
  /// <param name="canonicalIndex">Índice canônico global do capítulo.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>O capítulo em cache ou <c>null</c> quando não armazenado.</returns>
  Task<BibleChapterTextJson?> TryGetAsync(int canonicalIndex, CancellationToken ct = default);

  /// <summary>
  /// Persiste ou atualiza um capítulo no cache local aplicando evicção LRU quando necessário.
  /// </summary>
  /// <param name="chapter">Texto integral e metadados do capítulo.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task SaveAsync(BibleChapterTextJson chapter, CancellationToken ct = default);

  /// <summary>
  /// Persiste em lote vários capítulos no cache local aplicando evicção LRU.
  /// </summary>
  /// <param name="chapters">Capítulos a armazenar.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task SaveManyAsync(IEnumerable<BibleChapterTextJson> chapters, CancellationToken ct = default);

  /// <summary>
  /// Verifica se o capítulo já existe no cache local sem alterar sua recência.
  /// </summary>
  /// <param name="canonicalIndex">Índice canônico global do capítulo.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns><c>true</c> quando o capítulo está em cache.</returns>
  Task<bool> ContainsAsync(int canonicalIndex, CancellationToken ct = default);
}
