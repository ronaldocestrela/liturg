using System.Runtime.CompilerServices;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Contracts;
using Liturg.Modules.Audio.Domain.Entities;
using Liturg.Modules.Liturgy.Application;
using Liturg.Modules.Liturgy.Domain;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using AiChatMessage = Microsoft.Extensions.AI.ChatMessage;
using AiChatRole = Microsoft.Extensions.AI.ChatRole;

namespace Liturg.Tests.Integration.Infrastructure;

/// <summary>
/// Fábrica do host com SQL e substituições opcionais de integração externa.
/// </summary>
public sealed class LiturgWebApplicationFactory : WebApplicationFactory<Program>
{
  private readonly SqlServerFixture _sql;
  private readonly int? _permitLimitOverride;
  private readonly IReadOnlyDictionary<string, string?>? _settingsOverrides;

  public LiturgWebApplicationFactory(
    SqlServerFixture sql,
    int? permitLimitOverride = null,
    IReadOnlyDictionary<string, string?>? settingsOverrides = null)
  {
    _sql = sql;
    _permitLimitOverride = permitLimitOverride;
    _settingsOverrides = settingsOverrides;
  }

  public TestLiveLiturgyState LiveState { get; } = new();

  /// <summary>
  /// Segredo de webhook Stripe configurado no ambiente de integração.
  /// </summary>
  public const string IntegrationStripeWebhookSecret = "whsec_integration_test_secret";

  /// <summary>
  /// Estado configurável do verificador de recibos de assinatura nos testes de integração.
  /// </summary>
  public TestSubscriptionReceiptState ReceiptState { get; } = new();

  /// <summary>
  /// Estado configurável do gateway de checkout de assinatura nos testes de integração.
  /// </summary>
  public TestPaymentCheckoutState CheckoutState { get; } = new();

  /// <summary>
  /// Estado configurável do gateway do portal do assinante nos testes de integração.
  /// </summary>
  public TestPaymentCustomerPortalState PortalState { get; } = new();

  /// <summary>
  /// Estado configurável do gateway de reconciliação de assinatura nos testes de integração.
  /// </summary>
  public TestSubscriptionReconciliationState ReconciliationState { get; } = new();

  /// <summary>
  /// Estado configurável do enriquecedor de webhooks de cobrança/disputa nos testes de integração.
  /// </summary>
  public TestSubscriptionWebhookEnricherState WebhookEnricherState { get; } = new();

  /// <summary>
  /// Estado configurável do cliente de chat do Assistente nos testes de integração.
  /// </summary>
  public TestAssistantChatState AssistantChatState { get; } = new();

  /// <summary>
  /// Estado configurável do gerador de embeddings do Assistente nos testes de integração.
  /// </summary>
  public TestAssistantEmbeddingState AssistantEmbeddingState { get; } = new();

  /// <summary>
  /// Estado configurável do provedor TTS (ElevenLabs) nos testes de integração do módulo <c>Audio</c>.
  /// </summary>
  public TestAudioTtsState AudioTtsState { get; } = new();

  /// <summary>
  /// Estado configurável do armazenamento S3/MinIO nos testes de integração do módulo <c>Audio</c>.
  /// </summary>
  public TestAudioStorageState AudioStorageState { get; } = new();

  protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
  {
    builder.UseEnvironment("IntegrationTesting");
    builder.UseSetting("ConnectionStrings:Liturg", _sql.ConnectionString);
    builder.UseSetting("Account:Jwt:SigningKey", "liturg-integration-signing-key-32chars!");
    builder.UseSetting("Backoffice:Jwt:SigningKey", "liturg-backoffice-integration-key-32c!");
    builder.UseSetting("Cors:BackofficeAllowedOrigins:0", "https://admin.liturg.test");
    builder.UseSetting("Account:External:Google:Enabled", "true");
    builder.UseSetting("Account:External:Microsoft:Enabled", "true");
    builder.UseSetting("Account:External:Apple:Enabled", "true");
    builder.UseSetting("Subscriptions:WebPublicUrl", "https://liturg.test");
    builder.UseSetting("Subscriptions:Stripe:Enabled", "true");
    builder.UseSetting("Subscriptions:Stripe:WebhookSecret", IntegrationStripeWebhookSecret);
    builder.UseSetting("Subscriptions:Stripe:PriceMonthly", "price_int_mensal");
    builder.UseSetting("Subscriptions:Stripe:PriceAnnual", "price_int_anual");
    builder.UseSetting("Assistant:Ai:Provider", "integration-fake");
    builder.UseSetting("Assistant:Ai:ChatModel", "fake-chat-model");
    builder.UseSetting("Assistant:Ai:EmbeddingModel", "fake-embedding-model");
    builder.UseSetting("Audio:ElevenLabs:VoiceId", "voice-int-test");
    builder.UseSetting("Audio:ElevenLabs:ModelId", AudioModule.DefaultModelId);
    builder.UseSetting("Audio:Minio:PublicEndpoint", "https://media.liturg.test");
    builder.UseSetting("Audio:Minio:BucketName", AudioModule.DefaultBucketName);
    builder.UseSetting("Audio:DailyPrewarm:Enabled", "false");

    if (_permitLimitOverride is not null)
    {
      builder.UseSetting("RateLimiting:PermitLimit", _permitLimitOverride.Value.ToString());
    }

    if (_settingsOverrides is not null)
    {
      foreach (var (key, value) in _settingsOverrides)
      {
        builder.UseSetting(key, value);
      }
    }

    builder.ConfigureServices(services =>
    {
      services.RemoveAll<ILiveLiturgyGateway>();
      services.AddSingleton(LiveState);
      services.AddSingleton<ILiveLiturgyGateway, TestLiveLiturgyGateway>();

      services.RemoveAll<ISubscriptionReceiptVerifier>();
      services.AddSingleton(ReceiptState);
      services.AddSingleton<ISubscriptionReceiptVerifier, TestSubscriptionReceiptVerifier>();

      services.RemoveAll<IPaymentCheckoutGateway>();
      services.AddSingleton(CheckoutState);
      services.AddSingleton<IPaymentCheckoutGateway, TestPaymentCheckoutGateway>();

      services.RemoveAll<IPaymentCustomerPortalGateway>();
      services.AddSingleton(PortalState);
      services.AddSingleton<IPaymentCustomerPortalGateway, TestPaymentCustomerPortalGateway>();

      services.RemoveAll<ISubscriptionReconciliationGateway>();
      services.AddSingleton(ReconciliationState);
      services.AddSingleton<ISubscriptionReconciliationGateway, TestSubscriptionReconciliationGateway>();

      services.RemoveAll<ISubscriptionWebhookEnricher>();
      services.AddSingleton(WebhookEnricherState);
      services.AddSingleton<ISubscriptionWebhookEnricher, TestSubscriptionWebhookEnricher>();

      services.RemoveAll<IChatClient>();
      services.AddSingleton(AssistantChatState);
      services.AddSingleton<IChatClient, TestAssistantChatClient>();

      services.RemoveAll<IEmbeddingGenerator<string, Embedding<float>>>();
      services.AddSingleton(AssistantEmbeddingState);
      services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>, TestAssistantEmbeddingGenerator>();

      services.RemoveAll<ITextToSpeechProvider>();
      services.AddSingleton(AudioTtsState);
      services.AddSingleton<ITextToSpeechProvider, TestAudioTtsProvider>();

      services.RemoveAll<IAudioObjectStorage>();
      services.AddSingleton(AudioStorageState);
      services.AddSingleton<IAudioObjectStorage, TestAudioObjectStorage>();
    });
  }

  /// <summary>
  /// Estado configurável da fonte ao vivo nos testes.
  /// </summary>
  public sealed class TestLiveLiturgyState
  {
    /// <summary>
    /// Próximo resultado devolvido pelo gateway falso.
    /// </summary>
    public Result<LiveLiturgyPayload> Next { get; set; } = Result.Failure<LiveLiturgyPayload>(
      new Error("liturgy.not_configured", "não configurado", ErrorType.ExternalFailure));
  }

  private sealed class TestLiveLiturgyGateway(TestLiveLiturgyState state) : ILiveLiturgyGateway
  {
    public Task<Result<LiveLiturgyPayload>> FetchAsync(DateOnly date, CancellationToken cancellationToken) =>
      Task.FromResult(state.Next);
  }

