namespace Liturg.Client.Shared.Services;

/// <summary>
/// Gerenciador puro de política LRU (<i>Least Recently Used</i>) para índices canônicos de capítulos bíblicos em cache.
/// </summary>
/// <remarks>
/// Mantém os índices ordenados do menos recente (início da lista) para o mais recente (fim da lista),
/// permitindo evicção determinística para respeitar a cota do <c>localStorage</c> no Web/PWA.
/// </remarks>
public static class BibleChapterLruIndex
{
  /// <summary>
  /// Registra o acesso ou gravação de um capítulo, movendo-o para o fim da fila e evictando os mais antigos acima do limite.
  /// </summary>
  /// <param name="existingOrder">Ordem atual de índices canônicos (menos recente primeiro).</param>
  /// <param name="canonicalIndex">Índice canônico acessado ou gravado.</param>
  /// <param name="maxEntries">Capacidade máxima permitida no cache.</param>
  /// <returns>Nova lista ordenada e lista de índices que devem ser removidos do armazenamento.</returns>
  public static (IReadOnlyList<int> UpdatedOrder, IReadOnlyList<int> EvictedIndices) Touch(
    IReadOnlyList<int> existingOrder,
    int canonicalIndex,
    int maxEntries)
  {
    ArgumentNullException.ThrowIfNull(existingOrder);
    if (maxEntries < 1)
    {
      throw new ArgumentOutOfRangeException(nameof(maxEntries), "A capacidade máxima deve ser pelo menos 1.");
    }

    var order = new List<int>(existingOrder.Count + 1);
    foreach (var item in existingOrder)
    {
      if (item != canonicalIndex && !order.Contains(item))
      {
        order.Add(item);
      }
    }

    order.Add(canonicalIndex);

    var evicted = new List<int>();
    while (order.Count > maxEntries)
    {
      evicted.Add(order[0]);
      order.RemoveAt(0);
    }

    return (order, evicted);
  }

  /// <summary>
  /// Remove explicitamente até <paramref name="count"/> capítulos mais antigos para liberar espaço em caso de erro de cota.
  /// </summary>
  /// <param name="existingOrder">Ordem atual de índices canônicos.</param>
  /// <param name="count">Quantidade máxima de entradas mais antigas a evictar.</param>
  /// <returns>Nova lista ordenada e índices removidos.</returns>
  public static (IReadOnlyList<int> UpdatedOrder, IReadOnlyList<int> EvictedIndices) EvictOldest(
    IReadOnlyList<int> existingOrder,
    int count)
  {
    ArgumentNullException.ThrowIfNull(existingOrder);
    if (count <= 0 || existingOrder.Count == 0)
    {
      return (existingOrder.ToArray(), []);
    }

    var removeCount = Math.Min(count, existingOrder.Count);
    var evicted = existingOrder.Take(removeCount).ToArray();
    var remaining = existingOrder.Skip(removeCount).ToArray();
    return (remaining, evicted);
  }
}
