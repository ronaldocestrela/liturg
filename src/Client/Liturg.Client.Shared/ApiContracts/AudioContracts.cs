namespace Liturg.Client.Shared.ApiContracts;

/// <summary>
/// Contrato JSON de uma faixa individual de áudio narrado com Presigned URL temporária.
/// </summary>
/// <param name="TrackId">Identificador único da faixa.</param>
/// <param name="ResourceKey">Chave canônica do recurso narrado.</param>
/// <param name="SectionKey">Chave curta da seção litúrgica ou capítulo bíblico.</param>
/// <param name="Title">Título amigável exibido no player.</param>
/// <param name="AudioUrl">Presigned GET URL temporária apontando diretamente para o MinIO.</param>
/// <param name="ExpiresAtUtc">Instante UTC de expiração da Presigned URL.</param>
/// <param name="DurationSeconds">Duração estimada em segundos inteiros, quando conhecida.</param>
/// <param name="FileSizeBytes">Tamanho do arquivo MP3 em bytes.</param>
/// <param name="MimeType">Tipo MIME do áudio (<c>audio/mpeg</c>).</param>
/// <param name="CacheHit">Indica se a faixa já estava disponível em cache global.</param>
public sealed record AudioTrackJson(
  Guid TrackId,
  string ResourceKey,
  string SectionKey,
  string Title,
  string AudioUrl,
  DateTimeOffset ExpiresAtUtc,
  int? DurationSeconds,
  long FileSizeBytes,
  string MimeType,
  bool CacheHit);

/// <summary>
/// Contrato JSON da playlist contínua da Liturgia da Palavra para uma data.
/// </summary>
/// <param name="DateKey">Data litúrgica no formato <c>yyyy-MM-dd</c>.</param>
/// <param name="CelebrationTitle">Título da celebração litúrgica.</param>
/// <param name="Tracks">Faixas ordenadas da Liturgia da Palavra.</param>
public sealed record LiturgyWordAudioPlaylistJson(
  string DateKey,
  string CelebrationTitle,
  IReadOnlyList<AudioTrackJson> Tracks);

/// <summary>
/// Contrato JSON da playlist contínua dos capítulos de um dia do Desafio Bíblico ativo.
/// </summary>
/// <param name="DayNumber">Número do dia no cronograma ativo.</param>
/// <param name="ScheduledDate">Data prevista para leitura do dia.</param>
/// <param name="Tracks">Faixas ordenadas dos capítulos do dia.</param>
public sealed record BibleDayAudioPlaylistJson(
  int DayNumber,
  DateOnly ScheduledDate,
  IReadOnlyList<AudioTrackJson> Tracks);

/// <summary>
/// Contrato JSON da amostra fixa gratuita (~15s) para conversão no paywall.
/// </summary>
/// <param name="TrackId">Identificador único da amostra.</param>
/// <param name="Title">Título amigável da amostra.</param>
/// <param name="AudioUrl">Presigned GET URL temporária para reprodução direta do MinIO.</param>
/// <param name="ExpiresAtUtc">Instante UTC de expiração da URL.</param>
/// <param name="DurationSeconds">Duração estimada em segundos inteiros.</param>
/// <param name="FileSizeBytes">Tamanho do arquivo MP3 em bytes.</param>
/// <param name="MimeType">Tipo MIME do áudio (<c>audio/mpeg</c>).</param>
public sealed record FreeVoiceSampleJson(
  Guid TrackId,
  string Title,
  string AudioUrl,
  DateTimeOffset ExpiresAtUtc,
  int? DurationSeconds,
  long FileSizeBytes,
  string MimeType);
