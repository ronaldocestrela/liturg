using System.Globalization;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.SharedKernel;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Orquestra o download em lote, remoção, monitoramento de espaço e revogação automática de áudios offline
/// no cliente Mobile (.NET MAUI — ADR-0057).
/// </summary>
public sealed class OfflineAudioDownloadManager : IDisposable
{
  private readonly IAudioApiClient _api;
  private readonly AudioDownloadHttpClient _downloadHttp;
  private readonly IOfflineAudioStore _store;
  private readonly IOfflineSubscriptionSnapshotStore _snapshotStore;
  private readonly AccountSessionService _accountSession;
  private readonly SubscriptionStateService _subscriptionState;
  private readonly TimeProvider _timeProvider;

  private readonly HashSet<string> _downloadedKeys = new(StringComparer.OrdinalIgnoreCase);
  private CancellationTokenSource? _activeDownloadCts;
  private bool _indexLoaded;

  /// <summary>
  /// Evento disparado quando o progresso de download, lista de faixas baixadas ou resumo de espaço muda.
  /// </summary>
  public event Action? Changed;

  /// <summary>
  /// Inicializa o gerenciador de downloads offline de áudio.
  /// </summary>
  /// <param name="api">Cliente HTTP do módulo de áudio.</param>
  /// <param name="downloadHttp">Cliente HTTP dedicado sem JWT para baixar bytes das Presigned URLs do MinIO.</param>
  /// <param name="store">Armazenamento offline local (SQLite + diretório privado <c>audio_cache/</c>).</param>
  /// <param name="snapshotStore">Armazenamento seguro do último snapshot de assinatura (Keystore/Keychain).</param>
  /// <param name="accountSession">Serviço de sessão autenticada.</param>
  /// <param name="subscriptionState">Serviço de estado da assinatura.</param>
  /// <param name="timeProvider">Provedor de relógio UTC opcional.</param>
  public OfflineAudioDownloadManager(
    IAudioApiClient api,
    AudioDownloadHttpClient downloadHttp,
    IOfflineAudioStore store,
    IOfflineSubscriptionSnapshotStore snapshotStore,
    AccountSessionService accountSession,
    SubscriptionStateService subscriptionState,
    TimeProvider? timeProvider = null)
  {
    _api = api ?? throw new ArgumentNullException(nameof(api));
    _downloadHttp = downloadHttp ?? throw new ArgumentNullException(nameof(downloadHttp));
    _store = store ?? throw new ArgumentNullException(nameof(store));
    _snapshotStore = snapshotStore ?? throw new ArgumentNullException(nameof(snapshotStore));
    _accountSession = accountSession ?? throw new ArgumentNullException(nameof(accountSession));
    _subscriptionState = subscriptionState ?? throw new ArgumentNullException(nameof(subscriptionState));
    _timeProvider = timeProvider ?? TimeProvider.System;

    _subscriptionState.Changed += OnSubscriptionOrSessionChanged;
    _accountSession.Changed += OnSubscriptionOrSessionChanged;
  }

  /// <summary>
  /// Indica se o host atual suporta downloads offline de áudio.
  /// </summary>
  public bool IsSupported => _store.IsSupported;

  /// <summary>
  /// Indica se há um download em lote em andamento.
  /// </summary>
  public bool IsDownloading { get; private set; }

  /// <summary>
  /// Chave lógica do lote atualmente em download (ex.: <c>liturgy:2026-12-30</c> ou <c>bible-day:1</c>).
  /// </summary>
  public string? ActiveBatchKey { get; private set; }

  /// <summary>
  /// Quantidade de faixas já concluídas no lote atual.
  /// </summary>
  public int CompletedInBatch { get; private set; }

  /// <summary>
  /// Total de faixas previstas no lote atual.
  /// </summary>
  public int TotalInBatch { get; private set; }

  /// <summary>
  /// Resumo consolidado de quantidade de faixas e espaço ocupado em disco.
  /// </summary>
  public OfflineAudioStorageSummary Summary { get; private set; } = OfflineAudioStorageSummary.Empty;

  /// <summary>
  /// Última mensagem de erro amigável ocorrida durante um download ou limpeza.
  /// </summary>
  public string? LastErrorMessage { get; private set; }

