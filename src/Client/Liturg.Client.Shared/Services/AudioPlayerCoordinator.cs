using System.Globalization;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.SharedKernel;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Metadados leves de um capítulo do Desafio Bíblico já conhecido pela tela para montagem progressiva da playlist.
/// </summary>
/// <param name="CanonicalIndex">Índice canônico global do capítulo (1 a 1.301).</param>
/// <param name="Title">Título amigável do capítulo (ex.: <c>Gênesis 1</c>).</param>
public sealed record BibleDayChapterAudioDescriptor(int CanonicalIndex, string Title);

/// <summary>
/// Descreve a origem lógica da playlist atualmente carregada no player para permitir renovação
/// automática de Presigned URLs após expiração de 15 minutos (ADR-0057).
/// </summary>
internal abstract record AudioPlaylistSource
{
  internal sealed record LiturgyWord(DateOnly Date) : AudioPlaylistSource;
  internal sealed record BibleDay(int DayNumber) : AudioPlaylistSource;
  internal sealed record BibleChapter(int CanonicalIndex) : AudioPlaylistSource;
  internal sealed record FreeSample() : AudioPlaylistSource;
}

/// <summary>
/// Coordena o fluxo de reprodução de áudio narrado entre <see cref="IAudioApiClient"/>,
/// <see cref="IAudioPlaybackService"/>, <see cref="SubscriptionStateService"/> e o modal de paywall (ADR-0057).
/// </summary>
public sealed class AudioPlayerCoordinator : IDisposable
{
  private readonly IAudioApiClient _api;
  private readonly IAudioPlaybackService _playback;
  private readonly AccountSessionService _accountSession;
  private readonly SubscriptionStateService _subscriptionState;
  private readonly IOfflineAudioStore _offlineStore;
  private readonly OfflineAudioDownloadManager? _downloadManager;
  private readonly TimeProvider _timeProvider;

  private AudioPlaylistSource? _activeSource;

  /// <summary>
  /// Evento disparado sempre que o estado do player, carregamento ou paywall muda.
  /// </summary>
  public event Action? Changed;

  /// <summary>
  /// Inicializa o coordenador de narração em áudio do cliente.
  /// </summary>
  /// <param name="api">Cliente HTTP do módulo de áudio.</param>
  /// <param name="playback">Motor de reprodução da plataforma atual.</param>
  /// <param name="accountSession">Estado da sessão autenticada.</param>
  /// <param name="subscriptionState">Estado reativo da assinatura ativa.</param>
  /// <param name="offlineStore">Armazenamento offline opcional (SQLite + arquivos locais no Mobile).</param>
  /// <param name="downloadManager">Gerenciador de downloads offline opcional no Mobile.</param>
  /// <param name="timeProvider">Provedor de relógio UTC opcional.</param>
  public AudioPlayerCoordinator(
    IAudioApiClient api,
    IAudioPlaybackService playback,
    AccountSessionService accountSession,
    SubscriptionStateService subscriptionState,
    IOfflineAudioStore? offlineStore = null,
    OfflineAudioDownloadManager? downloadManager = null,
    TimeProvider? timeProvider = null)
  {
    _api = api ?? throw new ArgumentNullException(nameof(api));
    _playback = playback ?? throw new ArgumentNullException(nameof(playback));
    _accountSession = accountSession ?? throw new ArgumentNullException(nameof(accountSession));
    _subscriptionState = subscriptionState ?? throw new ArgumentNullException(nameof(subscriptionState));
    _offlineStore = offlineStore ?? new NullOfflineAudioStore();
    _downloadManager = downloadManager;
    _timeProvider = timeProvider ?? TimeProvider.System;

    _playback.StateChanged += OnPlaybackStateChanged;
    _playback.TrackUrlRefreshRequested += RefreshTrackUrlAsync;
    _subscriptionState.Changed += OnSubscriptionChanged;
  }

  /// <summary>
  /// Indica se o host atual suporta download e reprodução offline de áudios (verdadeiro apenas no Mobile — ADR-0057).
  /// </summary>
  public bool SupportsOfflineDownload => _playback.SupportsOfflineDownload && _offlineStore.IsSupported;

  /// <summary>
  /// Estado atual do motor de reprodução.
  /// </summary>
  public AudioPlayerState PlayerState => _playback.State;

  /// <summary>
  /// Indica se o usuário atual possui acesso liberado à narração completa.
  /// </summary>
  public bool HasActiveSubscription => _accountSession.IsAuthenticated && _subscriptionState.HasActiveAccess;

  /// <summary>
  /// Indica se o usuário está autenticado na conta LITURG.
  /// </summary>
  public bool IsAuthenticated => _accountSession.IsAuthenticated;

