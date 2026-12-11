using System.Net;
using System.Text;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;
using Microsoft.Extensions.Configuration;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Garante que <see cref="LiturgApiClient"/> e <see cref="AccountApiClient"/> podem compartilhar
/// a mesma instância de <see cref="HttpClient"/> sem disparar <c>net_http_operation_started</c>.
/// </summary>
public sealed class SharedHttpClientRegressionTests
{
  private const string PrayersJson = """
    {
      "items": [
        {
          "id": "pai_nosso",
          "title": "Pai-Nosso",
          "latinTitle": "Pater Noster",
          "category": "BASICAS",
          "categoryLabel": "Básicas"
        }
      ]
    }
    """;

  private const string ProvidersJson = """
    {
      "providers": [
        { "provider": "google", "displayName": "Google", "enabled": true, "clientId": "cid" }
      ]
    }
    """;

  /// <summary>
  /// Reproduz o cenário de /oracoes: AccountApiClient já usou o HttpClient compartilhado e,
  /// em seguida, LiturgApiClient é instanciado com o mesmo HttpClient.
  /// </summary>
  [Fact]
  public async Task LiturgApiClient_pode_ser_instanciado_apos_requisicao_do_AccountApiClient_no_mesmo_HttpClient()
  {
    var requestedUris = new List<Uri>();
    using var sharedHttp = new HttpClient(new RoutingHandler(requestedUris))
    {
      BaseAddress = new Uri("https://api.liturg.test/"),
      Timeout = TimeSpan.FromSeconds(6)
    };
    var config = CreateConfig();

    var accountClient = new AccountApiClient(sharedHttp, config, new EmptySessionStore());
    var providersResult = await accountClient.GetExternalProvidersAsync(CancellationToken.None);
    Assert.True(providersResult.IsSuccess);

    var liturgClient = new LiturgApiClient(sharedHttp, config);
    var prayers = await liturgClient.TryListPrayersAsync(null, null, CancellationToken.None);

    Assert.NotNull(prayers);
    Assert.Single(prayers!.Items);
    Assert.Equal("pai_nosso", prayers.Items[0].Id);
    Assert.Equal(
      [new Uri("https://api.liturg.test/conta/provedores"), new Uri("https://api.liturg.test/oracoes")],
      requestedUris);
  }

  /// <summary>
  /// Cenário inverso: LiturgApiClient usa o HttpClient compartilhado primeiro e, em seguida,
  /// AccountApiClient é instanciado com o mesmo HttpClient.
  /// </summary>
  [Fact]
  public async Task AccountApiClient_pode_ser_instanciado_apos_requisicao_do_LiturgApiClient_no_mesmo_HttpClient()
  {
    var requestedUris = new List<Uri>();
    using var sharedHttp = new HttpClient(new RoutingHandler(requestedUris))
    {
      BaseAddress = new Uri("https://api.liturg.test/"),
      Timeout = TimeSpan.FromSeconds(6)
    };
    var config = CreateConfig();

    var liturgClient = new LiturgApiClient(sharedHttp, config);
    var prayers = await liturgClient.TryListPrayersAsync(null, null, CancellationToken.None);
    Assert.NotNull(prayers);

    var accountClient = new AccountApiClient(sharedHttp, config, new EmptySessionStore());
    var providersResult = await accountClient.GetExternalProvidersAsync(CancellationToken.None);

    Assert.True(providersResult.IsSuccess);
    Assert.Single(providersResult.Value);
    Assert.Equal(
      [new Uri("https://api.liturg.test/oracoes"), new Uri("https://api.liturg.test/conta/provedores")],
      requestedUris);
  }

  /// <summary>
  /// Mesmo quando o HttpClient injetado não possui BaseAddress, ambos os clientes resolvem
  /// URLs a partir de Api:BaseUrl sem mutar o HttpClient.
  /// </summary>
  [Fact]
  public async Task Clientes_resolvem_url_sem_mutar_HttpClient_sem_BaseAddress()
  {
    var requestedUris = new List<Uri>();
    using var sharedHttp = new HttpClient(new RoutingHandler(requestedUris));
    var config = CreateConfig();

    var accountClient = new AccountApiClient(sharedHttp, config, new EmptySessionStore());
    var providersResult = await accountClient.GetExternalProvidersAsync(CancellationToken.None);
    Assert.True(providersResult.IsSuccess);

    var liturgClient = new LiturgApiClient(sharedHttp, config);
    var prayers = await liturgClient.TryListPrayersAsync(null, null, CancellationToken.None);

    Assert.NotNull(prayers);
    Assert.Null(sharedHttp.BaseAddress);
    Assert.Equal(
      [new Uri("https://api.liturg.test/conta/provedores"), new Uri("https://api.liturg.test/oracoes")],
      requestedUris);
  }

  private static IConfiguration CreateConfig() =>
    new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.test" })
      .Build();

  private sealed class RoutingHandler(List<Uri> requestedUris) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(
      HttpRequestMessage request,
      CancellationToken cancellationToken)
    {
      if (request.RequestUri is not null)
      {
        requestedUris.Add(request.RequestUri);
      }

      var path = request.RequestUri?.AbsolutePath ?? string.Empty;
      var payload = path.EndsWith("/oracoes", StringComparison.Ordinal)
        ? PrayersJson
        : ProvidersJson;

      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(payload, Encoding.UTF8, "application/json")
      });
    }
  }

  private sealed class EmptySessionStore : IAccountSessionStore
  {
    public string? Email => null;
    public string? DisplayName => null;
    public string? AccessToken => null;
    public string? RefreshToken => null;
    public bool IsAuthenticated => false;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveSessionAsync(string accessToken, string refreshToken, string email, string displayName) => Task.CompletedTask;
    public Task ClearAsync() => Task.CompletedTask;
    public Task UpdateAccessAsync(string accessToken, string refreshToken) => Task.CompletedTask;
  }
}
