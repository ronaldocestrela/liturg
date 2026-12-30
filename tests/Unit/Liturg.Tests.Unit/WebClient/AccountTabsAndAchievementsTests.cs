using System.Net;
using System.Text;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Models;
using Liturg.UI.Razor.Theme;
using Liturg.Web.Client.Services;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes unitários para resolução de abas da página de Conta e cálculo de conquistas devocionais.
/// </summary>
public sealed class AccountTabsAndAchievementsTests
{
  /// <summary>
  /// Valores ausentes ou desconhecidos na query string retornam a aba padrão Perfil.
  /// </summary>
  [Theory]
  [InlineData(null, AccountTabKind.Perfil)]
  [InlineData("", AccountTabKind.Perfil)]
  [InlineData("perfil", AccountTabKind.Perfil)]
  [InlineData("PERFIL", AccountTabKind.Perfil)]
  [InlineData("favoritos", AccountTabKind.Favoritos)]
  [InlineData("conquistas", AccountTabKind.Conquistas)]
  [InlineData("calendario", AccountTabKind.Calendario)]
  [InlineData("CALENDARIO", AccountTabKind.Calendario)]
  [InlineData("desconhecida", AccountTabKind.Perfil)]
  public void ParseQuery_resolve_aba_corretamente(string? query, AccountTabKind expected)
  {
    Assert.Equal(expected, AccountTabNavigation.ParseQuery(query));
  }

  /// <summary>
  /// Serializa cada aba para o token estável de URL e rota de navegação.
  /// </summary>
  [Theory]
  [InlineData(AccountTabKind.Perfil, "perfil", "/conta")]
  [InlineData(AccountTabKind.Favoritos, "favoritos", "/conta?aba=favoritos")]
  [InlineData(AccountTabKind.Conquistas, "conquistas", "/conta?aba=conquistas")]
  [InlineData(AccountTabKind.Calendario, "calendario", "/conta?aba=calendario")]
  public void ToRoute_gera_url_estavel_para_cada_aba(AccountTabKind tab, string token, string expectedRoute)
  {
    Assert.Equal(token, AccountTabNavigation.ToQueryToken(tab));
    Assert.Equal(expectedRoute, AccountTabNavigation.ToRoute(tab));
  }

  /// <summary>
  /// Extrai a aba diretamente da URI completa da página de Conta.
  /// </summary>
  [Theory]
  [InlineData("https://liturg.app/conta", AccountTabKind.Perfil)]
  [InlineData("https://liturg.app/conta?aba=favoritos", AccountTabKind.Favoritos)]
  [InlineData("https://liturg.app/conta?foo=1&aba=conquistas#topo", AccountTabKind.Conquistas)]
  [InlineData("https://liturg.app/conta?aba=calendario", AccountTabKind.Calendario)]
  [InlineData("https://liturg.app/conta?aba=invalida", AccountTabKind.Perfil)]
  public void ParseFromUri_resolve_aba_da_url(string uri, AccountTabKind expected)
  {
    Assert.Equal(expected, AccountTabNavigation.ParseFromUri(uri));
  }

  /// <summary>
  /// Sem conclusões nem favoritos, todos os 14 marcos (6 gerais + 8 do Desafio da Bíblia) permanecem bloqueados com progresso zero.
  /// </summary>
  [Fact]
  public void Avaliador_sem_historico_retorna_todos_marcos_em_progresso()
  {
    var achievements = AccountAchievementsEvaluator.Evaluate([], favoritesCount: 0);

    Assert.Equal(14, achievements.Count);
    Assert.All(achievements, a =>
    {
      Assert.False(a.IsUnlocked);
      Assert.Equal(0, a.CurrentProgress);
      Assert.True(a.TargetProgress > 0);
    });
  }