  /// <summary>
  /// Indica se há requisição em andamento (carregamento de playlist ou 1ª geração sob demanda).
  /// </summary>
  public bool IsLoading { get; private set; }

  /// <summary>
  /// Mensagem amigável exibida durante o carregamento ou 1ª síntese sob demanda.
  /// </summary>
  public string? LoadingMessage { get; private set; }

  /// <summary>
  /// Última mensagem de erro amigável ocorrida fora do paywall.
  /// </summary>
  public string? LastErrorMessage { get; private set; }

  /// <summary>
  /// Indica se o modal de paywall com amostra gratuita está aberto.
  /// </summary>
  public bool IsPaywallOpen { get; private set; }

  /// <summary>
  /// Título contextual exibido no modal de paywall (ex.: Liturgia da Palavra ou Desafio Bíblico).
  /// </summary>
  public string PaywallContextTitle { get; private set; } = "Narração em Áudio";

  /// <summary>
  /// Indica se a amostra gratuita de 15s está sendo carregada.
  /// </summary>
  public bool IsLoadingSample { get; private set; }

  /// <summary>
  /// Mensagem de erro específica da tentativa de carregar a amostra gratuita.
  /// </summary>
  public string? SampleErrorMessage { get; private set; }

  /// <summary>
  /// Retorna a chave da seção litúrgica atualmente carregada para uma data (ex.: <c>FirstReading</c>, <c>Psalm</c>, <c>SecondReading</c>, <c>Gospel</c>),
  /// ou <c>null</c> se o player estiver em outro conteúdo.
  /// </summary>
  /// <param name="date">Data da tela de Liturgia exibida.</param>
  public string? GetActiveLiturgySectionKey(DateOnly date)
  {
    if (_activeSource is AudioPlaylistSource.LiturgyWord liturgy
        && liturgy.Date == date
        && _playback.State.CurrentTrack is { } current)
    {
      return current.SectionKey;
    }

    return null;
  }

