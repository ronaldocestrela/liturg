using System.Text;
using Liturg.Client.Shared.ApiContracts;
using Liturg.SharedKernel;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Orquestra sessões, histórico, envio com streaming SSE e cancelamento cooperativo do Assistente no cliente.
/// </summary>
public sealed class AssistantChatService
{
  private readonly AssistantApiClient _api;
  private readonly SubscriptionStateService _subscriptions;
  private readonly List<ChatSessionSummaryJson> _sessions = [];
  private readonly List<ChatMessageJson> _messages = [];

  private CancellationTokenSource? _activeStreamCts;

  /// <summary>
  /// Evento disparado sempre que o estado da conversa ou do histórico é alterado.
  /// </summary>
  public event Action? Changed;

  /// <summary>
  /// Inicializa o serviço de conversa do Assistente.
  /// </summary>
  /// <param name="api">Cliente HTTP/SSE do módulo Assistant.</param>
  /// <param name="subscriptions">Serviço reativo de assinatura para sincronizar revogações (<c>403</c>).</param>
  public AssistantChatService(AssistantApiClient api, SubscriptionStateService subscriptions)
  {
    _api = api ?? throw new ArgumentNullException(nameof(api));
    _subscriptions = subscriptions ?? throw new ArgumentNullException(nameof(subscriptions));
  }

  /// <summary>
  /// Sessões conhecidas no histórico do assinante.
  /// </summary>
  public IReadOnlyList<ChatSessionSummaryJson> Sessions => _sessions;

  /// <summary>
  /// Mensagens ordenadas da sessão ativa (incluindo resposta em streaming, quando em curso).
  /// </summary>
  public IReadOnlyList<ChatMessageJson> Messages => _messages;

  /// <summary>
  /// Identificador da sessão atualmente selecionada, quando existir.
  /// </summary>
  public Guid? ActiveSessionId { get; private set; }

  /// <summary>
  /// Título da sessão atualmente aberta.
  /// </summary>
  public string ActiveSessionTitle { get; private set; } = "Nova conversa";

  /// <summary>
  /// Indica carregamento de lista ou mensagens de sessão em andamento.
  /// </summary>
  public bool IsLoading { get; private set; }

  /// <summary>
  /// Indica recebimento progressivo de resposta via SSE.
  /// </summary>
  public bool IsStreaming { get; private set; }

  /// <summary>
  /// Indica detecção de modo offline na última operação.
  /// </summary>
  public bool IsOffline { get; private set; }

  /// <summary>
  /// Carrega a lista de sessões do assinante e abre automaticamente a mais recente, quando houver.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resultado indicando sucesso ou falha previsível.</returns>
  public async Task<Result> LoadSessionsAsync(CancellationToken ct)
  {
    IsLoading = true;
    IsOffline = false;
    Changed?.Invoke();

    try
    {
      var listResult = await _api.ListSessionsAsync(limit: 30, ct);
      if (listResult.IsFailure)
      {
        HandleFailureSideEffects(listResult.Error);
        return Result.Failure(listResult.Error);
      }

      _sessions.Clear();
      _sessions.AddRange(listResult.Value);

      if (_sessions.Count == 0)
      {
        ActiveSessionId = null;
        ActiveSessionTitle = "Nova conversa";
        _messages.Clear();
        return Result.Success();
      }

      var targetId = ActiveSessionId is { } current && _sessions.Any(s => s.Id == current)
        ? current
        : _sessions[0].Id;

      return await SelectSessionInternalAsync(targetId, ct);
    }
    finally
    {
      IsLoading = false;
      Changed?.Invoke();
    }
  }

  /// <summary>
  /// Abre uma conversa existente do histórico.
  /// </summary>
  /// <param name="sessionId">Identificador da sessão.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resultado da operação.</returns>
  public async Task<Result> SelectSessionAsync(Guid sessionId, CancellationToken ct)
  {
    CancelStreaming();
    IsLoading = true;
    IsOffline = false;
    Changed?.Invoke();

    try
    {
      return await SelectSessionInternalAsync(sessionId, ct);
    }
    finally
    {
      IsLoading = false;
      Changed?.Invoke();
    }
  }

  /// <summary>
  /// Cria uma nova conversa vazia e a seleciona imediatamente.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resumo da nova sessão em <see cref="Result{T}"/>.</returns>
  public async Task<Result<ChatSessionSummaryJson>> CreateNewSessionAsync(CancellationToken ct)
  {
    CancelStreaming();
    IsLoading = true;
    IsOffline = false;
    Changed?.Invoke();

    try
    {
      var createResult = await _api.CreateSessionAsync(title: null, ct);
      if (createResult.IsFailure)
      {
        HandleFailureSideEffects(createResult.Error);
        return createResult;
      }

      var created = createResult.Value;
      _sessions.Insert(0, created);
      ActiveSessionId = created.Id;
      ActiveSessionTitle = created.Title;
      _messages.Clear();
      return createResult;
    }
    finally
    {
      IsLoading = false;
      Changed?.Invoke();
    }
  }