  /// <summary>
  /// Avalia corretamente o desbloqueio de cada marco conforme conclusões e favoritos.
  /// </summary>
  [Fact]
  public void Avaliador_desbloqueia_marcos_conforme_conclusoes_e_favoritos()
  {
    var now = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
    var entries = new List<LocalRosaryCompletion>
    {
      new(Guid.NewGuid(), "SANTO_TERCO", "GOZOSOS", now.AddDays(-6)),
      new(Guid.NewGuid(), "SANTO_TERCO", "DOLOROSOS", now.AddDays(-5)),
      new(Guid.NewGuid(), "SANTO_TERCO", "GLORIOSOS", now.AddDays(-4)),
      new(Guid.NewGuid(), "SANTO_TERCO", "LUMINOSOS", now.AddDays(-3)),
      new(Guid.NewGuid(), "DIVINA_MISERICORDIA", "GOZOSOS", now.AddDays(-2)),
      new(Guid.NewGuid(), "SAO_JOSE", "GOZOSOS", now.AddDays(-1)),
      new(Guid.NewGuid(), "SANTO_TERCO", "GOZOSOS", now)
    };

    var achievements = AccountAchievementsEvaluator.Evaluate(
        entries,
        favoritesCount: 3,
        favoritesMilestoneDate: new DateOnly(2026, 12, 5),
        timeZone: TimeZoneInfo.Utc)
      .ToDictionary(a => a.Id, StringComparer.Ordinal);

    Assert.True(achievements["primeiro-terco"].IsUnlocked);
    Assert.Equal("Alcançada em 1 de dezembro de 2026", achievements["primeiro-terco"].UnlockedAtLabel);

    Assert.True(achievements["constancia-terco"].IsUnlocked);
    Assert.Equal(7, achievements["constancia-terco"].CurrentProgress);
    Assert.Equal("Alcançada em 7 de dezembro de 2026", achievements["constancia-terco"].UnlockedAtLabel);

    Assert.False(achievements["devocao-perseverante"].IsUnlocked);
    Assert.Equal(7, achievements["devocao-perseverante"].CurrentProgress);
    Assert.Equal(30, achievements["devocao-perseverante"].TargetProgress);
    Assert.Null(achievements["devocao-perseverante"].UnlockedAtLabel);

    Assert.True(achievements["ciclo-misterios"].IsUnlocked);
    Assert.Equal(4, achievements["ciclo-misterios"].CurrentProgress);
    Assert.Equal("Alcançada em 4 de dezembro de 2026", achievements["ciclo-misterios"].UnlockedAtLabel);

    Assert.True(achievements["caminho-devocoes"].IsUnlocked);
    Assert.Equal(2, achievements["caminho-devocoes"].CurrentProgress);
    Assert.Equal("Alcançada em 5 de dezembro de 2026", achievements["caminho-devocoes"].UnlockedAtLabel);

    Assert.True(achievements["tesouro-oracoes"].IsUnlocked);
    Assert.Equal(3, achievements["tesouro-oracoes"].CurrentProgress);
    Assert.Equal("Alcançada em 5 de dezembro de 2026", achievements["tesouro-oracoes"].UnlockedAtLabel);
  }