  /// <summary>
  /// Carrega ou atualiza o índice em memória de faixas baixadas e o resumo de espaço ocupado.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  public async Task RefreshIndexAsync(CancellationToken ct = default)
  {
    if (!_store.IsSupported)
    {
      Summary = OfflineAudioStorageSummary.Empty;
      _downloadedKeys.Clear();
      _indexLoaded = true;
      NotifyChanged();
      return;
    }

    var all = await _store.ListAllAsync(ct);
    _downloadedKeys.Clear();
    long totalBytes = 0;
    var validCount = 0;
    foreach (var track in all)
    {
      if (_store.ResolveExistingFilePath(track) is not null)
      {
        _downloadedKeys.Add(track.ResourceKey);
        totalBytes += track.FileSizeBytes;
        validCount++;
      }
    }

    Summary = new OfflineAudioStorageSummary(validCount, totalBytes);
    _indexLoaded = true;
    NotifyChanged();
  }

  /// <summary>
  /// Garante que o índice em memória tenha sido carregado ao menos uma vez.
  /// </summary>
  public Task EnsureIndexLoadedAsync(CancellationToken ct = default) =>
    _indexLoaded ? Task.CompletedTask : RefreshIndexAsync(ct);

  /// <summary>
  /// Indica se a Liturgia da Palavra da data informada já possui faixas baixadas offline.
  /// </summary>
  /// <param name="date">Data litúrgica.</param>
  public bool IsLiturgyDownloaded(DateOnly date)
  {
    var prefix = BuildLiturgyPrefix(date);
    return _downloadedKeys.Any(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
  }

  /// <summary>
  /// Indica se todos os capítulos informados de um dia do Desafio Bíblico já estão baixados offline.
  /// </summary>
  /// <param name="canonicalIndices">Índices canônicos dos capítulos do dia.</param>
  public bool IsBibleDayDownloaded(IReadOnlyList<int> canonicalIndices)
  {
    if (canonicalIndices is null || canonicalIndices.Count == 0)
    {
      return false;
    }

    foreach (var idx in canonicalIndices)
    {
      if (!_downloadedKeys.Contains(BuildBibleChapterKey(idx)))
      {
        return false;
      }
    }

    return true;
  }

  /// <summary>
  /// Indica se o lote informado está sendo baixado neste momento.
  /// </summary>
  /// <param name="batchKey">Chave do lote (ex.: <c>liturgy:2026-12-30</c> ou <c>bible-day:1</c>).</param>
  public bool IsBatchDownloading(string batchKey) =>
    IsDownloading && string.Equals(ActiveBatchKey, batchKey, StringComparison.OrdinalIgnoreCase);

  /// <summary>
  /// Retorna um rótulo amigável de progresso do lote em download (ex.: <c>Baixando 2/4…</c>).
  /// </summary>
  public string? GetBatchProgressLabel(string batchKey) =>
    IsBatchDownloading(batchKey)
      ? (TotalInBatch > 0 ? $"Baixando {CompletedInBatch}/{TotalInBatch}…" : "Preparando download…")
      : null;

  /// <summary>
  /// Constrói a chave de lote para download da Liturgia da Palavra de uma data.
  /// </summary>
  public static string BuildLiturgyBatchKey(DateOnly date) =>
    $"liturgy:{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";

  /// <summary>
  /// Constrói a chave de lote para download de um dia do Desafio Bíblico.
  /// </summary>
  public static string BuildBibleDayBatchKey(int dayNumber) =>
    $"bible-day:{dayNumber.ToString(CultureInfo.InvariantCulture)}";

  /// <summary>
  /// Baixa todas as faixas da Liturgia da Palavra da data informada para reprodução offline.
  /// </summary>
  /// <param name="date">Data litúrgica desejada.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com o número de faixas baixadas ou erro tipado.</returns>
  public async Task<Result<int>> DownloadLiturgyWordAsync(DateOnly date, CancellationToken ct = default)
  {
    var gate = EnsureCanStartDownload();
    if (gate.IsFailure)
    {
      return Result.Failure<int>(gate.Error);
    }

    var batchKey = BuildLiturgyBatchKey(date);
    return await RunBatchAsync(batchKey, async batchCt =>
    {
      var playlistResult = await _api.GetLiturgyWordPlaylistAsync(date, batchCt);
      if (playlistResult.IsFailure)
      {
        return Result.Failure<int>(playlistResult.Error);
      }

      var tracks = playlistResult.Value.Tracks;
      if (tracks.Count == 0)
      {
        return Result.Failure<int>(new Error(
          "audio.offline_empty_playlist",
          "Nenhuma faixa de áudio disponível para download nesta data.",
          ErrorType.NotFound));
      }

      return await DownloadTracksAsync(
        tracks,
        scope: "LiturgySection",
        subtitle: playlistResult.Value.CelebrationTitle,
        batchCt);
    }, ct);
  }

  /// <summary>
  /// Baixa todos os capítulos de um dia do Desafio Bíblico ativo para reprodução offline.
  /// Quando <paramref name="knownChapterIndices"/> é informado, resolve e baixa capítulo a capítulo,
  /// evitando timeout no endpoint agregado em dias sem cache e atualizando o progresso imediatamente.
  /// </summary>
  /// <param name="dayNumber">Número do dia no cronograma ativo.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <param name="knownChapterIndices">Índices canônicos dos capítulos do dia, quando já conhecidos pela tela.</param>
  /// <returns>Um <see cref="Result{T}"/> com o número de capítulos baixados ou erro tipado.</returns>
  public async Task<Result<int>> DownloadBibleDayAsync(
    int dayNumber,
    CancellationToken ct = default,
    IReadOnlyList<int>? knownChapterIndices = null)
  {
    var gate = EnsureCanStartDownload();
    if (gate.IsFailure)
    {
      return Result.Failure<int>(gate.Error);
    }

    var batchKey = BuildBibleDayBatchKey(dayNumber);
    return await RunBatchAsync(batchKey, async batchCt =>
    {
      if (knownChapterIndices is { Count: > 0 })
      {
        TotalInBatch = knownChapterIndices.Count;
        CompletedInBatch = 0;
        NotifyChanged();

        var subtitle = $"Desafio Bíblico · Dia {dayNumber}";
        var downloadedCount = 0;
        foreach (var canonicalIndex in knownChapterIndices)
        {
          batchCt.ThrowIfCancellationRequested();

          var chapterResult = await _api.GetBibleChapterAsync(canonicalIndex, batchCt);
          if (chapterResult.IsFailure)
          {
            return Result.Failure<int>(chapterResult.Error);
          }

          var downloadResult = await DownloadSingleTrackAsync(
            chapterResult.Value,
            scope: "BibleChapter",
            subtitle: subtitle,
            batchCt);

          if (downloadResult.IsFailure)
          {
            return Result.Failure<int>(downloadResult.Error);
          }

          downloadedCount++;
          CompletedInBatch = downloadedCount;
          NotifyChanged();
        }

        return Result.Success(downloadedCount);
      }

      var playlistResult = await _api.GetBibleDayPlaylistAsync(dayNumber, batchCt);
      if (playlistResult.IsFailure)
      {
        return Result.Failure<int>(playlistResult.Error);
      }

      var tracks = playlistResult.Value.Tracks;
      if (tracks.Count == 0)
      {
        return Result.Failure<int>(new Error(
          "audio.offline_empty_playlist",
          "Nenhum capítulo de áudio disponível para download neste dia.",
          ErrorType.NotFound));
      }

      return await DownloadTracksAsync(
        tracks,
        scope: "BibleChapter",
        subtitle: $"Desafio Bíblico · Dia {playlistResult.Value.DayNumber}",
        batchCt);
    }, ct);
  }

  /// <summary>
  /// Remove os áudios offline baixados da Liturgia da Palavra para uma data.
  /// </summary>
  /// <param name="date">Data litúrgica.</param>
  /// <param name="ct">Token de cancelamento.</param>
  public async Task<Result> RemoveLiturgyWordAsync(DateOnly date, CancellationToken ct = default)
  {
    if (!_store.IsSupported)
    {
      return Result.Success();
    }

    var tracks = await _store.ListByResourcePrefixAsync(BuildLiturgyPrefix(date), ct);
    foreach (var track in tracks)
    {
      var deleteResult = await _store.DeleteAsync(track.ResourceKey, ct);
      if (deleteResult.IsFailure)
      {
        return deleteResult;
      }
    }

    await RefreshIndexAsync(ct);
    return Result.Success();
  }

  /// <summary>
  /// Remove os áudios offline baixados de um conjunto de capítulos bíblicos.
  /// </summary>
  /// <param name="canonicalIndices">Índices canônicos dos capítulos a remover.</param>
  /// <param name="ct">Token de cancelamento.</param>
  public async Task<Result> RemoveBibleDayAsync(IReadOnlyList<int> canonicalIndices, CancellationToken ct = default)
  {
    if (!_store.IsSupported || canonicalIndices is null || canonicalIndices.Count == 0)
    {
      return Result.Success();
    }

    foreach (var idx in canonicalIndices)
    {
      var deleteResult = await _store.DeleteAsync(BuildBibleChapterKey(idx), ct);
      if (deleteResult.IsFailure)
      {
        return deleteResult;
      }
    }

    await RefreshIndexAsync(ct);
    return Result.Success();
  }

  /// <summary>
  /// Cancela o download em andamento, caso haja algum ativo.
  /// </summary>
  public void CancelActiveDownload()
  {
    try
    {
      _activeDownloadCts?.Cancel();
    }
    catch (ObjectDisposedException)
    {
      // Ignora se já foi descartado.
    }
  }

  /// <summary>
  /// Remove todos os áudios baixados offline do dispositivo e atualiza o resumo de armazenamento.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  public async Task<Result> ClearAllDownloadsAsync(CancellationToken ct = default)
  {
    CancelActiveDownload();
    LastErrorMessage = null;

    var result = await _store.ClearAllAsync(ct);
    await RefreshIndexAsync(ct);
    return result;
  }

  /// <summary>
  /// Avalia a elegibilidade de reprodução offline (janela de tolerância de 7 dias — ADR-0057).
  /// Caso a assinatura tenha expirado ou sido revogada, remove automaticamente os arquivos em <c>audio_cache/</c>.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns><see cref="Result.Success"/> quando liberado ou <see cref="Result.Failure"/> com mensagem orientativa.</returns>
  public async Task<Result> EnforceOfflineEntitlementAsync(CancellationToken ct = default)
  {
    // Se a assinatura está confirmada online nesta sessão, o acesso offline está garantido.
    if (_accountSession.IsAuthenticated
        && _subscriptionState.IsLoaded
        && !_subscriptionState.IsOffline
        && _subscriptionState.HasActiveAccess)
    {
      return Result.Success();
    }

    var snapshot = await _snapshotStore.GetAsync(ct);
    var evaluation = OfflineAudioEntitlementEvaluator.Evaluate(snapshot, _timeProvider.GetUtcNow());
    if (evaluation.IsAllowed)
    {
      return Result.Success();
    }

    if (evaluation.ShouldPurgeCache && _store.IsSupported)
    {
      await _store.ClearAllAsync(ct);
      await RefreshIndexAsync(ct);
    }

    return Result.Failure(new Error(
      "audio.offline_entitlement_expired",
      evaluation.ReasonMessage ?? "Sua assinatura precisa ser revalidada online para ouvir áudios offline.",
      ErrorType.Forbidden));
  }

  /// <summary>
  /// Formata o total de bytes em texto legível em Português do Brasil (ex.: <c>0 MB</c>, <c>14,2 MB</c>).
  /// </summary>
  /// <param name="bytes">Total de bytes ocupados.</param>
  public static string FormatBytes(long bytes)
  {
    if (bytes <= 0)
    {
      return "0 MB";
    }

    var ptBr = CultureInfo.GetCultureInfo("pt-BR");
    const double kb = 1024.0;
    const double mb = kb * 1024.0;
    const double gb = mb * 1024.0;

    if (bytes >= gb)
    {
      return $"{(bytes / gb).ToString("0.00", ptBr)} GB";
    }

    if (bytes >= mb)
    {
      return $"{(bytes / mb).ToString("0.0", ptBr)} MB";
    }

    return $"{Math.Max(1, Math.Round(bytes / kb)).ToString("0", ptBr)} KB";
  }

  private Result EnsureCanStartDownload()
  {
    if (!_store.IsSupported)
    {
      return Result.Failure(new Error(
        "audio.offline_not_supported",
        "O download offline está disponível apenas no aplicativo móvel.",
        ErrorType.Validation));
    }

    if (!_accountSession.IsAuthenticated || !_subscriptionState.HasActiveAccess)
    {
      return Result.Failure(new Error(
        AudioClientErrors.InactiveSubscriptionCode,
        "Apenas assinantes ativos podem baixar áudios para ouvir offline.",
        ErrorType.Forbidden));
    }

    if (IsDownloading)
    {
      return Result.Failure(new Error(
        "audio.offline_download_in_progress",
        "Já existe um download de áudio em andamento. Aguarde a conclusão.",
        ErrorType.Conflict));
    }

    return Result.Success();
  }

  private async Task<Result<int>> RunBatchAsync(
    string batchKey,
    Func<CancellationToken, Task<Result<int>>> work,
    CancellationToken ct)
  {
    using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
    _activeDownloadCts = linkedCts;

    IsDownloading = true;
    ActiveBatchKey = batchKey;
    CompletedInBatch = 0;
    TotalInBatch = 0;
    LastErrorMessage = null;
    NotifyChanged();

    try
    {
      var result = await work(linkedCts.Token);
      if (result.IsFailure)
      {
        LastErrorMessage = result.Error.Message;
      }

      await RefreshIndexAsync(CancellationToken.None);
      return result;
    }
    finally
    {
      _activeDownloadCts = null;
      IsDownloading = false;
      ActiveBatchKey = null;
      CompletedInBatch = 0;
      TotalInBatch = 0;
      NotifyChanged();
    }
  }

  private async Task<Result<int>> DownloadTracksAsync(
    IReadOnlyList<AudioTrackJson> tracks,
    string scope,
    string? subtitle,
    CancellationToken ct)
  {
    TotalInBatch = tracks.Count;
    CompletedInBatch = 0;
    NotifyChanged();

    var downloadedCount = 0;
    foreach (var track in tracks)
    {
      ct.ThrowIfCancellationRequested();

      var singleResult = await DownloadSingleTrackAsync(track, scope, subtitle, ct);
      if (singleResult.IsFailure)
      {
        return Result.Failure<int>(singleResult.Error);
      }

      downloadedCount++;
      CompletedInBatch = downloadedCount;
      NotifyChanged();
    }

    return Result.Success(downloadedCount);
  }

  private async Task<Result> DownloadSingleTrackAsync(
    AudioTrackJson track,
    string scope,
    string? subtitle,
    CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(track.AudioUrl))
    {
      return Result.Failure(new Error(
        "audio.offline_missing_url",
        $"URL de download ausente para a faixa {track.Title}.",
        ErrorType.ExternalFailure));
    }

    try
    {
      using var response = await _downloadHttp.Client.GetAsync(
        track.AudioUrl,
        HttpCompletionOption.ResponseHeadersRead,
        ct);

      if (!response.IsSuccessStatusCode)
      {
        return Result.Failure(new Error(
          "audio.offline_http_error",
          "Não foi possível baixar o áudio do servidor de mídia. Tente novamente.",
          ErrorType.ExternalFailure));
      }

      await using var stream = await response.Content.ReadAsStreamAsync(ct);
      var saveResult = await _store.SaveTrackStreamAsync(
        new OfflineAudioTrackWriteRequest(
          ResourceKey: track.ResourceKey,
          Scope: scope,
          Title: track.Title,
          Subtitle: subtitle,
          SectionKey: track.SectionKey,
          DurationSeconds: track.DurationSeconds,
          DownloadedAtUtc: _timeProvider.GetUtcNow()),
        stream,
        ct);

      if (saveResult.IsFailure)
      {
        return Result.Failure(saveResult.Error);
      }

      _downloadedKeys.Add(track.ResourceKey);
      return Result.Success();
    }
    catch (OperationCanceledException)
    {
      return Result.Failure(new Error(
        "audio.offline_cancelled",
        "Download cancelado.",
        ErrorType.Validation));
    }
    catch (HttpRequestException)
    {
      return Result.Failure(new Error(
        "audio.offline_network_error",
        "Sem conexão com a internet para concluir o download do áudio.",
        ErrorType.ExternalFailure));
    }
  }

