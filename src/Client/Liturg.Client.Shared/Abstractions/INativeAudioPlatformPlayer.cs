namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Tipos de comandos remotos recebidos da tela bloqueada, notificação de mídia, fones Bluetooth ou CarPlay/Android Auto.
/// </summary>
public enum NativeMediaRemoteCommandKind
{
  /// <summary>Iniciar ou retomar reprodução.</summary>
  Play,
  /// <summary>Pausar reprodução.</summary>
  Pause,
  /// <summary>Alternar entre reproduzir e pausar.</summary>
  TogglePlayPause,
  /// <summary>Avançar para a próxima faixa da playlist.</summary>
  Next,
  /// <summary>Voltar para a faixa anterior ou início da faixa atual.</summary>
  Previous,
  /// <summary>Avançar 15 segundos na faixa atual.</summary>
  SkipForward15,
  /// <summary>Retroceder 15 segundos na faixa atual.</summary>
  SkipBackward15,
  /// <summary>Reposicionar para o instante absoluto especificado em segundos.</summary>
  SeekTo,
  /// <summary>Interromper a reprodução e encerrar o player.</summary>
  Stop
}

/// <summary>
/// Comando remoto emitido pela camada nativa (MediaSession no Android / MPRemoteCommandCenter no iOS).
/// </summary>
/// <param name="Kind">Tipo de comando solicitado.</param>
/// <param name="SeekPositionSeconds">Instante absoluto em segundos quando <paramref name="Kind"/> for <see cref="NativeMediaRemoteCommandKind.SeekTo"/>.</param>
public sealed record NativeMediaRemoteCommand(
  NativeMediaRemoteCommandKind Kind,
  double? SeekPositionSeconds = null);

/// <summary>
/// Descrição da fonte de áudio e dos metadados enviados ao player nativo da plataforma.
/// </summary>
/// <param name="UriOrPath">Presigned URL HTTPS remota ou caminho absoluto de arquivo local em <c>audio_cache/</c>.</param>
/// <param name="IsLocalFile">Indica se <paramref name="UriOrPath"/> é um arquivo local.</param>
/// <param name="Title">Título da faixa exibido na notificação e na tela bloqueada.</param>
/// <param name="Subtitle">Subtítulo contextual exibido na notificação e na tela bloqueada.</param>
/// <param name="DurationSeconds">Duração conhecida em segundos (ou 0 quando desconhecida).</param>
/// <param name="CanGoPrevious">Indica se o controle de faixa anterior deve ficar habilitado.</param>
/// <param name="CanGoNext">Indica se o controle de próxima faixa deve ficar habilitado.</param>
public sealed record NativeAudioSource(
  string UriOrPath,
  bool IsLocalFile,
  string Title,
  string Subtitle,
  double DurationSeconds,
  bool CanGoPrevious,
  bool CanGoNext);

/// <summary>
/// Abstração de baixo nível do motor de mídia nativo (.NET MAUI Android/iOS) utilizada por
/// <see cref="Services.NativeAudioPlaybackService"/> para manter a lógica de playlist e renovação de URLs
/// 100% testável em testes unitários (ADR-0057).
/// </summary>
public interface INativeAudioPlatformPlayer : IAsyncDisposable
{
  /// <summary>Disparado periodicamente com a posição atual de reprodução em segundos.</summary>
  event Action<double>? PositionChanged;

  /// <summary>Disparado quando a duração total real da faixa é determinada pelo motor nativo.</summary>
  event Action<double>? DurationChanged;

  /// <summary>Disparado quando o estado de reprodução ou buffer muda.</summary>
  event Action<bool, bool>? PlayStateChanged;

  /// <summary>Disparado quando a faixa atual termina de tocar completamente.</summary>
  event Action? TrackEnded;

  /// <summary>Disparado quando ocorre erro de mídia no player nativo.</summary>
  event Action<string>? PlaybackError;

  /// <summary>Disparado quando o usuário aciona controles na tela bloqueada, notificação ou Bluetooth.</summary>
  event Action<NativeMediaRemoteCommand>? RemoteCommandReceived;

  /// <summary>
  /// Carrega uma nova fonte de áudio (URL remota ou arquivo local) e opcionalmente inicia a reprodução.
  /// </summary>
  /// <param name="source">Fonte e metadados da faixa.</param>
  /// <param name="playbackRate">Velocidade de reprodução inicial.</param>
  /// <param name="autoPlay">Quando <c>true</c>, inicia a reprodução assim que o buffer estiver pronto.</param>
  /// <param name="startPositionSeconds">Posição inicial em segundos.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task LoadAsync(
    NativeAudioSource source,
    double playbackRate,
    bool autoPlay,
    double startPositionSeconds,
    CancellationToken ct = default);

  /// <summary>Inicia ou retoma a reprodução da faixa carregada.</summary>
  Task PlayAsync(CancellationToken ct = default);

  /// <summary>Pausa a reprodução atual mantendo a posição.</summary>
  Task PauseAsync(CancellationToken ct = default);

  /// <summary>Reposiciona a reprodução para o instante em segundos informado.</summary>
  Task SeekAsync(double positionSeconds, CancellationToken ct = default);

  /// <summary>Atualiza a taxa de velocidade de reprodução no player nativo.</summary>
  Task SetPlaybackRateAsync(double rate, CancellationToken ct = default);

  /// <summary>Interrompe a reprodução, libera foco de áudio e encerra a notificação persistente.</summary>
  Task StopAsync(CancellationToken ct = default);
}
