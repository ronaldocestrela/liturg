using Liturg.SharedKernel;

namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Representa uma faixa individual carregada na fila do player de áudio multiplataforma.
/// </summary>
/// <param name="TrackId">Identificador único da faixa no servidor.</param>
/// <param name="ResourceKey">Chave canônica do recurso narrado (ex.: <c>liturgy:2026-12-30:gospel</c> ou <c>bible:chapter:1</c>).</param>
/// <param name="SectionKey">Chave curta da seção litúrgica (<c>FirstReading</c>, <c>Psalm</c>, <c>SecondReading</c>, <c>Gospel</c>) ou capítulo (<c>chapter-1</c>).</param>
/// <param name="Title">Título amigável exibido ao usuário.</param>
/// <param name="Subtitle">Subtítulo contextual opcional (ex.: celebração litúrgica ou dia do Desafio Bíblico).</param>
/// <param name="AudioUrl">Presigned URL temporária ou caminho de arquivo local (Fase 4).</param>
/// <param name="ExpiresAtUtc">Instante UTC de expiração da Presigned URL remota.</param>
/// <param name="DurationSeconds">Duração estimada em segundos inteiros, quando conhecida.</param>
/// <param name="IsLocalFile">Indica se <paramref name="AudioUrl"/> aponta para um arquivo MP3 salvo localmente em <c>audio_cache/</c>.</param>
public sealed record AudioTrackItem(
  Guid TrackId,
  string ResourceKey,
  string SectionKey,
  string Title,
  string? Subtitle,
  string AudioUrl,
  DateTimeOffset ExpiresAtUtc,
  int? DurationSeconds,
  bool IsLocalFile = false);

/// <summary>
/// Estado reativo imutável do player de áudio compartilhado entre Web/PWA e Mobile (ADR-0057).
/// </summary>
/// <param name="Playlist">Lista ordenada de faixas atualmente carregadas.</param>
/// <param name="CurrentTrackIndex">Índice da faixa atual na <paramref name="Playlist"/> (ou <c>-1</c> quando vazia).</param>
/// <param name="IsPlaying">Indica se o áudio está em reprodução ativa.</param>
/// <param name="IsBuffering">Indica se o player está carregando/aguardando buffer.</param>
/// <param name="PositionSeconds">Posição atual de reprodução em segundos.</param>
/// <param name="DurationSeconds">Duração total conhecida da faixa atual em segundos.</param>
/// <param name="PlaybackRate">Velocidade de reprodução ativa (<c>0.75</c>, <c>1.0</c>, <c>1.25</c> ou <c>1.5</c>).</param>
/// <param name="IsSampleMode">Indica se o player está reproduzindo a amostra gratuita fixa do paywall.</param>
/// <param name="ErrorMessage">Mensagem amigável de erro de mídia, quando houver.</param>
public sealed record AudioPlayerState(
  IReadOnlyList<AudioTrackItem> Playlist,
  int CurrentTrackIndex,
  bool IsPlaying,
  bool IsBuffering,
  double PositionSeconds,
  double DurationSeconds,
  double PlaybackRate,
  bool IsSampleMode,
  string? ErrorMessage = null)
{
  /// <summary>
  /// Estado inicial vazio do player de áudio.
  /// </summary>
  public static AudioPlayerState Empty { get; } = new(
    Playlist: [],
    CurrentTrackIndex: -1,
    IsPlaying: false,
    IsBuffering: false,
    PositionSeconds: 0,
    DurationSeconds: 0,
    PlaybackRate: 1.0,
    IsSampleMode: false,
    ErrorMessage: null);

  /// <summary>
  /// Velocidades suportadas pelo player do LITURG.
  /// </summary>
  public static IReadOnlyList<double> SupportedRates { get; } = [0.75, 1.0, 1.25, 1.5];

  /// <summary>
  /// Indica se há ao menos uma faixa carregada na playlist.
  /// </summary>
  public bool HasActivePlaylist => Playlist.Count > 0 && CurrentTrackIndex >= 0 && CurrentTrackIndex < Playlist.Count;

  /// <summary>
  /// Faixa atualmente selecionada ou <c>null</c> quando o player está vazio.
  /// </summary>
  public AudioTrackItem? CurrentTrack => HasActivePlaylist ? Playlist[CurrentTrackIndex] : null;

  /// <summary>
  /// Indica se existe uma faixa anterior disponível na playlist.
  /// </summary>
  public bool CanGoPrevious => HasActivePlaylist && CurrentTrackIndex > 0;

  /// <summary>
  /// Indica se existe uma próxima faixa disponível na playlist.
  /// </summary>
  public bool CanGoNext => HasActivePlaylist && CurrentTrackIndex < Playlist.Count - 1;
}