  /// <summary>
  /// Exclui uma conversa do histórico e seleciona a próxima disponível (ou limpa o estado).
  /// </summary>
  /// <param name="sessionId">Identificador da sessão a remover.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resultado da exclusão.</returns>
  public async Task<Result> DeleteSessionAsync(Guid sessionId, CancellationToken ct)
  {
    CancelStreaming();
    var deleteResult = await _api.DeleteSessionAsync(sessionId, ct);
    if (deleteResult.IsFailure)
    {
      HandleFailureSideEffects(deleteResult.Error);
      Changed?.Invoke();
      return deleteResult;
    }

    _sessions.RemoveAll(s => s.Id == sessionId);
    if (ActiveSessionId == sessionId)
    {
      ActiveSessionId = null;
      ActiveSessionTitle = "Nova conversa";
      _messages.Clear();

      if (_sessions.Count > 0)
      {
        await SelectSessionInternalAsync(_sessions[0].Id, ct);
      }
    }

    Changed?.Invoke();
    return Result.Success();
  }

  /// <summary>
  /// Envia uma pergunta ao Assistente, criando uma sessão automaticamente quando necessário,
  /// e atualiza a resposta progressivamente via SSE. Em caso de cancelamento ou erro antes do evento
  /// <c>completed</c>, descarta a resposta parcial conforme ADR-0035.
  /// </summary>
  /// <param name="content">Texto da pergunta do usuário.</param>
  /// <param name="ct">Token de cancelamento externo.</param>
  /// <returns>Resultado da interação.</returns>
  public async Task<Result> SendMessageAsync(string content, CancellationToken ct)
  {
    var trimmed = content?.Trim() ?? string.Empty;
    if (string.IsNullOrWhiteSpace(trimmed))
    {
      return Result.Failure(new Error(
        "assistant.validation",
        "Digite uma pergunta antes de enviar.",
        ErrorType.Validation));
    }

    if (IsStreaming)
    {
      return Result.Failure(new Error(
        "assistant.busy",
        "Aguarde ou interrompa a resposta atual antes de enviar outra pergunta.",
        ErrorType.Validation));
    }

    IsOffline = false;

    if (ActiveSessionId is null)
    {
      var created = await CreateNewSessionAsync(ct);
      if (created.IsFailure)
      {
        return Result.Failure(created.Error);
      }
    }

    var sessionId = ActiveSessionId!.Value;
    var now = DateTimeOffset.UtcNow;
    var userMessage = new ChatMessageJson(Guid.NewGuid(), "user", trimmed, [], 0, now);
    var pendingBotId = Guid.NewGuid();
    var pendingBotMessage = new ChatMessageJson(pendingBotId, "assistant", string.Empty, [], 0, now);

    _messages.Add(userMessage);
    _messages.Add(pendingBotMessage);
    IsStreaming = true;
    Changed?.Invoke();

    var buffer = new StringBuilder();
    IReadOnlyList<SourceCitationJson> citations = [];
    var completed = false;
    Error? streamError = null;

    _activeStreamCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
    var streamToken = _activeStreamCts.Token;

    try
    {
      var result = await _api.StreamMessageAsync(
        sessionId,
        trimmed,
        chunk =>
        {
          switch (chunk.Kind)
          {
            case AssistantStreamChunkKind.Delta:
              buffer.Append(chunk.DeltaText);
              UpdatePendingBotMessage(pendingBotId, buffer.ToString(), citations, 0);
              Changed?.Invoke();
              break;

            case AssistantStreamChunkKind.Citations:
              citations = chunk.Citations ?? [];
              UpdatePendingBotMessage(pendingBotId, buffer.ToString(), citations, 0);
              Changed?.Invoke();
              break;

            case AssistantStreamChunkKind.Completed:
              completed = true;
              var finalId = chunk.MessageId is { } id && id != Guid.Empty ? id : pendingBotId;
              ReplacePendingBotMessage(pendingBotId, finalId, buffer.ToString(), citations, chunk.TokensUsed ?? 0);
              if (!string.IsNullOrWhiteSpace(chunk.SessionTitle))
              {
                ActiveSessionTitle = chunk.SessionTitle;
                UpdateSessionSummary(sessionId, chunk.SessionTitle, DateTimeOffset.UtcNow, _messages.Count);
              }

              Changed?.Invoke();
              break;

            case AssistantStreamChunkKind.Error:
              streamError = new Error(
                chunk.ErrorCode ?? "assistant.stream_error",
                chunk.ErrorMessage ?? "Não foi possível concluir a resposta do Assistente.",
                ErrorType.ExternalFailure);
              break;
          }

          return Task.CompletedTask;
        },
        streamToken);

      if (streamError is { } parsedStreamError)
      {
        DiscardIncompleteTurn(userMessage.Id, pendingBotId);
        return Result.Failure(parsedStreamError);
      }

      if (result.IsFailure)
      {
        // ADR-0035: respostas parciais canceladas ou interrompidas não permanecem no histórico local.
        DiscardIncompleteTurn(userMessage.Id, pendingBotId);
        HandleFailureSideEffects(result.Error);
        return result;
      }

      if (!completed)
      {
        DiscardIncompleteTurn(userMessage.Id, pendingBotId);
        return Result.Failure(new Error(
          "assistant.incomplete_stream",
          "A resposta foi interrompida antes da conclusão. Tente novamente.",
          ErrorType.ExternalFailure));
      }

      return Result.Success();
    }
    finally
    {
      IsStreaming = false;
      _activeStreamCts?.Dispose();
      _activeStreamCts = null;
      Changed?.Invoke();
    }
  }