  private void OnSubscriptionOrSessionChanged()
  {
    if (!_store.IsSupported)
    {
      return;
    }

    // ADR-0057: ao confirmar online que a assinatura está inativa ou ao sair da conta, limpa automaticamente audio_cache/.
    var shouldPurge = !_accountSession.IsAuthenticated
      || (_subscriptionState.IsLoaded && !_subscriptionState.IsOffline && !_subscriptionState.HasActiveAccess);

    if (shouldPurge)
    {
      _ = PurgeSilentlyAsync();
    }
  }

  private async Task PurgeSilentlyAsync()
  {
    try
    {
      await ClearAllDownloadsAsync(CancellationToken.None);
    }
    catch
    {
      // Melhor esforço na limpeza automática em segundo plano.
    }
  }

  private static string BuildLiturgyPrefix(DateOnly date) =>
    $"liturgy:{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}:";

  private static string BuildBibleChapterKey(int canonicalIndex) =>
    $"bible:chapter:{canonicalIndex.ToString(CultureInfo.InvariantCulture)}";

  private void NotifyChanged() => Changed?.Invoke();

  /// <inheritdoc />
  public void Dispose()
  {
    _subscriptionState.Changed -= OnSubscriptionOrSessionChanged;
    _accountSession.Changed -= OnSubscriptionOrSessionChanged;
    CancelActiveDownload();
  }
}