  /// <summary>
  /// Avalia corretamente os 8 marcos do Desafio da Bíblia a partir do resumo acumulado all-time.
  /// </summary>
  [Fact]
  public void Avaliador_desbloqueia_marcos_do_desafio_da_biblia()
  {
    var bible = new BibleChallengeAchievementsSnapshot(
      TotalCompletedDays: 35,
      LongestStreakDays: 9,
      PentateuchCompletedBooks: 5,
      GospelsCompletedBooks: 4,
      OldTestamentCompletedBooks: 46,
      NewTestamentCompletedBooks: 12,
      CompletedCyclesCount: 0);

    var achievements = AccountAchievementsEvaluator.Evaluate([], favoritesCount: 0, bibleProgress: bible)
      .ToDictionary(a => a.Id, StringComparer.Ordinal);

    Assert.True(achievements["biblia-primeiro-passo"].IsUnlocked);
    Assert.True(achievements["biblia-perseveranca-7"].IsUnlocked);
    Assert.True(achievements["biblia-constancia-30"].IsUnlocked);
    Assert.True(achievements["biblia-pentateuco"].IsUnlocked);
    Assert.True(achievements["biblia-evangelhos"].IsUnlocked);
    Assert.True(achievements["biblia-antigo-testamento"].IsUnlocked);

    Assert.False(achievements["biblia-novo-testamento"].IsUnlocked);
    Assert.Equal(12, achievements["biblia-novo-testamento"].CurrentProgress);
    Assert.Equal(27, achievements["biblia-novo-testamento"].TargetProgress);

    Assert.False(achievements["biblia-um-ano"].IsUnlocked);
    Assert.Equal(0, achievements["biblia-um-ano"].CurrentProgress);

    var completed = AccountAchievementsEvaluator.Evaluate(
        [],
        favoritesCount: 0,
        bibleProgress: bible with { NewTestamentCompletedBooks = 27, CompletedCyclesCount = 1 })
      .ToDictionary(a => a.Id, StringComparer.Ordinal);

    Assert.True(completed["biblia-novo-testamento"].IsUnlocked);
    Assert.True(completed["biblia-um-ano"].IsUnlocked);
  }

  /// <summary>
  /// WebRosaryCompletionStore persiste e mescla entradas sem duplicar identificadores.
  /// </summary>
  [Fact]
  public async Task WebRosaryCompletionStore_persiste_e_mescla_sem_duplicar()
  {
    var js = new FakeLiturgStorageJsRuntime();
    var store = new WebRosaryCompletionStore(js);
    var id1 = Guid.NewGuid();
    var id2 = Guid.NewGuid();
    var now = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    await store.AddAsync(new LocalRosaryCompletion(id1, "SANTO_TERCO", "GOZOSOS", now));
    await store.AddAsync(new LocalRosaryCompletion(id1, "SANTO_TERCO", "GOZOSOS", now));
    await store.MergeRemoteAsync(2, [new LocalRosaryCompletion(id2, "SAO_JOSE", "GOZOSOS", now.AddHours(1))]);

    var reloaded = new WebRosaryCompletionStore(js);
    await reloaded.LoadAsync();

    Assert.Equal(2, reloaded.Version);
    Assert.Equal(2, reloaded.Entries.Count);
  }

  /// <summary>
  /// WebFavoritesStore grava e preserva a data em que o usuário alcança 3 orações favoritas.
  /// </summary>
  [Fact]
  public async Task WebFavoritesStore_grava_data_do_marco_ao_atingir_tres_favoritos()
  {
    var js = new FakeLiturgStorageJsRuntime();
    var store = new WebFavoritesStore(js);

    await store.ToggleAsync("ave-maria");
    await store.ToggleAsync("pai-nosso");
    Assert.Null(store.MilestoneReachedDate);

    await store.ToggleAsync("salve-rainha");
    Assert.NotNull(store.MilestoneReachedDate);

    var reloaded = new WebFavoritesStore(js);
    await reloaded.LoadAsync();
    Assert.Equal(store.MilestoneReachedDate, reloaded.MilestoneReachedDate);
  }