  /// <summary>
  /// Estado configurável da verificação de recibos de assinatura nos testes de integração.
  /// </summary>
  public sealed class TestSubscriptionReceiptState
  {
    /// <summary>
    /// Próximo resultado devolvido pelo verificador falso de recibos.
    /// </summary>
    public Result<VerifiedSubscriptionReceipt> Next { get; set; } =
      Result.Failure<VerifiedSubscriptionReceipt>(SubscriptionErrors.ProviderUnavailable);
  }

  private sealed class TestSubscriptionReceiptVerifier(TestSubscriptionReceiptState state) : ISubscriptionReceiptVerifier
  {
    public Task<Result<VerifiedSubscriptionReceipt>> VerifyAsync(
      SubscriptionProvider provider,
      ReceiptToken receiptToken,
      string? productId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(state.Next);
  }

  /// <summary>
  /// Estado configurável do gateway de checkout de assinatura nos testes de integração.
  /// </summary>
  public sealed class TestPaymentCheckoutState
  {
    /// <summary>
    /// Última requisição recebida pelo gateway falso.
    /// </summary>
    public CreateSubscriptionCheckoutRequest? LastRequest { get; set; }

    /// <summary>
    /// Próximo resultado devolvido pelo gateway falso de checkout.
    /// </summary>
    public Func<CreateSubscriptionCheckoutRequest, Result<PaymentCheckoutSessionResult>> Responder { get; set; } =
      request =>
      {
        var customerId = request.ExistingExternalCustomerId
          ?? ExternalCustomerId.Create($"cus_int_{request.UserId:N}").Value;
        var sessionId = $"cs_int_{Guid.NewGuid():N}";
        return Result.Success(new PaymentCheckoutSessionResult(
          SubscriptionProvider.Stripe,
          sessionId,
          CheckoutSessionUrl.Create($"https://checkout.stripe.com/c/pay/{sessionId}").Value,
          customerId));
      };
  }

  private sealed class TestPaymentCheckoutGateway(TestPaymentCheckoutState state) : IPaymentCheckoutGateway
  {
    public Task<Result<PaymentCheckoutSessionResult>> CreateSubscriptionCheckoutAsync(
      CreateSubscriptionCheckoutRequest request,
      CancellationToken cancellationToken = default)
    {
      state.LastRequest = request;
      return Task.FromResult(state.Responder(request));
    }
  }

  /// <summary>
  /// Estado configurável do gateway do portal do assinante nos testes de integração.
  /// </summary>
  public sealed class TestPaymentCustomerPortalState
  {
    /// <summary>
    /// Última requisição recebida pelo gateway falso de portal.
    /// </summary>
    public CreateCustomerPortalSessionRequest? LastRequest { get; set; }

    /// <summary>
    /// Próximo resultado devolvido pelo gateway falso de portal.
    /// </summary>
    public Func<CreateCustomerPortalSessionRequest, Result<PaymentCustomerPortalSessionResult>> Responder { get; set; } =
      request => Result.Success(new PaymentCustomerPortalSessionResult(
        SubscriptionProvider.Stripe,
        BillingPortalUrl.Create($"https://billing.stripe.com/p/session/{request.ExternalCustomerId.Value}").Value));
  }

  private sealed class TestPaymentCustomerPortalGateway(TestPaymentCustomerPortalState state)
    : IPaymentCustomerPortalGateway
  {
    public Task<Result<PaymentCustomerPortalSessionResult>> CreatePortalSessionAsync(
      CreateCustomerPortalSessionRequest request,
      CancellationToken cancellationToken = default)
    {
      state.LastRequest = request;
      return Task.FromResult(state.Responder(request));
    }
  }

  /// <summary>
  /// Estado configurável do gateway de reconciliação de assinaturas nos testes de integração.
  /// </summary>
  public sealed class TestSubscriptionReconciliationState
  {
    /// <summary>
    /// Próximo resultado retornado ao consultar uma assinatura externa.
    /// </summary>
    public Result<ReconciledSubscriptionSnapshot> Next { get; set; } =
      Result.Failure<ReconciledSubscriptionSnapshot>(SubscriptionErrors.ProviderUnavailable);
  }

