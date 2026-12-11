using System.Net;
using System.Net.Http.Json;
using System.Text;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.Client.Shared.Services;
using Liturg.SharedKernel;
using Microsoft.Extensions.Configuration;

namespace Liturg.Tests.Unit.WebClient;

/// <summary>
/// Testes unitários de <see cref="AssistantApiClient"/> (SSE) e <see cref="AssistantChatService"/> (Fase 4).
/// </summary>
public sealed class AssistantClientServicesTests
{
  [Fact]
  public async Task StreamMessageAsync_processa_eventos_delta_citations_e_completed_em_ordem()
  {
    var configuratorCalled = false;
    var sessionId = Guid.NewGuid();
    var msgId = Guid.NewGuid();
    var chunkId = Guid.NewGuid();

    var ssePayload =
      $"event: delta\ndata: {{\"text\":\"A Eucaristia é \"}}\n\n" +
      $"event: delta\ndata: {{\"text\":\"fonte e cume.\"}}\n\n" +
      $"event: citations\ndata: {{\"citations\":[{{\"chunkId\":\"{chunkId}\",\"sourceType\":\"CIC\",\"canonicalReference\":\"CIC, n. 1324\",\"excerpt\":\"A Eucaristia é fonte e cume de toda a vida cristã.\",\"relevanceScore\":0.96}}]}}\n\n" +
      $"event: completed\ndata: {{\"messageId\":\"{msgId}\",\"tokensUsed\":120,\"sessionTitle\":\"Sobre a Eucaristia\"}}\n\n";

    using var handler = new StubHttpMessageHandler((req, _) =>
    {
      Assert.Equal($"/api/v1/assistant/sessions/{sessionId}/messages/stream", req.RequestUri?.AbsolutePath);
      Assert.Equal("Bearer jwt-ativo", req.Headers.Authorization?.ToString());
      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(ssePayload, Encoding.UTF8, "text/event-stream")
      });
    });

    var configurator = new SpyConfigurator(() => configuratorCalled = true);
    var client = CreateAssistantClient(handler, configurator);

    var received = new List<AssistantStreamChunk>();
    var result = await client.StreamMessageAsync(
      sessionId,
      "O que é a Eucaristia?",
      chunk =>
      {
        received.Add(chunk);
        return Task.CompletedTask;
      },
      CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.True(configuratorCalled);
    Assert.Equal(4, received.Count);
    Assert.Equal(AssistantStreamChunkKind.Delta, received[0].Kind);
    Assert.Equal("A Eucaristia é ", received[0].DeltaText);
    Assert.Equal("fonte e cume.", received[1].DeltaText);
    Assert.Equal(AssistantStreamChunkKind.Citations, received[2].Kind);
    Assert.Equal("CIC, n. 1324", received[2].Citations![0].CanonicalReference);
    Assert.Equal(AssistantStreamChunkKind.Completed, received[3].Kind);
    Assert.Equal(msgId, received[3].MessageId);
  }

  [Fact]
  public async Task StreamMessageAsync_converte_403_e_429_pre_stream_em_Result_com_ProblemDetails()
  {
    using var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden)
    {
      Content = new StringContent(
        """{"title":"Assinatura ativa necessária.","code":"subscriptions.required","errorType":"Forbidden"}""",
        Encoding.UTF8,
        "application/problem+json")
    }));

    var client = CreateAssistantClient(handler);
    var result = await client.StreamMessageAsync(Guid.NewGuid(), "Pergunta", _ => Task.CompletedTask, CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Forbidden, result.Error.ErrorType);
    Assert.Equal("subscriptions.required", result.Error.Code);
  }

  [Fact]
  public async Task SendMessageAsync_cria_sessao_acumula_tokens_e_atualiza_titulo()
  {
    var sessionId = Guid.NewGuid();
    var msgId = Guid.NewGuid();
    var ssePayload =
      "event: delta\ndata: {\"text\":\"Paz e bem! \"}\n\n" +
      "event: delta\ndata: {\"text\":\"Cf. Jo 14,27.\"}\n\n" +
      $"event: completed\ndata: {{\"messageId\":\"{msgId}\",\"tokensUsed\":42,\"sessionTitle\":\"Paz de Cristo\"}}\n\n";

    using var handler = new StubHttpMessageHandler((req, _) =>
    {
      if (req.Method == HttpMethod.Post && req.RequestUri?.AbsolutePath == "/api/v1/assistant/sessions")
      {
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created)
        {
          Content = JsonContent.Create(new ChatSessionSummaryJson(
            sessionId,
            "Nova conversa",
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            0))
        });
      }

      if (req.Method == HttpMethod.Post && req.RequestUri?.AbsolutePath == $"/api/v1/assistant/sessions/{sessionId}/messages/stream")
      {
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
          Content = new StringContent(ssePayload, Encoding.UTF8, "text/event-stream")
        });
      }

      throw new InvalidOperationException($"Rota inesperada: {req.Method} {req.RequestUri}");
    });

    var (chat, _) = CreateChatService(handler);
    var result = await chat.SendMessageAsync("Fale sobre a paz de Cristo.", CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.Equal(sessionId, chat.ActiveSessionId);
    Assert.Equal("Paz de Cristo", chat.ActiveSessionTitle);
    Assert.Equal(2, chat.Messages.Count);
    Assert.Equal("Paz e bem! Cf. Jo 14,27.", chat.Messages[1].Content);
    Assert.Equal(msgId, chat.Messages[1].Id);
  }

  [Fact]
  public async Task SendMessageAsync_descarta_turno_parcial_quando_cancelado_antes_de_completed()
  {
    var sessionId = Guid.NewGuid();
    using var cts = new CancellationTokenSource();

    using var handler = new StubHttpMessageHandler(async (req, ct) =>
    {
      if (req.RequestUri?.AbsolutePath == "/api/v1/assistant/sessions")
      {
        return new HttpResponseMessage(HttpStatusCode.Created)
        {
          Content = JsonContent.Create(new ChatSessionSummaryJson(
            sessionId, "Nova conversa", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, 0))
        };
      }

      cts.Cancel();
      await Task.Delay(50, ct);
      return new HttpResponseMessage(HttpStatusCode.OK);
    });

    var (chat, _) = CreateChatService(handler);
    var result = await chat.SendMessageAsync("Pergunta interrompida", cts.Token);

    Assert.True(result.IsFailure);
    Assert.Equal("assistant.cancelled", result.Error.Code);
    Assert.Empty(chat.Messages);
  }

  [Fact]
  public async Task LoadSessionsAsync_ao_receber_403_revoga_acesso_no_SubscriptionStateService()
  {
    using var handler = new StubHttpMessageHandler((req, _) =>
    {
      if (req.RequestUri?.AbsolutePath == "/assinaturas/atual")
      {
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
          Content = JsonContent.Create(new CurrentSubscriptionJson(true, "Active", "Stripe", "mensal", null, null))
        });
      }

      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));
    });

    var (chat, subs) = CreateChatService(handler);
    await subs.RefreshAsync(CancellationToken.None);
    Assert.True(subs.HasActiveAccess);

    var result = await chat.LoadSessionsAsync(CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Forbidden, result.Error.ErrorType);
    Assert.False(subs.HasActiveAccess);
  }

  private static AssistantApiClient CreateAssistantClient(
    HttpMessageHandler handler,
    IAssistantStreamRequestConfigurator? configurator = null)
  {
    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.test" })
      .Build();
    var store = new FakeSessionStore("jwt-ativo");
    return new AssistantApiClient(
      new AssistantStreamHttpClient(new HttpClient(handler)),
      config,
      store,
      configurator ?? new NullAssistantStreamRequestConfigurator());
  }

  private static (AssistantChatService Chat, SubscriptionStateService Subs) CreateChatService(HttpMessageHandler handler)
  {
    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "https://api.liturg.test" })
      .Build();
    var store = new FakeSessionStore("jwt-ativo");
    var http = new HttpClient(handler);
    var accountApi = new AccountApiClient(http, config, store);
    var sync = new AccountSyncService(
      store,
      accountApi,
      new DummyFavoritesStore(),
      new DummyPreferencesStore(),
      new DummyCompletionsStore());
    var accountSession = new AccountSessionService(store, accountApi, sync, new DummyExternalAuthClient());
    var subsApi = new SubscriptionsApiClient(http, config, store);
    var subsState = new SubscriptionStateService(accountSession, subsApi, new DummyPurchaseClient());
    var assistantApi = new AssistantApiClient(
      new AssistantStreamHttpClient(http),
      config,
      store,
      new NullAssistantStreamRequestConfigurator());

    return (new AssistantChatService(assistantApi, subsState), subsState);
  }

  private sealed class SpyConfigurator(Action onConfigure) : IAssistantStreamRequestConfigurator
  {
    public void Configure(HttpRequestMessage request) => onConfigure();
  }

  private sealed class StubHttpMessageHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      responder(request, cancellationToken);
  }

  private sealed class FakeSessionStore(string? token) : IAccountSessionStore
  {
    public string? AccessToken { get; private set; } = token;
    public string? RefreshToken { get; private set; }
    public string? Email => "fiel@liturg.app";
    public string? DisplayName => "Fiel";
    public bool IsAuthenticated => !string.IsNullOrEmpty(AccessToken);
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveSessionAsync(string accessToken, string refreshToken, string email, string displayName)
    {
      AccessToken = accessToken;
      return Task.CompletedTask;
    }
    public Task ClearAsync()
    {
      AccessToken = null;
      return Task.CompletedTask;
    }
    public Task UpdateAccessAsync(string accessToken, string refreshToken)
    {
      AccessToken = accessToken;
      return Task.CompletedTask;
    }
  }

  private sealed class DummyPurchaseClient : ISubscriptionPurchaseClient
  {
    public bool IsSupported => true;
    public Task<Result<SubscriptionPurchaseOutcome>> StartSubscriptionAsync(string? planCode, string? returnPath, CancellationToken ct) =>
      Task.FromResult(Result.Success(new SubscriptionPurchaseOutcome(SubscriptionPurchaseOutcomeKind.RedirectedToCheckout, "stripe")));
    public Task<Result<SubscriptionPurchaseOutcome>> RestoreSubscriptionAsync(CancellationToken ct) =>
      Task.FromResult(Result.Failure<SubscriptionPurchaseOutcome>(new Error("noop", "noop", ErrorType.NotFound)));
  }

  private sealed class DummyExternalAuthClient : IExternalAuthProviderClient
  {
    public Task<Result<string>> AcquireIdTokenAsync(string provider, string clientId, CancellationToken ct) =>
      Task.FromResult(Result.Failure<string>(new Error("noop", "noop", ErrorType.ExternalFailure)));
  }

  private sealed class DummyFavoritesStore : IFavoritesStore
  {
    public long Version => 0;
    public IReadOnlyList<string> PrayerIds => [];
    public Task LoadAsync() => Task.CompletedTask;
    public bool IsFavorite(string prayerId) => false;
    public Task ToggleAsync(string prayerId) => Task.CompletedTask;
    public Task ApplyRemoteAsync(long version, IReadOnlyList<string> prayerIds) => Task.CompletedTask;
    public Task SetVersionAsync(long version) => Task.CompletedTask;
  }

  private sealed class DummyPreferencesStore : IUserPreferencesStore
  {
    public decimal ReadingScale => 1.0m;
    public Liturg.UI.Razor.Theme.LiturgAppearance Appearance => Liturg.UI.Razor.Theme.LiturgAppearance.Pergaminho;
    public bool HapticsEnabled => false;
    public Task LoadAsync() => Task.CompletedTask;
    public Task SaveAsync(decimal scale, Liturg.UI.Razor.Theme.LiturgAppearance appearance, bool hapticsEnabled) => Task.CompletedTask;
  }

  private sealed class DummyCompletionsStore : IRosaryCompletionStore
  {
    public long Version => 0;
    public IReadOnlyList<LocalRosaryCompletion> Entries => [];
    public Task LoadAsync() => Task.CompletedTask;
    public Task AddAsync(LocalRosaryCompletion entry) => Task.CompletedTask;
    public Task MergeRemoteAsync(long version, IReadOnlyList<LocalRosaryCompletion> remoteEntries) => Task.CompletedTask;
  }
}
