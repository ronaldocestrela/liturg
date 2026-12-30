using System.Net;
using System.Text;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes unitários do cliente HTTP <see cref="BibleChallengeApiClient"/> validando mapeamento de <see cref="Result{T}"/> e <c>ProblemDetails</c>.
/// </summary>
public sealed class BibleChallengeApiClientTests
{
  /// <summary>
  /// Sem sessão autenticada, retorna falha previsível de validação sem disparar requisição HTTP.
  /// </summary>
  [Fact]
  public async Task GetActiveChallengeAsync_sem_sessao_retorna_unauthorized()
  {
    var handler = new StubHttpMessageHandler((_, _) => throw new InvalidOperationException("Não deveria chamar HTTP."));
    var client = CreateClient(handler, isAuthenticated: false);

    var result = await client.GetActiveChallengeAsync();

    Assert.True(result.IsFailure);
    Assert.Equal("bible.unauthorized", result.Error.Code);
  }

  /// <summary>
  /// Quando o servidor retorna 400 ProblemDetails com código BibleChallenge.DeadlineExpired, preserva o código exato no Result.
  /// </summary>
  [Fact]
  public async Task RecalculatePaceAsync_mapeia_codigo_deadline_expired_do_problem_details()
  {
    const string problemJson = """
      {
        "title": "O prazo original do ciclo já venceu.",
        "status": 400,
        "code": "BibleChallenge.DeadlineExpired",
        "errorType": "Validation"
      }
      """;

    var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
    {
      Content = new StringContent(problemJson, Encoding.UTF8, "application/problem+json")
    }));

    var client = CreateClient(handler, isAuthenticated: true);
    var result = await client.RecalculatePaceAsync(previewOnly: true);

    Assert.True(result.IsFailure);
    Assert.Equal(BibleChallengeApiClient.DeadlineExpiredErrorCode, result.Error.Code);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
  }

  /// <summary>
  /// Em falha de rede (HttpRequestException), converte para Result.Failure com código bible.offline sem lançar exceção.
  /// </summary>
  [Fact]
  public async Task GetDayReadingAsync_em_falha_de_rede_retorna_offline()
  {
    var handler = new StubHttpMessageHandler((_, _) => throw new HttpRequestException("Sem conexão."));
    var client = CreateClient(handler, isAuthenticated: true);

    var result = await client.GetDayReadingAsync(1);

    Assert.True(result.IsFailure);
    Assert.Equal(BibleChallengeApiClient.OfflineErrorCode, result.Error.Code);
    Assert.Equal(ErrorType.ExternalFailure, result.Error.ErrorType);
  }

  private static BibleChallengeApiClient CreateClient(HttpMessageHandler handler, bool isAuthenticated)
  {
    var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.liturg.local/") };
    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.local" })
      .Build();
    var session = new FakeSessionStore(isAuthenticated);
    return new BibleChallengeApiClient(http, config, session);
  }

  private sealed class StubHttpMessageHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      responder(request, cancellationToken);
  }

  private sealed class FakeSessionStore(bool isAuthenticated) : IAccountSessionStore
  {
    public bool IsAuthenticated => isAuthenticated;
    public string? AccessToken => isAuthenticated ? "token-jwt-teste" : null;
    public string? RefreshToken => isAuthenticated ? "refresh-teste" : null;
    public string? Email => isAuthenticated ? "fiel@liturg.app" : null;
    public string? DisplayName => isAuthenticated ? "Fiel" : null;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveSessionAsync(string accessToken, string refreshToken, string email, string displayName) => Task.CompletedTask;
    public Task ClearAsync() => Task.CompletedTask;
    public Task UpdateAccessAsync(string accessToken, string refreshToken) => Task.CompletedTask;
  }
}
