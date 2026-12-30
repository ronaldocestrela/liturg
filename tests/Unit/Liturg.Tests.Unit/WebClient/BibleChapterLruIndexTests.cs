using Liturg.Client.Shared.Services;
using Xunit;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes unitários para a política LRU de capítulos bíblicos em cache local (<see cref="BibleChapterLruIndex"/>).
/// </summary>
public sealed class BibleChapterLruIndexTests
{
  /// <summary>
  /// Ao exceder o limite máximo, evicta exatamente os capítulos menos recentemente acessados.
  /// </summary>
  [Fact]
  public void Touch_evicta_capitulos_mais_antigos_ao_ultrapassar_limite()
  {
    IReadOnlyList<int> order = [1, 2, 3];

    var (updated, evicted) = BibleChapterLruIndex.Touch(order, canonicalIndex: 4, maxEntries: 3);

    Assert.Equal([2, 3, 4], updated);
    Assert.Equal([1], evicted);
  }

  /// <summary>
  /// Reacessar um capítulo já presente move-o para o fim da fila sem duplicar ou evictar entradas.
  /// </summary>
  [Fact]
  public void Touch_reacesso_atualiza_recencia_sem_duplicar()
  {
    IReadOnlyList<int> order = [10, 20, 30];

    var (updated, evicted) = BibleChapterLruIndex.Touch(order, canonicalIndex: 10, maxEntries: 3);

    Assert.Equal([20, 30, 10], updated);
    Assert.Empty(evicted);
  }

  /// <summary>
  /// EvictOldest remove os N índices mais antigos para liberar cota em caso de QuotaExceededError.
  /// </summary>
  [Fact]
  public void EvictOldest_remove_quantidade_solicitada_do_inicio()
  {
    IReadOnlyList<int> order = [1, 2, 3, 4, 5];

    var (remaining, evicted) = BibleChapterLruIndex.EvictOldest(order, count: 2);

    Assert.Equal([3, 4, 5], remaining);
    Assert.Equal([1, 2], evicted);
  }
}
