using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Liturg.Web.Client.Services;
using Xunit;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes unitários para detecção, enfileiramento e persistência da celebração de conquistas.
/// </summary>
public sealed class AchievementCelebrationServiceTests
{
  /// <summary>
  /// Concluir o primeiro terço enfileira a conquista Primeiro Terço e dispara o evento Changed.
  /// </summary>
  [Fact]
  public async Task Enfileira_conquista_ao_concluir_primeiro_terco()
  {
    var completions = new InMemoryRosaryCompletionStore();
    var favorites = new InMemoryFavoritesStore();
    var celebrated = new InMemoryAchievementCelebrationStore();
    var clock = new FixedClock(new DateOnly(2026, 12, 7));
    var service = new AchievementCelebrationService(completions, favorites, celebrated, clock);

    var changedCount = 0;
    service.Changed += () => changedCount++;

    var before = await service.CaptureUnlockedSnapshotAsync();
    await completions.AddAsync(new LocalRosaryCompletion(
      Guid.NewGuid(),
      "SANTO_TERCO",
      "GOZOSOS",
      new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero)));

    await service.CheckForNewAchievementsAsync(before);

    Assert.NotNull(service.Current);
    Assert.Equal("primeiro-terco", service.Current!.Id);
    Assert.Equal("Primeiro Terço", service.Current.Title);
    Assert.Equal(1, service.CurrentIndex);
    Assert.Equal(1, service.TotalInBatch);
    Assert.Equal(1, changedCount);
    Assert.Contains("primeiro-terco", celebrated.CelebratedIds);
  }

  /// <summary>
  /// Quando uma ação desbloqueia múltiplas conquistas simultaneamente, exibe-as em fila FIFO.
  /// </summary>
  [Fact]
  public async Task Enfileira_multiplas_conquistas_simultaneas_e_avanca_ao_dispensar()
  {
    var completions = new InMemoryRosaryCompletionStore();
    var favorites = new InMemoryFavoritesStore();
    var celebrated = new InMemoryAchievementCelebrationStore();
    var clock = new FixedClock(new DateOnly(2026, 12, 7));

    var baseInstant = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    // 6 terços já concluídos (3 mistérios diferentes + 1 outra devoção)
    await completions.AddAsync(new LocalRosaryCompletion(Guid.NewGuid(), "SANTO_TERCO", "GOZOSOS", baseInstant));
    await completions.AddAsync(new LocalRosaryCompletion(Guid.NewGuid(), "SANTO_TERCO", "DOLOROSOS", baseInstant.AddDays(1)));
    await completions.AddAsync(new LocalRosaryCompletion(Guid.NewGuid(), "SANTO_TERCO", "GLORIOSOS", baseInstant.AddDays(2)));
    await completions.AddAsync(new LocalRosaryCompletion(Guid.NewGuid(), "SANTO_TERCO", "GOZOSOS", baseInstant.AddDays(3)));
    await completions.AddAsync(new LocalRosaryCompletion(Guid.NewGuid(), "SANTO_TERCO", "DOLOROSOS", baseInstant.AddDays(4)));
    await completions.AddAsync(new LocalRosaryCompletion(Guid.NewGuid(), "DIVINA_MISERICORDIA", "GOZOSOS", baseInstant.AddDays(5)));

    var service = new AchievementCelebrationService(completions, favorites, celebrated, clock);
    var before = await service.CaptureUnlockedSnapshotAsync();

    // 7º terço com o 4º conjunto de mistérios (Luminosos) desbloqueia Constância no Terço e Ciclo dos Mistérios juntos.
    await completions.AddAsync(new LocalRosaryCompletion(Guid.NewGuid(), "SANTO_TERCO", "LUMINOSOS", baseInstant.AddDays(6)));
    await service.CheckForNewAchievementsAsync(before);

    Assert.Equal(2, service.TotalInBatch);
    Assert.Equal(1, service.CurrentIndex);
    Assert.Equal("constancia-terco", service.Current?.Id);

    service.DismissCurrent();

    Assert.Equal(2, service.TotalInBatch);
    Assert.Equal(2, service.CurrentIndex);
    Assert.Equal("ciclo-misterios", service.Current?.Id);

    service.DismissCurrent();

    Assert.Null(service.Current);
    Assert.Equal(0, service.CurrentIndex);
    Assert.Equal(0, service.TotalInBatch);
  }

  /// <summary>
  /// Desfavoritar e favoritar novamente a 3ª oração não repete o modal de Tesouro de Orações.
  /// </summary>
  [Fact]
  public async Task Nao_repete_conquista_ja_celebrada_ao_desfavoritar_e_refavoritar()
  {
    var completions = new InMemoryRosaryCompletionStore();
    var favorites = new InMemoryFavoritesStore();
    var celebrated = new InMemoryAchievementCelebrationStore();
    var clock = new FixedClock(new DateOnly(2026, 12, 7));
    var service = new AchievementCelebrationService(completions, favorites, celebrated, clock);

    await favorites.ToggleAsync("ave-maria");
    await favorites.ToggleAsync("pai-nosso");

    var beforeThird = await service.CaptureUnlockedSnapshotAsync();
    await favorites.ToggleAsync("salve-rainha");
    await service.CheckForNewAchievementsAsync(beforeThird);

    Assert.Equal("tesouro-oracoes", service.Current?.Id);
    service.DismissCurrent();
    Assert.Null(service.Current);

    // Remove e adiciona novamente o 3º favorito.
    await favorites.ToggleAsync("salve-rainha");
    var beforeReAdd = await service.CaptureUnlockedSnapshotAsync();
    await favorites.ToggleAsync("credo");
    await service.CheckForNewAchievementsAsync(beforeReAdd);

    Assert.Null(service.Current);
  }

  /// <summary>
  /// ClearAll encerra imediatamente toda a fila pendente.
  /// </summary>
  [Fact]
  public async Task ClearAll_limpa_fila_inteira()
  {
    var completions = new InMemoryRosaryCompletionStore();
    var favorites = new InMemoryFavoritesStore();
    var celebrated = new InMemoryAchievementCelebrationStore();
    var clock = new FixedClock(new DateOnly(2026, 12, 7));
    var service = new AchievementCelebrationService(completions, favorites, celebrated, clock);

    var before = await service.CaptureUnlockedSnapshotAsync();
    await completions.AddAsync(new LocalRosaryCompletion(Guid.NewGuid(), "SANTO_TERCO", "GOZOSOS", DateTimeOffset.UtcNow));
    await service.CheckForNewAchievementsAsync(before);

    Assert.NotNull(service.Current);
    service.ClearAll();

    Assert.Null(service.Current);
    Assert.Equal(0, service.CurrentIndex);
    Assert.Equal(0, service.TotalInBatch);
  }

  /// <summary>
  /// WebAchievementCelebrationStore persiste e recarrega IDs celebrados no localStorage.
  /// </summary>
  [Fact]
  public async Task Web_store_persiste_e_recarrega_ids_celebrados()
  {
    var js = new FakeLiturgStorageJsRuntime();
    var store = new WebAchievementCelebrationStore(js);

    await store.LoadAsync();
    Assert.Empty(store.CelebratedIds);

    await store.MarkCelebratedAsync(["primeiro-terco", "tesouro-oracoes"]);
    Assert.Equal(2, store.CelebratedIds.Count);

    var reloaded = new WebAchievementCelebrationStore(js);
    await reloaded.LoadAsync();
    Assert.Contains("primeiro-terco", reloaded.CelebratedIds);
    Assert.Contains("tesouro-oracoes", reloaded.CelebratedIds);
  }

  private sealed class FixedClock(DateOnly today) : IClock
  {
    public DateOnly Today => today;
  }

  private sealed class InMemoryRosaryCompletionStore : IRosaryCompletionStore
  {
    private readonly List<LocalRosaryCompletion> _entries = [];

    public long Version => 0;

    public IReadOnlyList<LocalRosaryCompletion> Entries => _entries;

    public Task LoadAsync() => Task.CompletedTask;

    public Task AddAsync(LocalRosaryCompletion entry)
    {
      _entries.Add(entry);
      return Task.CompletedTask;
    }

    public Task MergeRemoteAsync(long version, IReadOnlyList<LocalRosaryCompletion> remoteEntries) => Task.CompletedTask;
  }

  private sealed class InMemoryFavoritesStore : IFavoritesStore
  {
    private readonly List<string> _ids = [];
    private DateOnly? _milestoneDate;

    public long Version => 0;

    public IReadOnlyList<string> PrayerIds => _ids;

    public DateOnly? MilestoneReachedDate => _milestoneDate;

    public Task LoadAsync() => Task.CompletedTask;

    public bool IsFavorite(string prayerId) => _ids.Contains(prayerId, StringComparer.Ordinal);

    public Task ToggleAsync(string prayerId)
    {
      if (_ids.Contains(prayerId, StringComparer.Ordinal))
      {
        _ids.Remove(prayerId);
      }
      else
      {
        _ids.Add(prayerId);
      }

      if (_ids.Count >= 3 && _milestoneDate is null)
      {
        _milestoneDate = new DateOnly(2026, 12, 7);
      }

      return Task.CompletedTask;
    }

    public Task ApplyRemoteAsync(long version, IReadOnlyList<string> prayerIds) => Task.CompletedTask;

    public Task SetVersionAsync(long version) => Task.CompletedTask;
  }

  private sealed class InMemoryAchievementCelebrationStore : IAchievementCelebrationStore
  {
    private readonly HashSet<string> _ids = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlySet<string> CelebratedIds => _ids;

    public Task LoadAsync() => Task.CompletedTask;

    public Task MarkCelebratedAsync(IEnumerable<string> achievementIds)
    {
      foreach (var id in achievementIds)
      {
        if (!string.IsNullOrWhiteSpace(id))
        {
          _ids.Add(id);
        }
      }

      return Task.CompletedTask;
    }
  }
}
