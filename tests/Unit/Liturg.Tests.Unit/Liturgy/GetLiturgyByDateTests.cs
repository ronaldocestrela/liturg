using Liturg.Modules.Liturgy.Application;
using Liturg.Modules.Liturgy.Domain;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Liturgy;

public sealed class GetLiturgyByDateTests
{
  private static readonly DateOnly FixedDate = new(2026, 6, 15);

  [Fact]
  public async Task Cache_evita_segunda_chamada_à_fonte_ao_vivo()
  {
    var gateway = new RecordingLiveGateway(Result.Success(SampleLive()));
    var cache = new InMemoryLiturgyCache();
    var sut = new GetLiturgyByDate(new CatalogRepository(), gateway, cache);

    _ = await sut.ExecuteAsync(FixedDate, forceRefresh: false, CancellationToken.None);
    _ = await sut.ExecuteAsync(FixedDate, forceRefresh: false, CancellationToken.None);

    Assert.Equal(1, gateway.CallCount);
  }

  [Fact]
  public async Task Atualizar_força_nova_consulta()
  {
    var gateway = new RecordingLiveGateway(Result.Success(SampleLive()));
    var sut = new GetLiturgyByDate(new CatalogRepository(), gateway, new InMemoryLiturgyCache());

    _ = await sut.ExecuteAsync(FixedDate, forceRefresh: false, CancellationToken.None);
    _ = await sut.ExecuteAsync(FixedDate, forceRefresh: true, CancellationToken.None);

    Assert.Equal(2, gateway.CallCount);
  }

  [Fact]
  public async Task Api_saudável_mescla_e_marca_ao_vivo()
  {
    var live = SampleLive() with
    {
      CelebrationTitle = " ",
      RawColor = "dourado"
    };
    var sut = new GetLiturgyByDate(
      new CatalogRepository(),
      new RecordingLiveGateway(Result.Success(live)),
      new InMemoryLiturgyCache());

    var result = await sut.ExecuteAsync(FixedDate, forceRefresh: true, CancellationToken.None);

    Assert.Equal(LiturgySource.AoVivo, result.Origin);
    Assert.Equal("Branco", result.LiturgicalColor.DisplayName);
    Assert.Contains("Tempo Comum", result.CelebrationTitle);
    Assert.Equal("Meditação catálogo", result.Meditation);
    Assert.Equal("Evangelho ao vivo", result.Gospel.Text);
  }

  [Fact]
  public async Task Evangelho_em_branco_devolve_catálogo()
  {
    var live = SampleLive() with { Gospel = new LiveLiturgyReading("x", "y", "  ") };
    var sut = new GetLiturgyByDate(
      new CatalogRepository(),
      new RecordingLiveGateway(Result.Success(live)),
      new InMemoryLiturgyCache());

    var result = await sut.ExecuteAsync(FixedDate, forceRefresh: true, CancellationToken.None);

    Assert.Equal(LiturgySource.CatalogoOffline, result.Origin);
    Assert.Equal("Mt 8, 5-11", result.Gospel.Reference);
  }

  [Fact]
  public async Task Falha_de_rede_devolve_catálogo()
  {
    var error = new Error("liturgy.timeout", "timeout", ErrorType.ExternalFailure);
    var sut = new GetLiturgyByDate(
      new CatalogRepository(),
      new RecordingLiveGateway(Result.Failure<LiveLiturgyPayload>(error)),
      new InMemoryLiturgyCache());

    var result = await sut.ExecuteAsync(FixedDate, forceRefresh: true, CancellationToken.None);

    Assert.Equal(LiturgySource.CatalogoOffline, result.Origin);
  }

  [Fact]
  public async Task ForceRefresh_com_falha_nao_sobrescreve_cache_ao_vivo()
  {
    var cache = new InMemoryLiturgyCache();
    var error = new Error("liturgy.timeout", "timeout", ErrorType.ExternalFailure);
    var gateway = new SequenceLiveGateway([
      Result.Success(SampleLive()),
      Result.Failure<LiveLiturgyPayload>(error)
    ]);
    var sut = new GetLiturgyByDate(new CatalogRepository(), gateway, cache);

    var first = await sut.ExecuteAsync(FixedDate, forceRefresh: false, CancellationToken.None);
    Assert.Equal(LiturgySource.AoVivo, first.Origin);

    var afterFailedRefresh = await sut.ExecuteAsync(FixedDate, forceRefresh: true, CancellationToken.None);
    Assert.Equal(LiturgySource.AoVivo, afterFailedRefresh.Origin);
    Assert.Equal("Evangelho ao vivo", afterFailedRefresh.Gospel.Text);
  }

  private sealed class SequenceLiveGateway(IReadOnlyList<Result<LiveLiturgyPayload>> responses) : ILiveLiturgyGateway
  {
    private int _index;

    public Task<Result<LiveLiturgyPayload>> FetchAsync(DateOnly date, CancellationToken cancellationToken)
    {
      var response = responses[Math.Min(_index, responses.Count - 1)];
      _index++;
      return Task.FromResult(response);
    }
  }

  private static LiveLiturgyPayload SampleLive() => new(
    CelebrationTitle: null,
    RawColor: "verde",
    FirstReading: new LiveLiturgyReading("Fl 1, 1", "Título", "Texto primeira"),
    Psalm: new LiveLiturgyPsalm(null, null, null),
    SecondReading: null,
    Gospel: new LiveLiturgyReading("Jo 1, 1", "Evangelho", "Evangelho ao vivo"),
    Prayers: null);

  private sealed class CatalogRepository : ILiturgyRepository
  {
    public DailyLiturgy GetByDate(DateOnly date)
    {
      var catalog = FallbackLiturgyCatalog.For(date);
      return catalog with { Meditation = "Meditação catálogo" };
    }
  }

  private sealed class RecordingLiveGateway(Result<LiveLiturgyPayload> result) : ILiveLiturgyGateway
  {
    public int CallCount { get; private set; }

    public Task<Result<LiveLiturgyPayload>> FetchAsync(DateOnly date, CancellationToken cancellationToken)
    {
      CallCount++;
      return Task.FromResult(result);
    }
  }

  private sealed class InMemoryLiturgyCache : ILiturgyDayCache
  {
    private readonly Dictionary<string, DailyLiturgy> _items = new();

    public Task<DailyLiturgy?> FindAsync(string dateKey, CancellationToken cancellationToken = default)
    {
      _items.TryGetValue(dateKey, out var liturgy);
      return Task.FromResult(liturgy);
    }

    public Task StoreAsync(string dateKey, DailyLiturgy liturgy, CancellationToken cancellationToken = default)
    {
      _items[dateKey] = liturgy;
      return Task.CompletedTask;
    }
  }
}