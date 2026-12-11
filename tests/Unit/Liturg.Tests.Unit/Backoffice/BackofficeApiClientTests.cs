using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Liturg.Backoffice.Contracts;
using Liturg.Backoffice.Services;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Backoffice;

/// <summary>
/// Testes unitários do <see cref="BackofficeApiClient"/> e do parser de <c>ProblemDetails</c>.
/// </summary>
public sealed class BackofficeApiClientTests
{
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  [Fact]
  public async Task LoginAsync_retorna_sessao_em_200_sem_exigir_token_previo()
  {
    var expected = new BackofficeSessionModel(
      "jwt-admin",
      "refresh-admin",
      900,
      new BackofficeOperatorModel(Guid.NewGuid(), "admin@liturg.app", "Admin", "Admin"));

    HttpRequestMessage? captured = null;
    var handler = new StubHttpMessageHandler((req, _) =>
    {
      captured = req;
      return Task.FromResult(JsonResponse(HttpStatusCode.OK, expected));
    });

    var store = new InMemoryBackofficeSessionStore();
    var client = CreateClient(handler, store);

    var result = await client.LoginAsync("admin@liturg.app", "SenhaForte123!");

    Assert.True(result.IsSuccess);
    Assert.Equal("jwt-admin", result.Value.AccessToken);
    Assert.NotNull(captured);
    Assert.Null(captured!.Headers.Authorization);
    Assert.Equal("/api/v1/admin/auth/login", captured.RequestUri!.AbsolutePath);
  }

