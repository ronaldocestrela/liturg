using System.Runtime.CompilerServices;
using System.Text;
using Liturg.Modules.Assistant.Application.Knowledge;
using Liturg.Modules.Assistant.Application.Observability;
using Liturg.Modules.Assistant.Application.Options;
using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.SharedKernel;
using Microsoft.Extensions.AI;
using AiChatMessage = Microsoft.Extensions.AI.ChatMessage;
using AiChatRole = Microsoft.Extensions.AI.ChatRole;

namespace Liturg.Modules.Assistant.Application.Chat;

/// <summary>
/// Contexto validado antes da abertura do stream SSE (ADR-0035, ADR-0038 e ADR-0040).
/// </summary>
/// <param name="Session">Sessão conversacional carregada e verificada para o assinante.</param>
/// <param name="SanitizedQuestion">Pergunta sanitizada do assinante.</param>
/// <param name="DailyMessagesBeforeRequest">Contagem diária de mensagens concluídas antes desta requisição.</param>
/// <param name="MonthlyTokensBeforeRequest">Total mensal de tokens consumidos antes desta requisição.</param>
public sealed record PreparedAssistantReply(
  ChatSession Session,
  string SanitizedQuestion,
  int DailyMessagesBeforeRequest = 0,
  long MonthlyTokensBeforeRequest = 0);