  /// <summary>
  /// Retorna o índice canônico do capítulo bíblico atualmente carregado no player, ou <c>null</c> se outro conteúdo estiver ativo.
  /// </summary>
  public int? GetActiveBibleCanonicalIndex()
  {
    if (_playback.State.CurrentTrack is not { } current)
    {
      return null;
    }

    const string prefix = "bible:chapter:";
    if (current.ResourceKey.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
        && int.TryParse(current.ResourceKey.AsSpan(prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out var index))
    {
      return index;
    }

    return null;
  }

  /// <summary>
  /// Converte o identificador de aba da tela de Liturgia (<c>primeira</c>, <c>salmo</c>, <c>segunda</c>, <c>evangelho</c>)
  /// para a <c>SectionKey</c> utilizada pela API de áudio.
  /// </summary>
  /// <param name="tabId">Identificador de aba da <c>LiturgyScreen</c>.</param>
  /// <returns><c>SectionKey</c> correspondente ou <c>null</c> quando a aba não faz parte da Liturgia da Palavra.</returns>
  public static string? MapLiturgyTabToSectionKey(string? tabId) => tabId switch
  {
    "primeira" => "FirstReading",
    "salmo" => "Psalm",
    "segunda" => "SecondReading",
    "evangelho" => "Gospel",
    _ => null
  };

  /// <summary>
  /// Abre o modal de paywall para conversão de usuários gratuitos.
  /// </summary>
  /// <param name="contextTitle">Contexto amigável exibido no cabeçalho do modal.</param>
  public void OpenPaywall(string? contextTitle = null)
  {
    PaywallContextTitle = string.IsNullOrWhiteSpace(contextTitle) ? "Narração em Áudio" : contextTitle.Trim();
    SampleErrorMessage = null;
    IsPaywallOpen = true;
    NotifyChanged();
  }

  /// <summary>
  /// Fecha o modal de paywall e pausa a amostra gratuita caso esteja em reprodução.
  /// </summary>
  public async Task ClosePaywallAsync()
  {
    IsPaywallOpen = false;
    SampleErrorMessage = null;
    if (_playback.State.IsSampleMode)
    {
      await _playback.StopAndClearAsync();
      _activeSource = null;
    }

    NotifyChanged();
  }

  /// <summary>
  /// Carrega e reproduz a playlist da Liturgia da Palavra para a data selecionada.
  /// Caso o usuário não seja assinante ativo, abre o modal de paywall.
  /// </summary>
  /// <param name="date">Data da liturgia.</param>
  /// <param name="startSectionKey">Seção inicial opcional (<c>FirstReading</c>, <c>Psalm</c>, <c>SecondReading</c>, <c>Gospel</c>).</param>
  /// <param name="ct">Token de cancelamento.</param>
  public async Task PlayLiturgyWordAsync(DateOnly date, string? startSectionKey = null, CancellationToken ct = default)
  {
    // Se a mesma liturgia já estiver carregada e a URL ainda for válida, apenas seleciona/retoma a faixa.
    if (_activeSource is AudioPlaylistSource.LiturgyWord loaded && loaded.Date == date && _playback.State.HasActivePlaylist)
    {
      if (!string.IsNullOrWhiteSpace(startSectionKey))
      {
        var idx = FindTrackIndexBySection(_playback.State.Playlist, startSectionKey);
        if (idx >= 0)
        {
          if (idx == _playback.State.CurrentTrackIndex)
          {
            await (_playback.State.IsPlaying ? _playback.PauseAsync(ct) : _playback.PlayAsync(ct));
          }
          else
          {
            await _playback.LoadPlaylistAsync(_playback.State.Playlist, idx, isSampleMode: false, autoPlay: true, ct);
          }

          return;
        }
      }
      else
      {
        await (_playback.State.IsPlaying ? _playback.PauseAsync(ct) : _playback.PlayAsync(ct));
        return;
      }
    }

    // No Mobile, tenta reproduzir diretamente dos arquivos locais baixados (validando tolerância offline de 7 dias).
    if (SupportsOfflineDownload)
    {
      var offlineTracks = await TryLoadOfflineLiturgyTracksAsync(date, ct);
      if (offlineTracks.Count > 0)
      {
        var entitlement = await ValidateOfflinePlaybackEntitlementAsync(ct);
        if (entitlement.IsFailure)
        {
          LastErrorMessage = entitlement.Error.Message;
          NotifyChanged();
          return;
        }

        var offlineStart = string.IsNullOrWhiteSpace(startSectionKey)
          ? 0
          : Math.Max(0, FindTrackIndexBySection(offlineTracks, startSectionKey));

        _activeSource = new AudioPlaylistSource.LiturgyWord(date);
        LastErrorMessage = null;
        await _playback.LoadPlaylistAsync(offlineTracks, offlineStart, isSampleMode: false, autoPlay: true, ct);
        await _offlineStore.TouchLastPlayedAsync(offlineTracks[offlineStart].ResourceKey, _timeProvider.GetUtcNow(), ct);
        return;
      }
    }

    if (!HasActiveSubscription)
    {
      OpenPaywall("Narração da Liturgia da Palavra");
      return;
    }

    BeginLoading("Preparando narração da Liturgia da Palavra…");
    try
    {
      var result = await _api.GetLiturgyWordPlaylistAsync(date, ct);
      if (result.IsFailure)
      {
        HandlePaidApiFailure(result.Error, "Narração da Liturgia da Palavra");
        return;
      }

      var tracks = MapPlaylistTracks(result.Value.Tracks, result.Value.CelebrationTitle);
      if (tracks.Count == 0)
      {
        LastErrorMessage = "Nenhuma faixa de áudio disponível para esta liturgia.";
        return;
      }

      var startIndex = string.IsNullOrWhiteSpace(startSectionKey)
        ? 0
        : Math.Max(0, FindTrackIndexBySection(tracks, startSectionKey));

      _activeSource = new AudioPlaylistSource.LiturgyWord(date);
      await _playback.LoadPlaylistAsync(tracks, startIndex, isSampleMode: false, autoPlay: true, ct);
    }
    finally
    {
      EndLoading();
    }
  }

  /// <summary>
  /// Carrega e reproduz a playlist contínua dos capítulos de um dia do Desafio Bíblico ativo.
  /// Caso o usuário não seja assinante ativo, abre o modal de paywall.
  /// Quando os capítulos do dia já são conhecidos pela tela, resolve primeiro o capítulo inicial e monta os demais
  /// sob demanda (lazy), evitando timeouts em dias com múltiplos capítulos ainda fora do cache.
  /// </summary>
  /// <param name="dayNumber">Número do dia no cronograma ativo.</param>
  /// <param name="startCanonicalIndex">Capítulo inicial opcional dentro da playlist do dia.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <param name="knownChapterIndices">Índices canônicos dos capítulos do dia já carregados pela tela.</param>
  /// <param name="knownChapters">Metadados (índice canônico e título) dos capítulos do dia já carregados pela tela.</param>
  public async Task PlayBibleDayAsync(
    int dayNumber,
    int? startCanonicalIndex = null,
    CancellationToken ct = default,
    IReadOnlyList<int>? knownChapterIndices = null,
    IReadOnlyList<BibleDayChapterAudioDescriptor>? knownChapters = null)
  {
    // Se a playlist do mesmo dia já estiver carregada, navega para o capítulo desejado ou alterna play/pause.
    if (_activeSource is AudioPlaylistSource.BibleDay loaded && loaded.DayNumber == dayNumber && _playback.State.HasActivePlaylist)
    {
      if (startCanonicalIndex.HasValue)
      {
        var idx = FindTrackIndexBySection(_playback.State.Playlist, $"chapter-{startCanonicalIndex.Value}");
        if (idx >= 0)
        {
          if (idx == _playback.State.CurrentTrackIndex)
          {
            await (_playback.State.IsPlaying ? _playback.PauseAsync(ct) : _playback.PlayAsync(ct));
          }
          else
          {
            await _playback.LoadPlaylistAsync(_playback.State.Playlist, idx, isSampleMode: false, autoPlay: true, ct);
          }

          return;
        }
      }
      else
      {
        await (_playback.State.IsPlaying ? _playback.PauseAsync(ct) : _playback.PlayAsync(ct));
        return;
      }
    }

    var chapterDescriptors = ResolveKnownChapterDescriptors(knownChapterIndices, knownChapters);
    var effectiveIndices = chapterDescriptors.Count > 0
      ? chapterDescriptors.Select(c => c.CanonicalIndex).ToArray()
      : null;

    if (SupportsOfflineDownload && effectiveIndices is { Length: > 0 })
    {
      var offlineTracks = await TryLoadOfflineBibleDayTracksAsync(effectiveIndices, ct);
      if (offlineTracks.Count == effectiveIndices.Length)
      {
        var entitlement = await ValidateOfflinePlaybackEntitlementAsync(ct);
        if (entitlement.IsFailure)
        {
          LastErrorMessage = entitlement.Error.Message;
          NotifyChanged();
          return;
        }

        var offlineStart = startCanonicalIndex.HasValue
          ? Math.Max(0, FindTrackIndexBySection(offlineTracks, $"chapter-{startCanonicalIndex.Value}"))
          : 0;

        _activeSource = new AudioPlaylistSource.BibleDay(dayNumber);
        LastErrorMessage = null;
        await _playback.LoadPlaylistAsync(offlineTracks, offlineStart, isSampleMode: false, autoPlay: true, ct);
        await _offlineStore.TouchLastPlayedAsync(offlineTracks[offlineStart].ResourceKey, _timeProvider.GetUtcNow(), ct);
        return;
      }
    }

    if (!HasActiveSubscription)
    {
      OpenPaywall("Narração do Desafio Bíblico");
      return;
    }

    var subtitle = $"Desafio Bíblico · Dia {dayNumber}";

    // Fluxo progressivo: quando a tela já conhece os capítulos do dia, resolve apenas o capítulo inicial
    // para iniciar a reprodução rapidamente e mantém os demais capítulos como faixas lazy na playlist.
    if (chapterDescriptors.Count > 0)
    {
      var startIndex = startCanonicalIndex.HasValue
        ? Math.Max(0, FindDescriptorIndex(chapterDescriptors, startCanonicalIndex.Value))
        : 0;

      var initialChapter = chapterDescriptors[startIndex];
      BeginLoading($"Preparando narração de {initialChapter.Title}… Na primeira vez, a síntese pode levar alguns segundos.");
      try
      {
        var firstResult = await _api.GetBibleChapterAsync(initialChapter.CanonicalIndex, ct);
        if (firstResult.IsFailure)
        {
          HandlePaidApiFailure(firstResult.Error, "Narração do Desafio Bíblico");
          return;
        }

        var tracks = new AudioTrackItem[chapterDescriptors.Count];
        for (var i = 0; i < chapterDescriptors.Count; i++)
        {
          if (i == startIndex)
          {
            tracks[i] = MapTrack(firstResult.Value, subtitle);
          }
          else
          {
            var descriptor = chapterDescriptors[i];
            tracks[i] = CreateLazyBibleChapterTrack(descriptor, subtitle);
          }
        }

        _activeSource = new AudioPlaylistSource.BibleDay(dayNumber);
        await _playback.LoadPlaylistAsync(tracks, startIndex, isSampleMode: false, autoPlay: true, ct);
      }
      finally
      {
        EndLoading();
      }

      return;
    }

    BeginLoading("Preparando narração da leitura de hoje… Na primeira vez, a síntese pode levar alguns segundos.");
    try
    {
      var result = await _api.GetBibleDayPlaylistAsync(dayNumber, ct);
      if (result.IsFailure)
      {
        HandlePaidApiFailure(result.Error, "Narração do Desafio Bíblico");
        return;
      }

      var resolvedSubtitle = $"Desafio Bíblico · Dia {result.Value.DayNumber}";
      var tracks = MapPlaylistTracks(result.Value.Tracks, resolvedSubtitle);
      if (tracks.Count == 0)
      {
        LastErrorMessage = "Nenhum capítulo de áudio disponível para este dia.";
        return;
      }

      var startIndex = startCanonicalIndex.HasValue
        ? Math.Max(0, FindTrackIndexBySection(tracks, $"chapter-{startCanonicalIndex.Value}"))
        : 0;

      _activeSource = new AudioPlaylistSource.BibleDay(dayNumber);
      await _playback.LoadPlaylistAsync(tracks, startIndex, isSampleMode: false, autoPlay: true, ct);
    }
    finally
    {
      EndLoading();
    }
  }

  /// <summary>
  /// Carrega e reproduz a faixa individual de um capítulo bíblico (ou pula para ela se o dia já estiver na fila).
  /// </summary>
  /// <param name="canonicalIndex">Índice canônico global do capítulo (1 a 1.301).</param>
  /// <param name="chapterTitle">Título amigável do capítulo (ex.: <c>Gênesis 1</c>).</param>
  /// <param name="ct">Token de cancelamento.</param>
  public async Task PlayBibleChapterAsync(int canonicalIndex, string? chapterTitle = null, CancellationToken ct = default)
  {
    var sectionKey = $"chapter-{canonicalIndex}";
    if (_playback.State.HasActivePlaylist)
    {
      var existingIdx = FindTrackIndexBySection(_playback.State.Playlist, sectionKey);
      if (existingIdx >= 0)
      {
        if (existingIdx == _playback.State.CurrentTrackIndex)
        {
          await (_playback.State.IsPlaying ? _playback.PauseAsync(ct) : _playback.PlayAsync(ct));
        }
        else
        {
          await _playback.LoadPlaylistAsync(_playback.State.Playlist, existingIdx, isSampleMode: false, autoPlay: true, ct);
        }

        return;
      }
    }

    if (SupportsOfflineDownload)
    {
      var offlineTrack = await TryLoadOfflineBibleChapterAsync(canonicalIndex, ct);
      if (offlineTrack is not null)
      {
        var entitlement = await ValidateOfflinePlaybackEntitlementAsync(ct);
        if (entitlement.IsFailure)
        {
          LastErrorMessage = entitlement.Error.Message;
          NotifyChanged();
          return;
        }

        _activeSource = new AudioPlaylistSource.BibleChapter(canonicalIndex);
        LastErrorMessage = null;
        await _playback.LoadPlaylistAsync([offlineTrack], 0, isSampleMode: false, autoPlay: true, ct);
        await _offlineStore.TouchLastPlayedAsync(offlineTrack.ResourceKey, _timeProvider.GetUtcNow(), ct);
        return;
      }
    }

    if (!HasActiveSubscription)
    {
      OpenPaywall("Narração do Desafio Bíblico");
      return;
    }

    var label = string.IsNullOrWhiteSpace(chapterTitle)
      ? "Preparando narração deste capítulo pela primeira vez…"
      : $"Preparando narração de {chapterTitle} pela primeira vez…";

    BeginLoading(label);
    try
    {
      var result = await _api.GetBibleChapterAsync(canonicalIndex, ct);
      if (result.IsFailure)
      {
        HandlePaidApiFailure(result.Error, "Narração do Desafio Bíblico");
        return;
      }

      var track = MapTrack(result.Value, "Desafio Bíblico");
      _activeSource = new AudioPlaylistSource.BibleChapter(canonicalIndex);
      await _playback.LoadPlaylistAsync([track], 0, isSampleMode: false, autoPlay: true, ct);
    }
    finally
    {
      EndLoading();
    }
  }

  /// <summary>
  /// Carrega e reproduz (ou pausa/retoma) a amostra gratuita fixa de ~15s para conversão no paywall.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  public async Task ToggleFreeSampleAsync(CancellationToken ct = default)
  {
    if (_playback.State.IsSampleMode && _playback.State.HasActivePlaylist)
    {
      if (_playback.State.IsPlaying)
      {
        await _playback.PauseAsync(ct);
      }
      else
      {
        await _playback.PlayAsync(ct);
      }

      return;
    }

    IsLoadingSample = true;
    SampleErrorMessage = null;
    NotifyChanged();

    try
    {
      var result = await _api.GetFreeSampleAsync(ct);
      if (result.IsFailure)
      {
        SampleErrorMessage = result.Error.Message;
        return;
      }

      var sample = result.Value;
      var track = new AudioTrackItem(
        TrackId: sample.TrackId,
        ResourceKey: "sample:voice-preview",
        SectionKey: "sample",
        Title: string.IsNullOrWhiteSpace(sample.Title) ? "Amostra da narração LITURG" : sample.Title,
        Subtitle: "Amostra gratuita (~15s)",
        AudioUrl: sample.AudioUrl,
        ExpiresAtUtc: sample.ExpiresAtUtc,
        DurationSeconds: sample.DurationSeconds);

      _activeSource = new AudioPlaylistSource.FreeSample();
      await _playback.LoadPlaylistAsync([track], 0, isSampleMode: true, autoPlay: true, ct);
    }
    finally
    {
      IsLoadingSample = false;
      NotifyChanged();
    }
  }

  /// <summary>
  /// Alterna entre reproduzir e pausar a faixa atual.
  /// </summary>
  public Task TogglePlayPauseAsync(CancellationToken ct = default) =>
    _playback.State.IsPlaying ? _playback.PauseAsync(ct) : _playback.PlayAsync(ct);

  /// <summary>
  /// Reposiciona a faixa atual para o instante em segundos informado.
  /// </summary>
  public Task SeekAsync(double positionSeconds, CancellationToken ct = default) =>
    _playback.SeekAsync(positionSeconds, ct);

  /// <summary>
  /// Avança ou retrocede a reprodução em segundos relativos (ex.: -15 ou +15).
  /// </summary>
  public Task SkipRelativeAsync(double deltaSeconds, CancellationToken ct = default) =>
    _playback.SkipRelativeAsync(deltaSeconds, ct);

  /// <summary>
  /// Avança para a próxima faixa da playlist.
  /// </summary>
  public Task NextTrackAsync(CancellationToken ct = default) => _playback.NextTrackAsync(ct);

  /// <summary>
  /// Retorna para a faixa anterior da playlist.
  /// </summary>
  public Task PreviousTrackAsync(CancellationToken ct = default) => _playback.PreviousTrackAsync(ct);

  /// <summary>
  /// Cicla para a próxima velocidade suportada (<c>0.75x</c> → <c>1x</c> → <c>1.25x</c> → <c>1.5x</c> → <c>0.75x</c>).
  /// </summary>
  public Task CyclePlaybackRateAsync(CancellationToken ct = default)
  {
    var rates = AudioPlayerState.SupportedRates;
    var current = _playback.State.PlaybackRate;
    var currentIdx = -1;
    for (var i = 0; i < rates.Count; i++)
    {
      if (Math.Abs(rates[i] - current) < 0.01)
      {
        currentIdx = i;
        break;
      }
    }

    var nextRate = rates[(currentIdx + 1) % rates.Count];
    return _playback.SetPlaybackRateAsync(nextRate, ct);
  }

  /// <summary>
  /// Interrompe a reprodução e fecha o mini-player.
  /// </summary>
  public async Task StopAndClearAsync(CancellationToken ct = default)
  {
    _activeSource = null;
    LastErrorMessage = null;
    await _playback.StopAndClearAsync(ct);
    NotifyChanged();
  }

  private async Task<Result<AudioTrackItem>> RefreshTrackUrlAsync(AudioTrackItem expiredTrack, CancellationToken ct)
  {
    switch (_activeSource)
    {
      case AudioPlaylistSource.LiturgyWord liturgy:
      {
        var refreshed = await _api.GetLiturgyWordPlaylistAsync(liturgy.Date, ct);
        if (refreshed.IsFailure)
        {
          HandlePaidApiFailure(refreshed.Error, "Narração da Liturgia da Palavra");
          return Result.Failure<AudioTrackItem>(refreshed.Error);
        }

        var match = refreshed.Value.Tracks.FirstOrDefault(t =>
          string.Equals(t.ResourceKey, expiredTrack.ResourceKey, StringComparison.OrdinalIgnoreCase)
          || string.Equals(t.SectionKey, expiredTrack.SectionKey, StringComparison.OrdinalIgnoreCase));

        return match is not null
          ? Result.Success(MapTrack(match, refreshed.Value.CelebrationTitle))
          : Result.Failure<AudioTrackItem>(new Error("audio.track_not_found", "Faixa não encontrada ao renovar URL.", ErrorType.NotFound));
      }

      case AudioPlaylistSource.BibleDay bibleDay:
      {
        if (TryParseBibleCanonicalIndex(expiredTrack.ResourceKey, out var canonicalIndex))
        {
          var refreshedChapter = await _api.GetBibleChapterAsync(canonicalIndex, ct);
          if (refreshedChapter.IsFailure)
          {
            HandlePaidApiFailure(refreshedChapter.Error, "Narração do Desafio Bíblico");
            return Result.Failure<AudioTrackItem>(refreshedChapter.Error);
          }

          return Result.Success(MapTrack(refreshedChapter.Value, $"Desafio Bíblico · Dia {bibleDay.DayNumber}"));
        }

        var refreshed = await _api.GetBibleDayPlaylistAsync(bibleDay.DayNumber, ct);
        if (refreshed.IsFailure)
        {
          HandlePaidApiFailure(refreshed.Error, "Narração do Desafio Bíblico");
          return Result.Failure<AudioTrackItem>(refreshed.Error);
        }

        var match = refreshed.Value.Tracks.FirstOrDefault(t =>
          string.Equals(t.ResourceKey, expiredTrack.ResourceKey, StringComparison.OrdinalIgnoreCase));

        return match is not null
          ? Result.Success(MapTrack(match, $"Desafio Bíblico · Dia {refreshed.Value.DayNumber}"))
          : Result.Failure<AudioTrackItem>(new Error("audio.track_not_found", "Capítulo não encontrado ao renovar URL.", ErrorType.NotFound));
      }

      case AudioPlaylistSource.BibleChapter chapter:
      {
        var refreshed = await _api.GetBibleChapterAsync(chapter.CanonicalIndex, ct);
        if (refreshed.IsFailure)
        {
          HandlePaidApiFailure(refreshed.Error, "Narração do Desafio Bíblico");
          return Result.Failure<AudioTrackItem>(refreshed.Error);
        }

        return Result.Success(MapTrack(refreshed.Value, "Desafio Bíblico"));
      }

      case AudioPlaylistSource.FreeSample:
      {
        var refreshed = await _api.GetFreeSampleAsync(ct);
        if (refreshed.IsFailure)
        {
          return Result.Failure<AudioTrackItem>(refreshed.Error);
        }

        var s = refreshed.Value;
        return Result.Success(new AudioTrackItem(
          s.TrackId,
          "sample:voice-preview",
          "sample",
          string.IsNullOrWhiteSpace(s.Title) ? "Amostra da narração LITURG" : s.Title,
          "Amostra gratuita (~15s)",
          s.AudioUrl,
          s.ExpiresAtUtc,
          s.DurationSeconds));
      }

      default:
        return Result.Failure<AudioTrackItem>(new Error("audio.no_source", "Origem da faixa indisponível para renovação.", ErrorType.Validation));
    }
  }

  private void HandlePaidApiFailure(Error error, string paywallContext)
  {
    if (error.ErrorType == ErrorType.Forbidden
        || string.Equals(error.Code, AudioClientErrors.InactiveSubscriptionCode, StringComparison.OrdinalIgnoreCase))
    {
      _subscriptionState.MarkAccessRevoked();
      OpenPaywall(paywallContext);
      return;
    }

    if (error.ErrorType == ErrorType.Unauthorized)
    {
      OpenPaywall(paywallContext);
      return;
    }

    LastErrorMessage = error.Message;
  }

  private void BeginLoading(string message)
  {
    IsLoading = true;
    LoadingMessage = message;
    LastErrorMessage = null;
    NotifyChanged();
  }

  private void EndLoading()
  {
    IsLoading = false;
    LoadingMessage = null;
    NotifyChanged();
  }

  private static IReadOnlyList<AudioTrackItem> MapPlaylistTracks(
    IReadOnlyList<AudioTrackJson> tracks,
    string? subtitle) =>
    tracks.Select(t => MapTrack(t, subtitle)).ToArray();

  private static AudioTrackItem MapTrack(AudioTrackJson track, string? subtitle) =>
    new(
      TrackId: track.TrackId,
      ResourceKey: track.ResourceKey,
      SectionKey: track.SectionKey,
      Title: track.Title,
      Subtitle: subtitle,
      AudioUrl: track.AudioUrl,
      ExpiresAtUtc: track.ExpiresAtUtc,
      DurationSeconds: track.DurationSeconds);

  private static int FindTrackIndexBySection(IReadOnlyList<AudioTrackItem> tracks, string sectionKey)
  {
    for (var i = 0; i < tracks.Count; i++)
    {
      if (string.Equals(tracks[i].SectionKey, sectionKey, StringComparison.OrdinalIgnoreCase))
      {
        return i;
      }
    }

    return -1;
  }

  private static IReadOnlyList<BibleDayChapterAudioDescriptor> ResolveKnownChapterDescriptors(
    IReadOnlyList<int>? knownChapterIndices,
    IReadOnlyList<BibleDayChapterAudioDescriptor>? knownChapters)
  {
    if (knownChapters is { Count: > 0 })
    {
      return knownChapters;
    }

    if (knownChapterIndices is { Count: > 0 })
    {
      return knownChapterIndices
        .Select(idx => new BibleDayChapterAudioDescriptor(idx, $"Capítulo {idx}"))
        .ToArray();
    }

    return [];
  }

  private static int FindDescriptorIndex(
    IReadOnlyList<BibleDayChapterAudioDescriptor> descriptors,
    int canonicalIndex)
  {
    for (var i = 0; i < descriptors.Count; i++)
    {
      if (descriptors[i].CanonicalIndex == canonicalIndex)
      {
        return i;
      }
    }

    return -1;
  }

  private static AudioTrackItem CreateLazyBibleChapterTrack(
    BibleDayChapterAudioDescriptor descriptor,
    string subtitle) =>
    new(
      TrackId: Guid.Empty,
      ResourceKey: $"bible:chapter:{descriptor.CanonicalIndex.ToString(CultureInfo.InvariantCulture)}",
      SectionKey: $"chapter-{descriptor.CanonicalIndex.ToString(CultureInfo.InvariantCulture)}",
      Title: string.IsNullOrWhiteSpace(descriptor.Title) ? $"Capítulo {descriptor.CanonicalIndex}" : descriptor.Title,
      Subtitle: subtitle,
      AudioUrl: string.Empty,
      ExpiresAtUtc: DateTimeOffset.MinValue,
      DurationSeconds: null);

  private static bool TryParseBibleCanonicalIndex(string? resourceKey, out int canonicalIndex)
  {
    const string prefix = "bible:chapter:";
    if (!string.IsNullOrWhiteSpace(resourceKey)
        && resourceKey.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
        && int.TryParse(resourceKey.AsSpan(prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out canonicalIndex)
        && canonicalIndex > 0)
    {
      return true;
    }

    canonicalIndex = 0;
    return false;
  }

  private Task<Result> ValidateOfflinePlaybackEntitlementAsync(CancellationToken ct) =>
    _downloadManager is not null
      ? _downloadManager.EnforceOfflineEntitlementAsync(ct)
      : Task.FromResult(HasActiveSubscription
        ? Result.Success()
        : Result.Failure(new Error(
          "audio.offline_entitlement_expired",
          "Conecte-se à internet para validar sua assinatura antes de ouvir áudios offline.",
          ErrorType.Forbidden)));

  private async Task<IReadOnlyList<AudioTrackItem>> TryLoadOfflineLiturgyTracksAsync(DateOnly date, CancellationToken ct)
  {
    var prefix = $"liturgy:{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}:";
    var records = await _offlineStore.ListByResourcePrefixAsync(prefix, ct);
    if (records.Count == 0)
    {
      return [];
    }

    var ordered = records
      .OrderBy(r => GetLiturgySectionOrder(r.SectionKey))
      .ThenBy(r => r.ResourceKey, StringComparer.OrdinalIgnoreCase);

    var tracks = new List<AudioTrackItem>();
    foreach (var record in ordered)
    {
      var path = _offlineStore.ResolveExistingFilePath(record);
      if (path is not null)
      {
        tracks.Add(MapOfflineRecord(record, path));
      }
    }

    return tracks;
  }

  private async Task<IReadOnlyList<AudioTrackItem>> TryLoadOfflineBibleDayTracksAsync(
    IReadOnlyList<int> canonicalIndices,
    CancellationToken ct)
  {
    var tracks = new List<AudioTrackItem>(canonicalIndices.Count);
    foreach (var idx in canonicalIndices)
    {
      var track = await TryLoadOfflineBibleChapterAsync(idx, ct);
      if (track is null)
      {
        return [];
      }

      tracks.Add(track);
    }

    return tracks;
  }

  private async Task<AudioTrackItem?> TryLoadOfflineBibleChapterAsync(int canonicalIndex, CancellationToken ct)
  {
    var key = $"bible:chapter:{canonicalIndex.ToString(CultureInfo.InvariantCulture)}";
    var record = await _offlineStore.TryGetAsync(key, ct);
    if (record is null)
    {
      return null;
    }

    var path = _offlineStore.ResolveExistingFilePath(record);
    return path is null ? null : MapOfflineRecord(record, path);
  }

  private static AudioTrackItem MapOfflineRecord(OfflineAudioTrackRecord record, string localFilePath) =>
    new(
      TrackId: Guid.Empty,
      ResourceKey: record.ResourceKey,
      SectionKey: record.SectionKey,
      Title: record.Title,
      Subtitle: record.Subtitle,
      AudioUrl: localFilePath,
      ExpiresAtUtc: DateTimeOffset.MaxValue,
      DurationSeconds: record.DurationSeconds,
      IsLocalFile: true);

  private static int GetLiturgySectionOrder(string sectionKey) => sectionKey switch
  {
    "FirstReading" => 0,
    "Psalm" => 1,
    "SecondReading" => 2,
    "Gospel" => 3,
    _ => 99
  };

  private void OnPlaybackStateChanged() => NotifyChanged();

  private void OnSubscriptionChanged() => NotifyChanged();

  private void NotifyChanged() => Changed?.Invoke();

  /// <inheritdoc />
  public void Dispose()
  {
    _playback.StateChanged -= OnPlaybackStateChanged;
    _playback.TrackUrlRefreshRequested -= RefreshTrackUrlAsync;
    _subscriptionState.Changed -= OnSubscriptionChanged;
  }
}