  [Fact]
  public async Task Chamada_autenticada_sem_token_retorna_Unauthorized_sem_disparar_http()
  {
    var calls = 0;
    var handler = new StubHttpMessageHandler((_, _) =>
    {
      calls++;
      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
    });

    var client = CreateClient(handler, new InMemoryBackofficeSessionStore());

    var result = await client.GetLlmOverviewAsync(null, null);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Unauthorized, result.Error.ErrorType);
    Assert.Equal(0, calls);
  }

  [Theory]
  [InlineData(HttpStatusCode.BadRequest, ErrorType.Validation)]
  [InlineData(HttpStatusCode.Unauthorized, ErrorType.Unauthorized)]
  [InlineData(HttpStatusCode.Forbidden, ErrorType.Forbidden)]
  [InlineData(HttpStatusCode.NotFound, ErrorType.NotFound)]
  [InlineData(HttpStatusCode.UnprocessableEntity, ErrorType.Validation)]
  [InlineData(HttpStatusCode.TooManyRequests, ErrorType.RateLimit)]
  [InlineData(HttpStatusCode.InternalServerError, ErrorType.ExternalFailure)]
  public async Task Respostas_ProblemDetails_sao_convertidas_para_Result_com_ErrorType_correto(
    HttpStatusCode statusCode,
    ErrorType expectedType)
  {
    var problemJson = JsonSerializer.Serialize(new
    {
      title = "Erro administrativo simulado",
      status = (int)statusCode,
      code = "Backoffice.TestError"
    });

    var handler = new StubHttpMessageHandler((_, _) =>
      Task.FromResult(new HttpResponseMessage(statusCode)
      {
        Content = new StringContent(problemJson, Encoding.UTF8, "application/problem+json")
      }));

    var store = CreateAuthenticatedStore("Admin");
    var client = CreateClient(handler, store);

    var result = await client.GetUserDetailAsync(Guid.NewGuid());

    Assert.True(result.IsFailure);
    Assert.Equal(expectedType, result.Error.ErrorType);
    Assert.Equal("Backoffice.TestError", result.Error.Code);
    Assert.Equal("Erro administrativo simulado", result.Error.Message);
  }

  [Fact]
  public async Task ListUsersAsync_envia_query_strings_de_filtros_e_paginacao()
  {
    Uri? capturedUri = null;
    var page = new AdminUserListPageModel([], 2, 25, 0);

    var handler = new StubHttpMessageHandler((req, _) =>
    {
      capturedUri = req.RequestUri;
      return Task.FromResult(JsonResponse(HttpStatusCode.OK, page));
    });

    var client = CreateClient(handler, CreateAuthenticatedStore("Analyst"));

    var result = await client.ListUsersAsync(new AdminUsersQueryFilter(
      Search: "maria@exemplo.com",
      Status: "Suspended",
      Role: "User",
      SubscriptionStatus: "Active",
      Provider: "Stripe",
      Page: 2,
      PageSize: 25));

    Assert.True(result.IsSuccess);
    Assert.NotNull(capturedUri);
    var query = capturedUri!.Query;
    Assert.Contains("search=maria%40exemplo.com", query);
    Assert.Contains("status=Suspended", query);
    Assert.Contains("role=User", query);
    Assert.Contains("subscriptionStatus=Active", query);
    Assert.Contains("provider=Stripe", query);
    Assert.Contains("page=2", query);
    Assert.Contains("pageSize=25", query);
  }

  [Fact]
  public async Task ExportLlmCsvAsync_retorna_bytes_e_nome_do_arquivo_do_ContentDisposition()
  {
    var csvText = "Id,OccurredAtUtc,TotalTokens\n1,2026-12-09T00:00:00Z,100\n";
    var handler = new StubHttpMessageHandler((_, _) =>
    {
      var response = new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new ByteArrayContent(Encoding.UTF8.GetBytes(csvText))
      };
      response.Content.Headers.ContentType = new MediaTypeHeaderValue("text/csv") { CharSet = "utf-8" };
      response.Content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment")
      {
        FileName = "llm-usage-2026.csv"
      };
      return Task.FromResult(response);
    });

    var client = CreateClient(handler, CreateAuthenticatedStore("Analyst"));
    var result = await client.ExportLlmCsvAsync(
      new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
      new DateTimeOffset(2026, 12, 9, 0, 0, 0, TimeSpan.Zero));

    Assert.True(result.IsSuccess);
    Assert.Equal("llm-usage-2026.csv", result.Value.FileName);
    Assert.Equal(csvText, Encoding.UTF8.GetString(result.Value.Content));
  }

  [Fact]
  public async Task Falha_de_rede_retorna_Result_ExternalFailure_sem_lancar_excecao()
  {
    var handler = new StubHttpMessageHandler((_, _) =>
      throw new HttpRequestException("Conexão recusada"));

    var client = CreateClient(handler, CreateAuthenticatedStore("Admin"));

    var result = await client.GetLlmOverviewAsync(null, null);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.ExternalFailure, result.Error.ErrorType);
    Assert.Equal("Backoffice.NetworkUnavailable", result.Error.Code);
  }

  [Fact]
  public async Task ReconcileUserSubscriptionAsync_envia_POST_com_motivo_e_retorna_resumo_atualizado()
  {
    var userId = Guid.NewGuid();
    var expected = new AdminSubscriptionSummaryModel(
      Guid.NewGuid(),
      true,
      "liturg_anual",
      "Active",
      "Stripe",
      "sub_reconciled_99",
      new DateTimeOffset(2027, 12, 10, 0, 0, 0, TimeSpan.Zero),
      new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));

    HttpRequestMessage? captured = null;
    string? capturedBody = null;
    var handler = new StubHttpMessageHandler(async (req, ct) =>
    {
      captured = req;
      capturedBody = req.Content is null ? null : await req.Content.ReadAsStringAsync(ct);
      return JsonResponse(HttpStatusCode.OK, expected);
    });

    var client = CreateClient(handler, CreateAuthenticatedStore("Support"));
    var result = await client.ReconcileUserSubscriptionAsync(userId, "Chamado #777 reconciliação");

    Assert.True(result.IsSuccess);
    Assert.Equal("sub_reconciled_99", result.Value.ExternalSubscriptionId);
    Assert.NotNull(captured);
    Assert.Equal(HttpMethod.Post, captured!.Method);
    Assert.Equal($"/api/v1/admin/users/{userId:D}/subscription/reconcile", captured.RequestUri!.AbsolutePath);
    Assert.Contains("Chamado #777 reconcilia", capturedBody, StringComparison.Ordinal);
  }

  private static BackofficeApiClient CreateClient(HttpMessageHandler handler, IBackofficeSessionStore store) =>
    new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5001/") }, store);

  private static InMemoryBackofficeSessionStore CreateAuthenticatedStore(string role)
  {
    var store = new InMemoryBackofficeSessionStore();
    store.Set(new BackofficeSessionModel(
      "token-inicial",
      "refresh-inicial",
      900,
      new BackofficeOperatorModel(Guid.NewGuid(), "op@liturg.app", "Operador", role)));
    return store;
  }

  private static HttpResponseMessage JsonResponse<T>(HttpStatusCode status, T payload) =>
    new(status)
    {
      Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json")
    };

  internal sealed class StubHttpMessageHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      responder(request, cancellationToken);
  }

  internal sealed class InMemoryBackofficeSessionStore : IBackofficeSessionStore
  {
    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(AccessToken) && Operator is not null;
    public bool IsInitialized { get; private set; } = true;
    public string? AccessToken { get; private set; }
    public string? RefreshToken { get; private set; }
    public BackofficeOperatorModel? Operator { get; private set; }
    public event Action? Changed;

    public void Set(BackofficeSessionModel session)
    {
      AccessToken = session.AccessToken;
      RefreshToken = session.RefreshToken;
      Operator = session.Operator;
    }

    public Task InitializeAsync(CancellationToken ct = default)
    {
      IsInitialized = true;
      return Task.CompletedTask;
    }

    public Task SaveAsync(BackofficeSessionModel session, CancellationToken ct = default)
    {
      Set(session);
      Changed?.Invoke();
      return Task.CompletedTask;
    }

    public Task UpdateOperatorAsync(BackofficeOperatorModel operatorProfile, CancellationToken ct = default)
    {
      Operator = operatorProfile;
      Changed?.Invoke();
      return Task.CompletedTask;
    }

    public Task ClearAsync(CancellationToken ct = default)
    {
      AccessToken = null;
      RefreshToken = null;
      Operator = null;
      Changed?.Invoke();
      return Task.CompletedTask;
    }
  }
}