/// <summary>
/// Orquestrador RAG conversacional em duas fases (validação pré-stream + geração progressiva SSE),
/// com guarda-corpos contra prompt injection, telemetria nativa e controle de custos (ADRs 0032, 0034, 0035, 0038 e 0040).
/// </summary>
public sealed class StreamAssistantReplyQuery(
  ISubscriptionAccessService subscriptionAccessService,
  IChatSessionRepository sessionRepository,
  SearchKnowledgeQuery searchKnowledgeQuery,
  IChatClient chatClient,
  AssistantAiOptions options,
  TimeProvider timeProvider,
  AssistantTelemetry? telemetry = null,
  IAssistantObservabilityLogger? observabilityLogger = null,
  ILlmUsageEventRepository? usageEventRepository = null,
  IAssistantQuotaOverrideRepository? quotaOverrideRepository = null)
{
  private readonly IAssistantObservabilityLogger _logger = observabilityLogger ?? NullAssistantObservabilityLogger.Instance;

  /// <summary>
  /// Fase 1 (pré-stream): valida assinatura ativa, sanitiza a pergunta, avalia prompt injection, carrega a sessão e verifica cotas diária e mensal.
  /// Falhas retornam <see cref="Result{T}"/> para tradução em <c>ProblemDetails</c> antes de abrir o stream HTTP.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="sessionId">Identificador da sessão conversacional.</param>
  /// <param name="question">Pergunta enviada pelo assinante.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com o contexto pronto para streaming ou erro previsível.</returns>
  public async Task<Result<PreparedAssistantReply>> PrepareAsync(
    Guid userId,
    Guid sessionId,
    string? question,
    CancellationToken cancellationToken = default)
  {
    if (userId == Guid.Empty)
    {
      return Result.Failure<PreparedAssistantReply>(ChatErrors.InvalidUserId);
    }

    // 1. Validação de assinatura ativa (defesa em profundidade além da política HTTP).
    var accessResult = await subscriptionAccessService.HasActiveSubscriptionAsync(userId, cancellationToken);
    if (accessResult.IsFailure)
    {
      return Result.Failure<PreparedAssistantReply>(accessResult.Error);
    }

    if (!accessResult.Value.HasActiveAccess)
    {
      telemetry?.RecordRequest(LlmUsageOutcomes.RejectedSubscription);
      await TryRecordUsageEventAsync(
        userId: userId,
        sessionId: sessionId,
        outcome: LlmUsageOutcomes.RejectedSubscription,
        errorCode: ChatErrors.InactiveSubscription.Code,
        cancellationToken: cancellationToken);
      return Result.Failure<PreparedAssistantReply>(ChatErrors.InactiveSubscription);
    }

    // 2. Sanitização e validação de tamanho da pergunta.
    var sanitizedResult = AssistantPromptBuilder.SanitizeAndValidateQuestion(question, options.MaxQuestionLength);
    if (sanitizedResult.IsFailure)
    {
      return Result.Failure<PreparedAssistantReply>(sanitizedResult.Error);
    }

    // 3. Guarda determinística contra prompt injection antes de qualquer consumo de embeddings/LLM (ADR-0040).
    if (options.EnablePromptInjectionGuard)
    {
      var injectionResult = PromptInjectionGuard.Evaluate(sanitizedResult.Value);
      if (injectionResult.IsFailure)
      {
        telemetry?.RecordGuardrailBlocked("prompt_injection");
        telemetry?.RecordRequest(LlmUsageOutcomes.RejectedInjection);
        _logger.LogGuardrailBlocked(userId, sessionId, "prompt_injection");
        await TryRecordUsageEventAsync(
          userId: userId,
          sessionId: sessionId,
          outcome: LlmUsageOutcomes.RejectedInjection,
          errorCode: injectionResult.Error.Code,
          cancellationToken: cancellationToken);
        return Result.Failure<PreparedAssistantReply>(injectionResult.Error);
      }
    }

    if (sessionId == Guid.Empty)
    {
      return Result.Failure<PreparedAssistantReply>(ChatErrors.SessionNotFound);
    }

    // 4. Carregamento e validação de posse da sessão.
    var sessionResult = await sessionRepository.GetByIdWithMessagesAsync(sessionId, userId, cancellationToken);
    if (sessionResult.IsFailure)
    {
      return Result.Failure<PreparedAssistantReply>(sessionResult.Error);
    }

    if (sessionResult.Value is null || !sessionResult.Value.BelongsTo(userId))
    {
      return Result.Failure<PreparedAssistantReply>(ChatErrors.SessionNotFound);
    }

    // 5. Verificação de cotas diária (mensagens) e mensal (tokens) por assinante.
    var nowUtc = timeProvider.GetUtcNow();
    var dayStartUtc = new DateTimeOffset(nowUtc.Year, nowUtc.Month, nowUtc.Day, 0, 0, 0, TimeSpan.Zero);
    var monthStartUtc = new DateTimeOffset(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, TimeSpan.Zero);

    var usageResult = await sessionRepository.GetUsageSummaryAsync(userId, dayStartUtc, monthStartUtc, cancellationToken);
    if (usageResult.IsFailure)
    {
      return Result.Failure<PreparedAssistantReply>(usageResult.Error);
    }

    var effectiveDailyQuota = options.DailyMessageQuotaPerUser;
    var effectiveMonthlyQuota = options.MonthlyTokenQuotaPerUser;
    if (quotaOverrideRepository is not null)
    {
      var overrideResult = await quotaOverrideRepository.GetByUserIdAsync(userId, cancellationToken);
      if (overrideResult.IsSuccess
          && overrideResult.Value is { } quotaOverride
          && quotaOverride.IsActiveAt(nowUtc))
      {
        effectiveDailyQuota = quotaOverride.DailyMessageQuota ?? effectiveDailyQuota;
        effectiveMonthlyQuota = quotaOverride.MonthlyTokenQuota ?? effectiveMonthlyQuota;
      }
    }

    if (effectiveDailyQuota > 0
        && usageResult.Value.DailyMessageCount >= effectiveDailyQuota)
    {
      telemetry?.RecordRequest(LlmUsageOutcomes.RejectedQuota);
      await TryRecordUsageEventAsync(
        userId: userId,
        sessionId: sessionId,
        outcome: LlmUsageOutcomes.RejectedQuota,
        errorCode: ChatErrors.DailyMessageQuotaExceeded.Code,
        cancellationToken: cancellationToken);
      return Result.Failure<PreparedAssistantReply>(ChatErrors.DailyMessageQuotaExceeded);
    }

    if (effectiveMonthlyQuota > 0
        && usageResult.Value.MonthlyTokensUsed >= effectiveMonthlyQuota)
    {
      telemetry?.RecordRequest(LlmUsageOutcomes.RejectedQuota);
      await TryRecordUsageEventAsync(
        userId: userId,
        sessionId: sessionId,
        outcome: LlmUsageOutcomes.RejectedQuota,
        errorCode: ChatErrors.MonthlyTokenQuotaExceeded.Code,
        cancellationToken: cancellationToken);
      return Result.Failure<PreparedAssistantReply>(ChatErrors.MonthlyTokenQuotaExceeded);
    }

    return Result.Success(
      new PreparedAssistantReply(
        sessionResult.Value,
        sanitizedResult.Value,
        usageResult.Value.DailyMessageCount,
        usageResult.Value.MonthlyTokensUsed));
  }

  /// <summary>
  /// Fase 2 (stream): executa reescrita opcional de consulta, busca híbrida, geração progressiva via <see cref="IChatClient"/>,
  /// verificação de citações, telemetria de latência/custos e persistência exclusiva de respostas concluídas.
  /// </summary>
  /// <param name="prepared">Contexto validado produzido por <see cref="PrepareAsync"/>.</param>
  /// <param name="cancellationToken">Token de cancelamento propagado do <c>HttpContext.RequestAborted</c>.</param>
  /// <returns>Sequência assíncrona de eventos SSE (<c>delta</c>, <c>citations</c>, <c>completed</c> ou <c>error</c>).</returns>
  public async IAsyncEnumerable<AssistantStreamEvent> StreamAsync(
    PreparedAssistantReply prepared,
    [EnumeratorCancellation] CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(prepared);

    var streamStartedAt = timeProvider.GetTimestamp();
    var session = prepared.Session;
    var question = prepared.SanitizedQuestion;
    var recentHistory = TakeRecentHistory(session.Messages, options.MaxHistoryMessages);

    // 1. Classificação de escopo e expansão doutrinária em multi-consulta (inclusive na 1ª mensagem).
    var expansion = new QueryExpansionResult(true, [question]);
    var expansionInputTokens = 0;
    var expansionOutputTokens = 0;
    if (options.EnableQueryRewrite)
    {
      (expansion, expansionInputTokens, expansionOutputTokens) = await TryExpandQueryAsync(
        question,
        recentHistory,
        cancellationToken);
    }

    var expansionTotalTokens = expansionInputTokens + expansionOutputTokens;

    // Curto-circuito caridoso para perguntas claramente fora do escopo (sem desperdiçar busca vetorial nem geração principal).
    if (!expansion.IsInScope)
    {
      var refusal = AssistantPromptBuilder.OutOfScopeRefusalMessage;
      yield return AssistantStreamEvent.FromDelta(refusal);

      var refusalPersist = await PersistCompletedExchangeAsync(
        session,
        question,
        refusal,
        [],
        tokensUsed: expansionTotalTokens,
        cancellationToken);

      var refusalCostUsd = AssistantCostEstimator.EstimateUsd(
        expansionInputTokens,
        expansionOutputTokens,
        0,
        options.InputCostPerMillionTokensUsd,
        options.OutputCostPerMillionTokensUsd,
        options.EmbeddingCostPerMillionTokensUsd);

      if (refusalPersist.IsFailure)
      {
        var totalMsPersistFail = timeProvider.GetElapsedTime(streamStartedAt).TotalMilliseconds;
        telemetry?.RecordRequest(LlmUsageOutcomes.ProviderError);
        await TryRecordUsageEventAsync(
          userId: session.UserId,
          sessionId: session.Id,
          outcome: LlmUsageOutcomes.ProviderError,
          inputTokens: expansionInputTokens,
          outputTokens: expansionOutputTokens,
          totalTokens: expansionTotalTokens,
          estimatedCostUsd: refusalCostUsd,
          totalMs: totalMsPersistFail,
          errorCode: refusalPersist.Error.Code,
          cancellationToken: cancellationToken);
        yield return AssistantStreamEvent.FromError(refusalPersist.Error.Code, refusalPersist.Error.Message);
        yield break;
      }

      var totalMsRefusal = timeProvider.GetElapsedTime(streamStartedAt).TotalMilliseconds;
      telemetry?.RecordTokensAndCost(expansionInputTokens, expansionOutputTokens, refusalCostUsd);
      telemetry?.RecordRequest(LlmUsageOutcomes.Abstention);
      telemetry?.RecordStreamDuration(totalMsRefusal, LlmUsageOutcomes.Abstention);
      _logger.LogRequestCompleted(
        session.UserId,
        session.Id,
        LlmUsageOutcomes.Abstention,
        retrievalMs: 0,
        ttftMs: null,
        totalMsRefusal,
        hitsCount: 0,
        inputTokens: expansionInputTokens,
        outputTokens: expansionOutputTokens,
        totalTokens: expansionTotalTokens,
        estimatedCostUsd: refusalCostUsd);

      await TryRecordUsageEventAsync(
        userId: session.UserId,
        sessionId: session.Id,
        outcome: LlmUsageOutcomes.Abstention,
        inputTokens: expansionInputTokens,
        outputTokens: expansionOutputTokens,
        totalTokens: expansionTotalTokens,
        estimatedCostUsd: refusalCostUsd,
        totalMs: totalMsRefusal,
        hitsCount: 0,
        cancellationToken: cancellationToken);

      yield return AssistantStreamEvent.FromCitations([]);
      yield return AssistantStreamEvent.FromCompleted(
        refusalPersist.Value.Id,
        expansionTotalTokens,
        session.Title);
      yield break;
    }

    var effectiveQueries = expansion.Queries.Count > 0 ? expansion.Queries : [question];

    // 2. Busca híbrida multi-consulta em lote único com dois limiares (forte e moderado).
    var retrievalStartedAt = timeProvider.GetTimestamp();
    var searchResult = await searchKnowledgeQuery.ExecuteMultiQueryAsync(
      effectiveQueries,
      cancellationToken: cancellationToken);
    var embeddingTokens = searchResult.IsSuccess ? Math.Max(0, searchResult.Value.EmbeddingTokensUsed) : 0;

    // Fallback seguro: se as consultas expandidas não encontraram nada e a pergunta original não estava no lote,
    // tenta novamente com a pergunta original para evitar bloqueio por expansão contaminada pelo histórico.
    var containsOriginalQuestion = effectiveQueries.Any(q =>
      string.Equals(q, question, StringComparison.OrdinalIgnoreCase));
    if (searchResult.IsSuccess
        && searchResult.Value.GroundingLevel == KnowledgeGroundingLevel.None
        && !containsOriginalQuestion)
    {
      var originalSearchResult = await searchKnowledgeQuery.ExecuteMultiQueryAsync(
        [question],
        cancellationToken: cancellationToken);

      if (originalSearchResult.IsSuccess)
      {
        embeddingTokens += Math.Max(0, originalSearchResult.Value.EmbeddingTokensUsed);
        if (originalSearchResult.Value.GroundingLevel != KnowledgeGroundingLevel.None)
        {
          searchResult = originalSearchResult;
        }
      }
    }

    var retrievalMs = timeProvider.GetElapsedTime(retrievalStartedAt).TotalMilliseconds;

    if (searchResult.IsFailure)
    {
      var totalMsFailure = timeProvider.GetElapsedTime(streamStartedAt).TotalMilliseconds;
      var failureCostUsd = AssistantCostEstimator.EstimateUsd(
        expansionInputTokens,
        expansionOutputTokens,
        embeddingTokens,
        options.InputCostPerMillionTokensUsd,
        options.OutputCostPerMillionTokensUsd,
        options.EmbeddingCostPerMillionTokensUsd);
      telemetry?.RecordRetrievalDuration(retrievalMs, 0);
      telemetry?.RecordRequest(LlmUsageOutcomes.ProviderError);
      telemetry?.RecordStreamDuration(totalMsFailure, LlmUsageOutcomes.ProviderError);
      _logger.LogProviderFailure(session.UserId, session.Id, "retrieval", searchResult.Error.Code);

      await TryRecordUsageEventAsync(
        userId: session.UserId,
        sessionId: session.Id,
        outcome: LlmUsageOutcomes.ProviderError,
        inputTokens: expansionInputTokens,
        outputTokens: expansionOutputTokens,
        embeddingTokens: embeddingTokens,
        totalTokens: expansionTotalTokens + embeddingTokens,
        estimatedCostUsd: failureCostUsd,
        retrievalMs: retrievalMs,
        totalMs: totalMsFailure,
        errorCode: searchResult.Error.Code,
        cancellationToken: cancellationToken);

      yield return AssistantStreamEvent.FromError(searchResult.Error.Code, searchResult.Error.Message);
      yield break;
    }

    var searchResponse = searchResult.Value;
    var groundingLevel = searchResponse.GroundingLevel;
    telemetry?.RecordRetrievalDuration(retrievalMs, searchResponse.Hits.Count);

    // 3. Montagem do prompt doutrinário adaptado ao nível de confiança (Strong, Moderate ou Nível 2 / None) e consumo em streaming.
    var aiMessages = BuildAiMessages(question, recentHistory, searchResponse.Hits, groundingLevel);
    var chatOptions = new ChatOptions
    {
      ModelId = string.IsNullOrWhiteSpace(options.ChatModel) ? null : options.ChatModel.Trim(),
      Temperature = options.ChatTemperature,
      MaxOutputTokens = options.ChatMaxOutputTokens
    };

    var answerBuilder = new StringBuilder();
    var reportedInputTokens = 0;
    var reportedOutputTokens = 0;
    var reportedTotalTokens = 0;
    double? ttftMs = null;
    Error? streamError = null;
    string? streamFailureDetail = null;
    var generationStartedAt = timeProvider.GetTimestamp();

    IAsyncEnumerator<ChatResponseUpdate>? enumerator = null;
    try
    {
      enumerator = chatClient
        .GetStreamingResponseAsync(aiMessages, chatOptions, cancellationToken)
        .GetAsyncEnumerator(cancellationToken);

      while (true)
      {
        bool hasNext;
        try
        {
          hasNext = await enumerator.MoveNextAsync();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
          // ADR-0035: cancelamento cooperativo interrompe imediatamente sem persistir resposta parcial.
          var totalMsCancelled = timeProvider.GetElapsedTime(streamStartedAt).TotalMilliseconds;
          telemetry?.RecordRequest(LlmUsageOutcomes.Cancelled);
          telemetry?.RecordStreamDuration(totalMsCancelled, LlmUsageOutcomes.Cancelled);
          await TryRecordUsageEventAsync(
            userId: session.UserId,
            sessionId: session.Id,
            outcome: LlmUsageOutcomes.Cancelled,
            embeddingTokens: embeddingTokens,
            totalTokens: embeddingTokens,
            estimatedCostUsd: AssistantCostEstimator.EstimateUsd(0, 0, embeddingTokens, 0m, 0m, options.EmbeddingCostPerMillionTokensUsd),
            retrievalMs: retrievalMs,
            ttftMs: ttftMs,
            totalMs: totalMsCancelled,
            hitsCount: searchResponse.Hits.Count,
            cancellationToken: CancellationToken.None);
          yield break;
        }
        catch (InvalidOperationException ex)
        {
          streamError = ChatErrors.ChatProviderNotConfigured;
          streamFailureDetail = FormatFailureDetail(ex);
          break;
        }
        catch (Exception ex)
        {
          // Timeout HTTP ou indisponibilidade externa: fallback amigável sem vazar detalhes internos.
          streamError = ChatErrors.ChatProviderUnavailable;
          streamFailureDetail = FormatFailureDetail(ex);
          break;
        }

        if (!hasNext)
        {
          break;
        }

        var update = enumerator.Current;
        if (!string.IsNullOrEmpty(update.Text))
        {
          if (!ttftMs.HasValue)
          {
            ttftMs = timeProvider.GetElapsedTime(generationStartedAt).TotalMilliseconds;
            telemetry?.RecordTtft(ttftMs.Value);
          }

          answerBuilder.Append(update.Text);
          yield return AssistantStreamEvent.FromDelta(update.Text);
        }

        if (update.Contents is not null)
        {
          foreach (var content in update.Contents)
          {
            if (content is UsageContent usage && usage.Details is { } details)
            {
              if (details.InputTokenCount is { } inputTokens)
              {
                reportedInputTokens = (int)Math.Clamp(inputTokens, 0, int.MaxValue);
              }

              if (details.OutputTokenCount is { } outputTokens)
              {
                reportedOutputTokens = (int)Math.Clamp(outputTokens, 0, int.MaxValue);
              }

              if (details.TotalTokenCount is { } totalTokens)
              {
                reportedTotalTokens = (int)Math.Clamp(totalTokens, 0, int.MaxValue);
              }
            }
          }
        }
      }
    }
    finally
    {
      if (enumerator is not null)
      {
        await enumerator.DisposeAsync();
      }
    }

    if (streamError is { } err)
    {
      var totalMsErr = timeProvider.GetElapsedTime(streamStartedAt).TotalMilliseconds;
      telemetry?.RecordRequest(LlmUsageOutcomes.ProviderError);
      telemetry?.RecordStreamDuration(totalMsErr, LlmUsageOutcomes.ProviderError);
      _logger.LogProviderFailure(session.UserId, session.Id, "chat", err.Code, streamFailureDetail);

      await TryRecordUsageEventAsync(
        userId: session.UserId,
        sessionId: session.Id,
        outcome: LlmUsageOutcomes.ProviderError,
        embeddingTokens: embeddingTokens,
        totalTokens: embeddingTokens,
        estimatedCostUsd: AssistantCostEstimator.EstimateUsd(0, 0, embeddingTokens, 0m, 0m, options.EmbeddingCostPerMillionTokensUsd),
        retrievalMs: retrievalMs,
        ttftMs: ttftMs,
        totalMs: totalMsErr,
        hitsCount: searchResponse.Hits.Count,
        errorCode: err.Code,
        cancellationToken: cancellationToken);

      yield return AssistantStreamEvent.FromError(err.Code, err.Message);
      yield break;
    }

    if (cancellationToken.IsCancellationRequested)
    {
      var totalMsCancelled = timeProvider.GetElapsedTime(streamStartedAt).TotalMilliseconds;
      telemetry?.RecordRequest(LlmUsageOutcomes.Cancelled);
      telemetry?.RecordStreamDuration(totalMsCancelled, LlmUsageOutcomes.Cancelled);
      await TryRecordUsageEventAsync(
        userId: session.UserId,
        sessionId: session.Id,
        outcome: LlmUsageOutcomes.Cancelled,
        embeddingTokens: embeddingTokens,
        totalTokens: embeddingTokens,
        estimatedCostUsd: AssistantCostEstimator.EstimateUsd(0, 0, embeddingTokens, 0m, 0m, options.EmbeddingCostPerMillionTokensUsd),
        retrievalMs: retrievalMs,
        ttftMs: ttftMs,
        totalMs: totalMsCancelled,
        hitsCount: searchResponse.Hits.Count,
        cancellationToken: CancellationToken.None);
      yield break;
    }

    var finalAnswer = answerBuilder.ToString().Trim();
    if (string.IsNullOrWhiteSpace(finalAnswer))
    {
      var totalMsEmpty = timeProvider.GetElapsedTime(streamStartedAt).TotalMilliseconds;
      telemetry?.RecordRequest(LlmUsageOutcomes.ProviderError);
      telemetry?.RecordStreamDuration(totalMsEmpty, LlmUsageOutcomes.ProviderError);
      _logger.LogProviderFailure(
        session.UserId,
        session.Id,
        "chat",
        ChatErrors.ChatProviderUnavailable.Code,
        "empty_response");

      await TryRecordUsageEventAsync(
        userId: session.UserId,
        sessionId: session.Id,
        outcome: LlmUsageOutcomes.ProviderError,
        embeddingTokens: embeddingTokens,
        totalTokens: embeddingTokens,
        estimatedCostUsd: AssistantCostEstimator.EstimateUsd(0, 0, embeddingTokens, 0m, 0m, options.EmbeddingCostPerMillionTokensUsd),
        retrievalMs: retrievalMs,
        ttftMs: ttftMs,
        totalMs: totalMsEmpty,
        hitsCount: searchResponse.Hits.Count,
        errorCode: ChatErrors.ChatProviderUnavailable.Code,
        cancellationToken: cancellationToken);

      yield return AssistantStreamEvent.FromError(
        ChatErrors.ChatProviderUnavailable.Code,
        ChatErrors.ChatProviderUnavailable.Message);
      yield break;
    }

    // 4. Extração de citações verificadas exclusivamente contra os trechos recuperados.
    // Na faixa de confiança moderada, inclui apenas trechos efetivamente referenciados; no Nível 2 (None), lista vazia.
    var verifiedCitations = groundingLevel == KnowledgeGroundingLevel.None
      ? []
      : SourceCitationExtractor.ExtractVerifiedCitations(
        finalAnswer,
        searchResponse.Hits,
        requireExplicitReferenceMatch: groundingLevel == KnowledgeGroundingLevel.Moderate);

    var effectiveInputTokens = (reportedInputTokens > 0
      ? reportedInputTokens
      : EstimateFallbackTokens(question)) + expansionInputTokens;
    var effectiveOutputTokens = (reportedOutputTokens > 0
      ? reportedOutputTokens
      : EstimateFallbackTokens(finalAnswer)) + expansionOutputTokens;
    var effectiveChatTotalTokens = (reportedTotalTokens > 0
      ? reportedTotalTokens
      : (effectiveInputTokens - expansionInputTokens) + (effectiveOutputTokens - expansionOutputTokens))
      + expansionTotalTokens;
    var ledgerTotalTokens = effectiveChatTotalTokens + embeddingTokens;

    var estimatedCostUsd = AssistantCostEstimator.EstimateUsd(
      effectiveInputTokens,
      effectiveOutputTokens,
      embeddingTokens,
      options.InputCostPerMillionTokensUsd,
      options.OutputCostPerMillionTokensUsd,
      options.EmbeddingCostPerMillionTokensUsd);

    // 6. Persistência exclusiva de respostas concluídas.
    var persistResult = await PersistCompletedExchangeAsync(
      session,
      question,
      finalAnswer,
      verifiedCitations,
      effectiveChatTotalTokens,
      cancellationToken);

    if (persistResult.IsFailure)
    {
      var totalMsPersistFail = timeProvider.GetElapsedTime(streamStartedAt).TotalMilliseconds;
      telemetry?.RecordRequest(LlmUsageOutcomes.ProviderError);
      _logger.LogProviderFailure(session.UserId, session.Id, "persistence", persistResult.Error.Code);

      await TryRecordUsageEventAsync(
        userId: session.UserId,
        sessionId: session.Id,
        outcome: LlmUsageOutcomes.ProviderError,
        inputTokens: effectiveInputTokens,
        outputTokens: effectiveOutputTokens,
        embeddingTokens: embeddingTokens,
        totalTokens: ledgerTotalTokens,
        estimatedCostUsd: estimatedCostUsd,
        retrievalMs: retrievalMs,
        ttftMs: ttftMs,
        totalMs: totalMsPersistFail,
        hitsCount: searchResponse.Hits.Count,
        errorCode: persistResult.Error.Code,
        cancellationToken: cancellationToken);

      yield return AssistantStreamEvent.FromError(persistResult.Error.Code, persistResult.Error.Message);
      yield break;
    }

    // 7. Observabilidade: custo estimado, métricas, alertas de anomalia e gravação imutável no ledger (ADRs 0040 e 0043).
    var totalMs = timeProvider.GetElapsedTime(streamStartedAt).TotalMilliseconds;
    telemetry?.RecordTokensAndCost(effectiveInputTokens, effectiveOutputTokens, estimatedCostUsd);
    telemetry?.RecordRequest(LlmUsageOutcomes.Completed);
    telemetry?.RecordStreamDuration(totalMs, LlmUsageOutcomes.Completed);

    _logger.LogRequestCompleted(
      session.UserId,
      session.Id,
      LlmUsageOutcomes.Completed,
      retrievalMs,
      ttftMs,
      totalMs,
      searchResponse.Hits.Count,
      effectiveInputTokens,
      effectiveOutputTokens,
      ledgerTotalTokens,
      estimatedCostUsd);

    var dailyAfter = prepared.DailyMessagesBeforeRequest + 1;
    var monthlyAfter = prepared.MonthlyTokensBeforeRequest + ledgerTotalTokens;
    var anomalies = AssistantCostEstimator.EvaluateAnomalies(
      dailyAfter,
      options.DailyMessageQuotaPerUser,
      options.AnomalyDailyMessageWarningRatio,
      monthlyAfter,
      options.MonthlyTokenQuotaPerUser,
      options.AnomalyMonthlyTokenWarningRatio,
      estimatedCostUsd,
      options.AnomalyEstimatedRequestCostUsdThreshold);

    foreach (var anomaly in anomalies)
    {
      telemetry?.RecordAnomaly(anomaly);
      _logger.LogAnomalyDetected(session.UserId, session.Id, anomaly, dailyAfter, monthlyAfter, estimatedCostUsd);
    }

    await TryRecordUsageEventAsync(
      userId: session.UserId,
      sessionId: session.Id,
      outcome: LlmUsageOutcomes.Completed,
      inputTokens: effectiveInputTokens,
      outputTokens: effectiveOutputTokens,
      embeddingTokens: embeddingTokens,
      totalTokens: ledgerTotalTokens,
      estimatedCostUsd: estimatedCostUsd,
      retrievalMs: retrievalMs,
      ttftMs: ttftMs,
      totalMs: totalMs,
      hitsCount: searchResponse.Hits.Count,
      anomalyFlags: anomalies,
      cancellationToken: cancellationToken);

    var citationDtos = verifiedCitations.Select(SourceCitationDto.FromDomain).ToArray();
    yield return AssistantStreamEvent.FromCitations(citationDtos);
    yield return AssistantStreamEvent.FromCompleted(
      persistResult.Value.Id,
      effectiveChatTotalTokens,
      session.Title);
  }

  private async Task<(QueryExpansionResult Expansion, int InputTokens, int OutputTokens)> TryExpandQueryAsync(
    string question,
    IReadOnlyList<Domain.Chat.ChatMessage> recentHistory,
    CancellationToken cancellationToken)
  {
    try
    {
      var expansionPrompt = AssistantPromptBuilder.BuildQueryExpansionPrompt(question, recentHistory);
      var expansionModel = !string.IsNullOrWhiteSpace(options.QueryExpansionModel)
        ? options.QueryExpansionModel.Trim()
        : (string.IsNullOrWhiteSpace(options.ChatModel) ? null : options.ChatModel.Trim());

      var expansionOptions = new ChatOptions
      {
        ModelId = expansionModel,
        Temperature = 0.0f,
        MaxOutputTokens = 256
      };

      var response = await chatClient.GetResponseAsync(
        [new AiChatMessage(AiChatRole.User, expansionPrompt)],
        expansionOptions,
        cancellationToken);

      var inputTokens = response.Usage?.InputTokenCount is { } inTokens
        ? (int)Math.Clamp(inTokens, 0, int.MaxValue)
        : 0;
      var outputTokens = response.Usage?.OutputTokenCount is { } outTokens
        ? (int)Math.Clamp(outTokens, 0, int.MaxValue)
        : 0;

      var parsed = AssistantPromptBuilder.ParseQueryExpansionResponse(
        response.Text,
        question,
        options.MaxQuestionLength);

      return (parsed, inputTokens, outputTokens);
    }
    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
    {
      throw;
    }
    catch
    {
      // Fallback seguro: se a expansão falhar ou expirar, prossegue em escopo com a pergunta original.
      return (new QueryExpansionResult(true, [question]), 0, 0);
    }
  }

  private async Task<Result<Domain.Chat.ChatMessage>> PersistCompletedExchangeAsync(
    ChatSession session,
    string question,
    string finalAnswer,
    IReadOnlyList<SourceCitation> citations,
    int tokensUsed,
    CancellationToken cancellationToken)
  {
    var exchangeResult = session.RecordCompletedExchange(
      question,
      finalAnswer,
      citations,
      tokensUsed,
      timeProvider.GetUtcNow());

    if (exchangeResult.IsFailure)
    {
      return Result.Failure<Domain.Chat.ChatMessage>(exchangeResult.Error);
    }

    var saveResult = await sessionRepository.AppendExchangeAsync(
      session,
      exchangeResult.Value.UserMessage,
      exchangeResult.Value.AssistantMessage,
      cancellationToken);

    if (saveResult.IsFailure)
    {
      return Result.Failure<Domain.Chat.ChatMessage>(saveResult.Error);
    }

    return Result.Success(exchangeResult.Value.AssistantMessage);
  }

  private static IReadOnlyList<Domain.Chat.ChatMessage> TakeRecentHistory(
    IReadOnlyList<Domain.Chat.ChatMessage> messages,
    int maxHistoryMessages)
  {
    if (messages.Count == 0 || maxHistoryMessages <= 0)
    {
      return [];
    }

    var relevant = new List<Domain.Chat.ChatMessage>(messages.Count);
    for (var i = 0; i < messages.Count; i++)
    {
      var current = messages[i];
      if (current.Role == ChatMessageRole.User
          && i + 1 < messages.Count
          && AssistantPromptBuilder.IsCanonicalAbstention(messages[i + 1]))
      {
        // Descarta turnos completos de abstenção (pergunta sem retorno + resposta canônica de abstenção)
        // para não contaminar a reescrita de consulta nem induzir o LLM a repetir a abstenção em novos assuntos.
        i++;
        continue;
      }

      if (AssistantPromptBuilder.IsCanonicalAbstention(current))
      {
        continue;
      }

      relevant.Add(current);
    }

    if (relevant.Count == 0)
    {
      return [];
    }

    return relevant.Count <= maxHistoryMessages
      ? relevant
      : relevant.Skip(relevant.Count - maxHistoryMessages).ToArray();
  }

  private static List<AiChatMessage> BuildAiMessages(
    string question,
    IReadOnlyList<Domain.Chat.ChatMessage> recentHistory,
    IReadOnlyList<Domain.Knowledge.KnowledgeSearchHit> hits,
    KnowledgeGroundingLevel groundingLevel)
  {
    var result = new List<AiChatMessage>(recentHistory.Count + 2)
    {
      new(AiChatRole.System, AssistantPromptBuilder.BuildSystemPrompt(groundingLevel))
    };

    foreach (var message in recentHistory)
    {
      var role = message.Role == ChatMessageRole.User ? AiChatRole.User : AiChatRole.Assistant;
      result.Add(new AiChatMessage(role, PromptInjectionGuard.NeutralizeDelimiters(message.Content)));
    }

    result.Add(new AiChatMessage(AiChatRole.User, AssistantPromptBuilder.BuildGroundedUserPrompt(question, hits, groundingLevel)));
    return result;
  }

  private static int EstimateFallbackTokens(string text)
  {
    // Estimativa conservadora (~4 caracteres/token) usada apenas quando o provedor não informa UsageContent.
    return Math.Max(1, (int)Math.Ceiling(text.Length / 4.0));
  }

  private async Task TryRecordUsageEventAsync(
    Guid userId,
    Guid? sessionId,
    string outcome,
    int inputTokens = 0,
    int outputTokens = 0,
    int embeddingTokens = 0,
    int totalTokens = 0,
    decimal estimatedCostUsd = 0m,
    double retrievalMs = 0,
    double? ttftMs = null,
    double totalMs = 0,
    int hitsCount = 0,
    IReadOnlyList<string>? anomalyFlags = null,
    string? errorCode = null,
    CancellationToken cancellationToken = default)
  {
    if (usageEventRepository is null)
    {
      return;
    }

    var eventResult = LlmUsageEvent.Create(
      occurredAtUtc: timeProvider.GetUtcNow(),
      userId: userId,
      sessionId: sessionId,
      provider: options.Provider,
      chatModel: options.ChatModel,
      embeddingModel: options.EmbeddingModel,
      inputTokens: inputTokens,
      outputTokens: outputTokens,
      embeddingTokens: embeddingTokens,
      totalTokens: totalTokens,
      estimatedCostUsd: estimatedCostUsd,
      retrievalMs: retrievalMs,
      ttftMs: ttftMs,
      totalMs: totalMs,
      hitsCount: hitsCount,
      outcome: outcome,
      anomalyFlags: anomalyFlags,
      errorCode: errorCode);

    if (eventResult.IsFailure)
    {
      _logger.LogProviderFailure(userId, sessionId ?? Guid.Empty, "usage_ledger", eventResult.Error.Code);
      return;
    }

    var appendResult = await usageEventRepository.AppendAsync(eventResult.Value, cancellationToken);
    if (appendResult.IsFailure)
    {
      _logger.LogProviderFailure(userId, sessionId ?? Guid.Empty, "usage_ledger", appendResult.Error.Code);
    }
  }

  private static string FormatFailureDetail(Exception exception)
  {
    if (exception is TaskCanceledException or TimeoutException)
    {
      return "timeout";
    }

    if (exception is HttpRequestException httpException)
    {
      if (!string.IsNullOrWhiteSpace(httpException.Message)
          && httpException.Message.StartsWith("HttpStatus=", StringComparison.Ordinal))
      {
        return SanitizeLogDetail(httpException.Message);
      }

      return httpException.StatusCode is { } statusCode
        ? $"HttpStatus={(int)statusCode} ({statusCode})"
        : "HttpRequestException";
    }

    return exception.GetType().Name;
  }

  private static string SanitizeLogDetail(string value)
  {
    var singleLine = value
      .Replace('\r', ' ')
      .Replace('\n', ' ')
      .Trim();
    return singleLine.Length <= 240 ? singleLine : singleLine[..240];
  }
}
