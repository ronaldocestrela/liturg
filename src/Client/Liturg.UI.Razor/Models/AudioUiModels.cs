namespace Liturg.UI.Razor.Models;

/// <summary>
/// Modelo de apresentação do mini-player de áudio compartilhado (<c>AudioMiniPlayer.razor</c>).
/// </summary>
/// <param name="Title">Título da faixa em reprodução.</param>
/// <param name="Subtitle">Subtítulo contextual (ex.: celebração litúrgica ou dia do Desafio Bíblico).</param>
/// <param name="CurrentTrackNumber">Número 1-based da faixa atual na fila.</param>
/// <param name="TotalTracks">Total de faixas na fila.</param>
/// <param name="IsPlaying">Indica se a reprodução está ativa.</param>
/// <param name="IsBuffering">Indica se o áudio está carregando/aguardando buffer.</param>
/// <param name="PositionSeconds">Posição atual em segundos.</param>
/// <param name="DurationSeconds">Duração total conhecida em segundos.</param>
/// <param name="PlaybackRate">Velocidade de reprodução atual (ex.: <c>1.0</c>, <c>1.25</c>).</param>
/// <param name="CanGoPrevious">Indica se existe faixa anterior.</param>
/// <param name="CanGoNext">Indica se existe próxima faixa.</param>
/// <param name="IsSampleMode">Indica se está reproduzindo a amostra gratuita fixa de 15s.</param>
/// <param name="ErrorMessage">Mensagem de erro amigável, quando houver.</param>
public sealed record AudioMiniPlayerModel(
  string Title,
  string? Subtitle,
  int CurrentTrackNumber,
  int TotalTracks,
  bool IsPlaying,
  bool IsBuffering,
  double PositionSeconds,
  double DurationSeconds,
  double PlaybackRate,
  bool CanGoPrevious,
  bool CanGoNext,
  bool IsSampleMode,
  string? ErrorMessage = null);

/// <summary>
/// Modelo de apresentação do modal de paywall da narração em áudio com amostra fixa gratuita de 15s.
/// </summary>
/// <param name="IsOpen">Indica se o modal está visível.</param>
/// <param name="ContextTitle">Título contextual da origem (Liturgia da Palavra ou Desafio Bíblico).</param>
/// <param name="IsAuthenticated">Indica se o usuário já entrou na conta LITURG.</param>
/// <param name="IsLoadingSample">Indica se a amostra gratuita está sendo carregada.</param>
/// <param name="IsPlayingSample">Indica se a amostra gratuita está tocando no momento.</param>
/// <param name="SamplePositionSeconds">Posição atual da amostra em segundos.</param>
/// <param name="SampleDurationSeconds">Duração total da amostra em segundos.</param>
/// <param name="ErrorMessage">Mensagem de erro amigável ao tentar tocar a amostra.</param>
public sealed record AudioPaywallModalModel(
  bool IsOpen,
  string ContextTitle,
  bool IsAuthenticated,
  bool IsLoadingSample,
  bool IsPlayingSample,
  double SamplePositionSeconds,
  double SampleDurationSeconds,
  string? ErrorMessage = null);

/// <summary>
/// Estado de apresentação da barra de áudio integrada à tela de Liturgia Diária.
/// </summary>
/// <param name="HasActiveSubscription">Indica se o usuário tem assinatura ativa.</param>
/// <param name="IsLoading">Indica se a playlist da Liturgia está sendo carregada.</param>
/// <param name="LoadingMessage">Mensagem amigável durante o carregamento.</param>
/// <param name="ActiveSectionKey">Chave da seção atualmente ativa no player (<c>FirstReading</c>, <c>Psalm</c>, <c>SecondReading</c>, <c>Gospel</c>).</param>
/// <param name="IsPlaying">Indica se o áudio da Liturgia está tocando neste momento.</param>
/// <param name="ErrorMessage">Mensagem de erro amigável, quando houver.</param>
/// <param name="SupportsOfflineDownload">Indica se o host atual (Mobile) suporta download offline (ADR-0057).</param>
/// <param name="IsDownloadedOffline">Indica se a Liturgia exibida já possui faixas baixadas neste dispositivo.</param>
/// <param name="IsDownloadingOffline">Indica se há download offline em andamento para esta Liturgia.</param>
/// <param name="DownloadProgressLabel">Rótulo opcional de progresso do download (ex.: <c>Baixando 2/4…</c>).</param>
public sealed record LiturgyAudioActionModel(
  bool HasActiveSubscription,
  bool IsLoading,
  string? LoadingMessage,
  string? ActiveSectionKey,
  bool IsPlaying,
  string? ErrorMessage = null,
  bool SupportsOfflineDownload = false,
  bool IsDownloadedOffline = false,
  bool IsDownloadingOffline = false,
  string? DownloadProgressLabel = null);

/// <summary>
/// Estado de apresentação das ações de áudio integradas à tela do Desafio Bíblico (<c>/biblia</c>).
/// </summary>
/// <param name="HasActiveSubscription">Indica se o usuário tem assinatura ativa.</param>
/// <param name="IsLoading">Indica se um capítulo ou dia está sendo carregado/sintetizado.</param>
/// <param name="LoadingMessage">Mensagem amigável (ex.: 1ª geração de capítulo no ElevenLabs).</param>
/// <param name="ActiveCanonicalIndex">Índice canônico do capítulo atualmente carregado no player, se houver.</param>
/// <param name="IsPlaying">Indica se o capítulo ativo está em reprodução.</param>
/// <param name="ErrorMessage">Mensagem de erro amigável, quando houver.</param>
/// <param name="SupportsOfflineDownload">Indica se o host atual (Mobile) suporta download offline (ADR-0057).</param>
/// <param name="IsViewingDayDownloadedOffline">Indica se todos os capítulos do dia exibido já estão baixados offline.</param>
/// <param name="IsDownloadingOffline">Indica se o dia exibido está sendo baixado no momento.</param>
/// <param name="DownloadProgressLabel">Rótulo opcional de progresso do download.</param>
public sealed record BibleAudioActionModel(
  bool HasActiveSubscription,
  bool IsLoading,
  string? LoadingMessage,
  int? ActiveCanonicalIndex,
  bool IsPlaying,
  string? ErrorMessage = null,
  bool SupportsOfflineDownload = false,
  bool IsViewingDayDownloadedOffline = false,
  bool IsDownloadingOffline = false,
  string? DownloadProgressLabel = null);

/// <summary>
/// Estado da seção de gestão de áudios offline exibida em <c>/conta</c> exclusivamente no aplicativo móvel (ADR-0057).
/// </summary>
/// <param name="IsSupported">Indica se o dispositivo suporta downloads offline (falso na Web/PWA).</param>
/// <param name="TrackCount">Quantidade de faixas baixadas atualmente no dispositivo.</param>
/// <param name="FormattedSize">Espaço total ocupado em disco formatado (ex.: <c>14,2 MB</c>).</param>
/// <param name="IsBusy">Indica se uma limpeza ou atualização está em andamento.</param>
/// <param name="StatusMessage">Mensagem discreta de retorno após limpar downloads, quando houver.</param>
public sealed record AccountOfflineAudioModel(
  bool IsSupported,
  int TrackCount,
  string FormattedSize,
  bool IsBusy = false,
  string? StatusMessage = null);