  /// <summary>
  /// Interrompe cooperativamente a geração em streaming em andamento.
  /// </summary>
  public void CancelStreaming()
  {
    try
    {
      _activeStreamCts?.Cancel();
    }
    catch (ObjectDisposedException)
    {
      // Stream já encerrado.
    }
  }

  /// <summary>
  /// Limpa todo o estado em memória (ex.: após logout da conta).
  /// </summary>
  public void Reset()
  {
    CancelStreaming();
    _sessions.Clear();
    _messages.Clear();
    ActiveSessionId = null;
    ActiveSessionTitle = "Nova conversa";
    IsLoading = false;
    IsStreaming = false;
    IsOffline = false;
    Changed?.Invoke();
  }

  private async Task<Result> SelectSessionInternalAsync(Guid sessionId, CancellationToken ct)
  {
    var detailResult = await _api.GetSessionAsync(sessionId, ct);
    if (detailResult.IsFailure)
    {
      HandleFailureSideEffects(detailResult.Error);
      return Result.Failure(detailResult.Error);
    }

    var detail = detailResult.Value;
    ActiveSessionId = detail.Id;
    ActiveSessionTitle = detail.Title;
    _messages.Clear();
    _messages.AddRange(detail.Messages);
    return Result.Success();
  }

  private void UpdatePendingBotMessage(
    Guid pendingId,
    string content,
    IReadOnlyList<SourceCitationJson> citations,
    int tokensUsed)
  {
    var index = _messages.FindIndex(m => m.Id == pendingId);
    if (index >= 0)
    {
      _messages[index] = _messages[index] with
      {
        Content = content,
        Citations = citations,
        TokensUsed = tokensUsed
      };
    }
  }

  private void ReplacePendingBotMessage(
    Guid pendingId,
    Guid finalId,
    string content,
    IReadOnlyList<SourceCitationJson> citations,
    int tokensUsed)
  {
    var index = _messages.FindIndex(m => m.Id == pendingId);
    if (index >= 0)
    {
      _messages[index] = _messages[index] with
      {
        Id = finalId,
        Content = content,
        Citations = citations,
        TokensUsed = tokensUsed
      };
    }
  }

  private void DiscardIncompleteTurn(Guid userMessageId, Guid pendingBotId)
  {
    _messages.RemoveAll(m => m.Id == pendingBotId || m.Id == userMessageId);
  }

  private void UpdateSessionSummary(Guid sessionId, string title, DateTimeOffset lastMessageAtUtc, int messageCount)
  {
    var index = _sessions.FindIndex(s => s.Id == sessionId);
    if (index >= 0)
    {
      var updated = _sessions[index] with
      {
        Title = title,
        LastMessageAtUtc = lastMessageAtUtc,
        MessageCount = messageCount
      };
      _sessions.RemoveAt(index);
      _sessions.Insert(0, updated);
    }
  }

  private void HandleFailureSideEffects(Error error)
  {
    if (error.Code == "assistant.offline")
    {
      IsOffline = true;
    }
    else if (error.ErrorType == ErrorType.Forbidden)
    {
      _subscriptions.MarkAccessRevoked();
    }
  }
}