  /// <summary>
  /// AccountApiClient retorna Result.Failure com account.offline quando sem conexão.
  /// </summary>
  [Fact]
  public async Task AccountApiClient_GetCompletionsAsync_retorna_offline_em_falha_de_rede()
  {
    var http = new HttpClient(new ThrowingHttpHandler());
    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.test" })
      .Build();
    var api = new AccountApiClient(http, config, new StubSessionStore());

    var result = await api.GetCompletionsAsync(CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal("account.offline", result.Error.Code);
    Assert.Equal(ErrorType.ExternalFailure, result.Error.ErrorType);
  }

  /// <summary>
  /// AccountSyncService mescla conclusões em conflito de versão (422) e reenvia com a nova versão.
  /// </summary>
  [Fact]
  public async Task AccountSyncService_mescla_conclusoes_quando_servidor_esta_a_frente()
  {
    var localId = Guid.NewGuid();
    var remoteId = Guid.NewGuid();
    var now = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
    var js = new FakeLiturgStorageJsRuntime();
    var completionStore = new WebRosaryCompletionStore(js);
    await completionStore.AddAsync(new LocalRosaryCompletion(localId, "SANTO_TERCO", "GOZOSOS", now));

    var postCalls = 0;
    var handler = new SequenceHttpHandler(req =>
    {
      if (req.Method == HttpMethod.Post)
      {
        postCalls++;
        if (postCalls == 1)
        {
          return new HttpResponseMessage(HttpStatusCode.UnprocessableEntity);
        }

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
          Content = new StringContent(
            $$"""{"version":3,"entries":[{"id":"{{remoteId}}","rosaryKind":"SAO_JOSE","mysterySet":"GOZOSOS","completedAtUtc":"2026-12-06T12:00:00Z"},{"id":"{{localId}}","rosaryKind":"SANTO_TERCO","mysterySet":"GOZOSOS","completedAtUtc":"2026-12-07T12:00:00Z"}]}""",
            Encoding.UTF8,
            "application/json")
        };
      }

      return new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(
          $$"""{"version":2,"entries":[{"id":"{{remoteId}}","rosaryKind":"SAO_JOSE","mysterySet":"GOZOSOS","completedAtUtc":"2026-12-06T12:00:00Z"}]}""",
          Encoding.UTF8,
          "application/json")
      };
    });

    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.test" })
      .Build();
    var session = new StubSessionStore();
    var api = new AccountApiClient(new HttpClient(handler), config, session);
    var sync = new AccountSyncService(
      session,
      api,
      new StubFavoritesStore(),
      new StubPreferencesStore(),
      completionStore);

    await sync.TrySyncCompletionsAsync(CancellationToken.None);

    Assert.Equal(2, postCalls);
    Assert.Equal(3, completionStore.Version);
    Assert.Equal(2, completionStore.Entries.Count);
  }

  private sealed class ThrowingHttpHandler : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      throw new HttpRequestException("Sem conexão");
  }

  private sealed class SequenceHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> onSend) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      Task.FromResult(onSend(request));
  }

  private sealed class StubSessionStore : IAccountSessionStore
  {
    public string? Email => "devoto@liturg.test";
    public string? DisplayName => "Devoto";
    public string? AccessToken => "token-123";
    public string? RefreshToken => null;
    public bool IsAuthenticated => true;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveSessionAsync(string accessToken, string refreshToken, string email, string displayName) => Task.CompletedTask;
    public Task ClearAsync() => Task.CompletedTask;
    public Task UpdateAccessAsync(string accessToken, string refreshToken) => Task.CompletedTask;
  }

  private sealed class StubFavoritesStore : IFavoritesStore
  {
    public long Version => 0;
    public IReadOnlyList<string> PrayerIds => [];
    public Task LoadAsync() => Task.CompletedTask;
    public bool IsFavorite(string prayerId) => false;
    public Task ToggleAsync(string prayerId) => Task.CompletedTask;
    public Task ApplyRemoteAsync(long version, IReadOnlyList<string> prayerIds) => Task.CompletedTask;
    public Task SetVersionAsync(long version) => Task.CompletedTask;
  }

  private sealed class StubPreferencesStore : IUserPreferencesStore
  {
    public decimal ReadingScale => 1.0m;
    public LiturgAppearance Appearance => LiturgAppearance.Pergaminho;
    public bool HapticsEnabled => false;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveAsync(decimal readingScale, LiturgAppearance appearance, bool hapticsEnabled) => Task.CompletedTask;
  }
}