  private sealed class TestSubscriptionReconciliationGateway(TestSubscriptionReconciliationState state)
    : ISubscriptionReconciliationGateway
  {
    public Task<Result<ReconciledSubscriptionSnapshot>> FetchSubscriptionAsync(
      SubscriptionProvider provider,
      ExternalSubscriptionId externalSubscriptionId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(state.Next);
  }

  /// <summary>
  /// Estado configurável do enriquecedor de webhooks de cobrança/disputa nos testes de integração.
  /// </summary>
  public sealed class TestSubscriptionWebhookEnricherState
  {
    /// <summary>
    /// Próximo resultado retornado ao resolver contexto de cobrança ou disputa.
    /// </summary>
    public Result<ResolvedWebhookChargeContext> Next { get; set; } =
      Result.Success(new ResolvedWebhookChargeContext(null, null));
  }

  private sealed class TestSubscriptionWebhookEnricher(TestSubscriptionWebhookEnricherState state)
    : ISubscriptionWebhookEnricher
  {
    public Task<Result<ResolvedWebhookChargeContext>> ResolveChargeContextAsync(
      SubscriptionProvider provider,
      string? externalInvoiceId,
      string? externalChargeId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(state.Next);
  }

  /// <summary>
  /// Estado configurável do cliente de chat falso nos testes de integração do Assistente.
  /// </summary>
  public sealed class TestAssistantChatState
  {
    /// <summary>
    /// Fragmentos emitidos em streaming na próxima chamada ao Assistente.
    /// </summary>
    public IReadOnlyList<string> StreamChunks { get; set; } =
      ["A Eucaristia é ", "fonte e cume de toda a vida cristã (cf. CIC, n. 1324)."];

    /// <summary>
    /// Total de tokens reportados ao final do stream.
    /// </summary>
    public long TotalTokens { get; set; } = 140;

    /// <summary>
    /// Atraso opcional entre fragmentos para testar cancelamento cooperativo.
    /// </summary>
    public TimeSpan DelayPerChunk { get; set; } = TimeSpan.Zero;
  }

  /// <summary>
  /// Estado configurável do gerador de embeddings falso nos testes de integração do Assistente.
  /// </summary>
  public sealed class TestAssistantEmbeddingState
  {
    /// <summary>
    /// Dimensão do vetor gerado (padrão 1536 conforme ADR-0033).
    /// </summary>
    public int Dimensions { get; set; } = 1536;

    /// <summary>
    /// Índice ativo do vetor unitário gerado.
    /// </summary>
    public int HotIndex { get; set; } = 0;
  }

  private sealed class TestAssistantChatClient(TestAssistantChatState state) : IChatClient
  {
    public Task<ChatResponse> GetResponseAsync(
      IEnumerable<AiChatMessage> messages,
      ChatOptions? options = null,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(new ChatResponse(new AiChatMessage(AiChatRole.Assistant, messages.LastOrDefault()?.Text ?? "consulta")));

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
      IEnumerable<AiChatMessage> messages,
      ChatOptions? options = null,
      [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
      foreach (var chunk in state.StreamChunks)
      {
        cancellationToken.ThrowIfCancellationRequested();
        if (state.DelayPerChunk > TimeSpan.Zero)
        {
          await Task.Delay(state.DelayPerChunk, cancellationToken);
        }

        yield return new ChatResponseUpdate(AiChatRole.Assistant, chunk);
      }

      yield return new ChatResponseUpdate
      {
        Contents = [new UsageContent(new UsageDetails { TotalTokenCount = state.TotalTokens })]
      };
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
  }

  private sealed class TestAssistantEmbeddingGenerator(TestAssistantEmbeddingState state) : IEmbeddingGenerator<string, Embedding<float>>
  {
    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
      IEnumerable<string> values,
      EmbeddingGenerationOptions? options = null,
      CancellationToken cancellationToken = default)
    {
      var dims = options?.Dimensions ?? state.Dimensions;
      var items = values.Select(_ =>
      {
        var vector = new float[dims];
        var idx = Math.Clamp(state.HotIndex, 0, dims - 1);
        vector[idx] = 1.0f;
        return new Embedding<float>(vector);
      }).ToList();

      return Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(items));
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
  }

  /// <summary>
  /// Estado configurável do provedor TTS falso nos testes de integração do módulo <c>Audio</c>.
  /// </summary>
  public sealed class TestAudioTtsState
  {
    private int _callCount;

    /// <summary>
    /// Quantidade total de chamadas realizadas ao provedor TTS.
    /// </summary>
    public int CallCount => Volatile.Read(ref _callCount);

    /// <summary>
    /// Atraso artificial opcional para testar concorrência single-flight.
    /// </summary>
    public TimeSpan ArtificialDelay { get; set; } = TimeSpan.Zero;

    /// <summary>
    /// Erro opcional retornado na próxima chamada.
    /// </summary>
    public Error? NextFailure { get; set; }

    internal void IncrementCalls() => Interlocked.Increment(ref _callCount);
  }

  /// <summary>
  /// Estado configurável do armazenamento S3/MinIO falso nos testes de integração do módulo <c>Audio</c>.
  /// </summary>
  public sealed class TestAudioStorageState
  {
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> _objects = new();

    /// <summary>
    /// Objetos armazenados em memória durante o teste.
    /// </summary>
    public IReadOnlyDictionary<string, byte[]> Objects => _objects;

    internal void Put(string key, byte[] bytes) => _objects[key] = bytes;
    internal bool Contains(string key) => _objects.ContainsKey(key);
    internal void Remove(string key) => _objects.TryRemove(key, out _);
  }

  private sealed class TestAudioTtsProvider(TestAudioTtsState state) : ITextToSpeechProvider
  {
    public string ProviderName => "ElevenLabs";

    public async Task<Result<TtsSynthesisResult>> SynthesizeAsync(
      TtsSynthesisRequest request,
      CancellationToken cancellationToken = default)
    {
      state.IncrementCalls();
      if (state.ArtificialDelay > TimeSpan.Zero)
      {
        await Task.Delay(state.ArtificialDelay, cancellationToken);
      }

      if (state.NextFailure.HasValue)
      {
        return Result.Failure<TtsSynthesisResult>(state.NextFailure.Value);
      }

      var bytes = new byte[] { 0xFF, 0xFB, 0x50, 0x00, 0x11, 0x22, 0x33, 0x44 };
      return Result.Success(new TtsSynthesisResult(
        AudioBytes: bytes,
        MimeType: AudioTrack.DefaultMimeType,
        DurationSeconds: 24,
        FileSizeBytes: bytes.LongLength,
        CharacterCount: request.NormalizedText.Length,
        ProviderName: ProviderName,
        VoiceId: request.VoiceId ?? "voice-int-test",
        ModelId: request.ModelId ?? AudioModule.DefaultModelId));
    }
  }

  private sealed class TestAudioObjectStorage(TestAudioStorageState state) : IAudioObjectStorage
  {
    public async Task<Result> UploadAsync(
      string objectKey,
      Stream content,
      string contentType,
      CancellationToken cancellationToken = default)
    {
      using var ms = new MemoryStream();
      await content.CopyToAsync(ms, cancellationToken);
      state.Put(objectKey, ms.ToArray());
      return Result.Success();
    }

    public Task<Result<bool>> ExistsAsync(string objectKey, CancellationToken cancellationToken = default) =>
      Task.FromResult(Result.Success(state.Contains(objectKey)));

    public Task<Result> DeleteAsync(string objectKey, CancellationToken cancellationToken = default)
    {
      state.Remove(objectKey);
      return Task.FromResult(Result.Success());
    }

    public Task<Result<PresignedAudioUrl>> GetPresignedReadUrlAsync(
      string objectKey,
      TimeSpan? ttl = null,
      CancellationToken cancellationToken = default)
    {
      var expires = DateTimeOffset.UtcNow.Add(ttl ?? TimeSpan.FromMinutes(15));
      var url = $"https://media.liturg.test/{AudioModule.DefaultBucketName}/{objectKey}?X-Amz-Signature=inttest";
      return Task.FromResult(Result.Success(new PresignedAudioUrl(url, expires)));
    }
  }
}