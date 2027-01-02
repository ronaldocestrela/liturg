using System.Net;
using System.Text;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Microsoft.Extensions.Configuration;

namespace Liturg.Tests.Unit.Audio;

/// <summary>
/// Testes unitários para <see cref="AudioApiClient"/> (contratos HTTP, autenticação Bearer e tradução de erros em <see cref="Result{T}"/>).
/// </summary>
public sealed class AudioApiClientTests
{
  [Fact]
  public async Task GetFreeSampleAsync_nao_exige_autenticacao_e_retorna_amostra()
  {
    HttpRequestMessage? captured = null;
    var handler = new StubHttpMessageHandler(req =>
    {
      captured = req;
      const string json = """
        {
          "trackId": "11111111-1111-1111-1111-111111111111",
          "title": "Amostra LITURG",
          "audioUrl": "https://media.liturg.app/liturg-audio/sample.mp3?X-Amz-Signature=abc",
          "expiresAtUtc": "2026-12-30T12:15:00Z",
          "durationSeconds": 15,
          "fileSizeBytes": 120000,
          "mimeType": "audio/mpeg"
        }
        """;
      return new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
      };
    });

    var client = CreateClient(handler, isAuthenticated: false);
    var result = await client.GetFreeSampleAsync();

    Assert.True(result.IsSuccess);
    Assert.Equal("Amostra LITURG", result.Value.Title);
    Assert.Equal(15, result.Value.DurationSeconds);
    Assert.NotNull(captured);
    Assert.Null(captured!.Headers.Authorization);
    Assert.EndsWith("/api/v1/audio/amostra", captured.RequestUri!.ToString());
  }

  [Fact]
  public async Task GetLiturgyWordPlaylistAsync_sem_sessao_retorna_unauthorized_sem_chamar_rede()
  {
    var called = false;
    var handler = new StubHttpMessageHandler(_ =>
    {
      called = true;
      return new HttpResponseMessage(HttpStatusCode.OK);
    });

    var client = CreateClient(handler, isAuthenticated: false);
    var result = await client.GetLiturgyWordPlaylistAsync(new DateOnly(2026, 12, 30));

    Assert.True(result.IsFailure);
    Assert.False(called);
    Assert.Equal(ErrorType.Unauthorized, result.Error.ErrorType);
    Assert.Equal(AudioClientErrors.UnauthorizedCode, result.Error.Code);
  }

  [Fact]
  public async Task GetBibleChapterAsync_com_403_retorna_forbidden_com_codigo_de_assinatura_inativa()
  {
    var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)
    {
      Content = new StringContent(
        """{"title":"Assinatura inativa.","code":"Subscriptions.InactiveSubscription"}""",
        Encoding.UTF8,
        "application/problem+json")
    });

    var client = CreateClient(handler, isAuthenticated: true);
    var result = await client.GetBibleChapterAsync(1);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Forbidden, result.Error.ErrorType);
    Assert.Equal(AudioClientErrors.InactiveSubscriptionCode, result.Error.Code);
  }

  [Fact]
  public async Task GetBibleDayPlaylistAsync_com_429_retorna_rate_limit()
  {
    var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests)
    {
      Content = new StringContent(
        """{"title":"Limite diário de gerações atingido.","code":"Audio.DailyLimitExceeded"}""",
        Encoding.UTF8,
        "application/problem+json")
    });

    var client = CreateClient(handler, isAuthenticated: true);
    var result = await client.GetBibleDayPlaylistAsync(1);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.RateLimit, result.Error.ErrorType);
    Assert.Equal("Audio.DailyLimitExceeded", result.Error.Code);
  }

  [Fact]
  public async Task GetLiturgyWordPlaylistAsync_em_falha_de_rede_retorna_audio_offline()
  {
    var handler = new StubHttpMessageHandler(_ => throw new HttpRequestException("sem rede"));
    var client = CreateClient(handler, isAuthenticated: true);

    var result = await client.GetLiturgyWordPlaylistAsync(new DateOnly(2026, 12, 30));

    Assert.True(result.IsFailure);
    Assert.Equal(AudioClientErrors.OfflineCode, result.Error.Code);
    Assert.Equal(ErrorType.ExternalFailure, result.Error.ErrorType);
  }

  [Fact]
  public async Task GetBibleChapterAsync_em_timeout_http_retorna_audio_timeout_e_nao_offline()
  {
    var handler = new StubHttpMessageHandler(_ => throw new TaskCanceledException("Simulated HttpClient timeout."));
    var client = CreateClient(handler, isAuthenticated: true);

    var result = await client.GetBibleChapterAsync(1);

    Assert.True(result.IsFailure);
    Assert.Equal(AudioClientErrors.TimeoutCode, result.Error.Code);
    Assert.Equal(ErrorType.ExternalFailure, result.Error.ErrorType);
  }

  private static AudioApiClient CreateClient(HttpMessageHandler handler, bool isAuthenticated)
  {
    var http = new AudioHttpClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.liturg.test/") });
    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.test" })
      .Build();
    var session = new FakeSessionStore(isAuthenticated ? "token-jwt-teste" : null);
    return new AudioApiClient(http, config, session);
  }

  private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      Task.FromResult(responder(request));
  }

  private sealed class FakeSessionStore(string? accessToken) : IAccountSessionStore
  {
    public string? Email => IsAuthenticated ? "fiel@liturg.app" : null;
    public string? DisplayName => IsAuthenticated ? "Fiel" : null;
    public string? AccessToken => accessToken;
    public string? RefreshToken => null;
    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(accessToken);
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveSessionAsync(string token, string refreshToken, string email, string displayName) => Task.CompletedTask;
    public Task ClearAsync() => Task.CompletedTask;
    public Task UpdateAccessAsync(string token, string refreshToken) => Task.CompletedTask;
  }
}