/// <summary>
/// Abstração multiplataforma do motor de reprodução de áudio (HTML5/JS na Web; player nativo no .NET MAUI — ADR-0057).
/// </summary>
public interface IAudioPlaybackService : IAsyncDisposable
{
  /// <summary>
  /// Estado atual do player.
  /// </summary>
  AudioPlayerState State { get; }

  /// <summary>
  /// Indica se o host atual suporta download offline de faixas (falso na Web/PWA; verdadeiro no Mobile na Fase 4).
  /// </summary>
  bool SupportsOfflineDownload { get; }

  /// <summary>
  /// Evento disparado sempre que o <see cref="State"/> é atualizado.
  /// </summary>
  event Action? StateChanged;

  /// <summary>
  /// Callback opcional registrado pelo coordenador para renovar uma Presigned URL expirada antes de retomar a reprodução.
  /// </summary>
  event Func<AudioTrackItem, CancellationToken, Task<Result<AudioTrackItem>>>? TrackUrlRefreshRequested;

  /// <summary>
  /// Carrega uma playlist de faixas e posiciona no índice informado.
  /// </summary>
  /// <param name="tracks">Faixas ordenadas da playlist.</param>
  /// <param name="startIndex">Índice inicial (padrão 0).</param>
  /// <param name="isSampleMode">Indica se a reprodução é da amostra gratuita do paywall.</param>
  /// <param name="autoPlay">Quando <c>true</c>, inicia a reprodução imediatamente.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task LoadPlaylistAsync(
    IReadOnlyList<AudioTrackItem> tracks,
    int startIndex = 0,
    bool isSampleMode = false,
    bool autoPlay = true,
    CancellationToken ct = default);

  /// <summary>
  /// Inicia ou retoma a reprodução da faixa atual (renovando a Presigned URL se expirada).
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  Task PlayAsync(CancellationToken ct = default);

  /// <summary>
  /// Pausa a reprodução atual mantendo a posição.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  Task PauseAsync(CancellationToken ct = default);

  /// <summary>
  /// Reposiciona a reprodução para o instante absoluto informado em segundos.
  /// </summary>
  /// <param name="positionSeconds">Nova posição em segundos.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task SeekAsync(double positionSeconds, CancellationToken ct = default);

  /// <summary>
  /// Avança ou retrocede a reprodução em segundos relativos (ex.: <c>-15</c> ou <c>+15</c>).
  /// </summary>
  /// <param name="deltaSeconds">Deslocamento relativo em segundos.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task SkipRelativeAsync(double deltaSeconds, CancellationToken ct = default);

  /// <summary>
  /// Avança para a próxima faixa da playlist, quando disponível.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  Task NextTrackAsync(CancellationToken ct = default);

  /// <summary>
  /// Retorna para a faixa anterior da playlist (ou reinicia a faixa atual se já avançou mais de 3 segundos).
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  Task PreviousTrackAsync(CancellationToken ct = default);

  /// <summary>
  /// Atualiza a velocidade de reprodução (<c>0.75</c>, <c>1.0</c>, <c>1.25</c> ou <c>1.5</c>).
  /// </summary>
  /// <param name="rate">Nova taxa de velocidade.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task SetPlaybackRateAsync(double rate, CancellationToken ct = default);

  /// <summary>
  /// Interrompe a reprodução e limpa a playlist ativa do player.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  Task StopAndClearAsync(CancellationToken ct = default);
}
