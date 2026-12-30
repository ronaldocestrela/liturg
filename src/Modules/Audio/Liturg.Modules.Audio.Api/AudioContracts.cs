using Liturg.Modules.Audio.Application.Contracts;

namespace Liturg.Modules.Audio.Api;

/// <summary>
/// Contrato HTTP de uma faixa individual de áudio narrado com Presigned URL temporária.
/// </summary>
/// <param name="TrackId">Identificador único da faixa.</param>
/// <param name="ResourceKey">Chave canônica do recurso narrado.</param>
/// <param name="SectionKey">Chave curta da seção ou capítulo para controle do player.</param>
/// <param name="Title">Título amigável exibido ao usuário.</param>
/// <param name="AudioUrl">Presigned GET URL temporária apontando diretamente para o MinIO.</param>
/// <param name="ExpiresAtUtc">Instante UTC de expiração da URL assinada.</param>
/// <param name="DurationSeconds">Duração estimada em segundos inteiros.</param>
/// <param name="FileSizeBytes">Tamanho do arquivo MP3 em bytes.</param>
/// <param name="MimeType">Tipo MIME (<c>audio/mpeg</c>).</param>
/// <param name="CacheHit">Indica se a faixa já estava em cache global.</param>
public sealed record AudioTrackResponse(
  Guid TrackId,
  string ResourceKey,
  string SectionKey,
  string Title,
  string AudioUrl,
  DateTimeOffset ExpiresAtUtc,
  int? DurationSeconds,
  long FileSizeBytes,
  string MimeType,
  bool CacheHit)
{
  /// <summary>
  /// Converte um <see cref="AudioTrackPlaybackDto"/> da camada Application para o contrato HTTP.
  /// </summary>
  /// <param name="dto">DTO de origem.</param>
  /// <returns>Contrato HTTP pronto para serialização JSON.</returns>
  public static AudioTrackResponse FromDto(AudioTrackPlaybackDto dto) =>
    new(
      dto.TrackId,
      dto.ResourceKey,
      dto.SectionKey,
      dto.Title,
      dto.AudioUrl,
      dto.ExpiresAtUtc,
      dto.DurationSeconds,
      dto.FileSizeBytes,
      dto.MimeType,
      dto.CacheHit);
}

/// <summary>
/// Contrato HTTP da playlist contínua da Liturgia da Palavra para uma data.
/// </summary>
/// <param name="DateKey">Data litúrgica no formato <c>yyyy-MM-dd</c>.</param>
/// <param name="CelebrationTitle">Título da celebração litúrgica.</param>
/// <param name="Tracks">Faixas ordenadas da Liturgia da Palavra.</param>
public sealed record LiturgyWordAudioPlaylistResponse(
  string DateKey,
  string CelebrationTitle,
  IReadOnlyList<AudioTrackResponse> Tracks)
{
  /// <summary>
  /// Converte um <see cref="LiturgyWordAudioPlaylistDto"/> para o contrato HTTP.
  /// </summary>
  /// <param name="dto">DTO de origem.</param>
  /// <returns>Contrato HTTP da playlist.</returns>
  public static LiturgyWordAudioPlaylistResponse FromDto(LiturgyWordAudioPlaylistDto dto) =>
    new(
      dto.DateKey,
      dto.CelebrationTitle,
      dto.Tracks.Select(AudioTrackResponse.FromDto).ToArray());
}

/// <summary>
/// Contrato HTTP da playlist contínua de capítulos de um dia do Desafio Bíblico ativo.
/// </summary>
/// <param name="DayNumber">Número do dia no cronograma ativo.</param>
/// <param name="ScheduledDate">Data prevista para leitura desse dia.</param>
/// <param name="Tracks">Faixas ordenadas dos capítulos do dia.</param>
public sealed record BibleDayAudioPlaylistResponse(
  int DayNumber,
  DateOnly ScheduledDate,
  IReadOnlyList<AudioTrackResponse> Tracks)
{
  /// <summary>
  /// Converte um <see cref="BibleDayAudioPlaylistDto"/> para o contrato HTTP.
  /// </summary>
  /// <param name="dto">DTO de origem.</param>
  /// <returns>Contrato HTTP da playlist do dia.</returns>
  public static BibleDayAudioPlaylistResponse FromDto(BibleDayAudioPlaylistDto dto) =>
    new(
      dto.DayNumber,
      dto.ScheduledDate,
      dto.Tracks.Select(AudioTrackResponse.FromDto).ToArray());
}

/// <summary>
/// Contrato HTTP da amostra gratuita fixa (~15s) para conversão no paywall.
/// </summary>
/// <param name="TrackId">Identificador único da amostra.</param>
/// <param name="Title">Título amigável da amostra.</param>
/// <param name="AudioUrl">URL assinada para reprodução direta do MinIO.</param>
/// <param name="ExpiresAtUtc">Instante UTC de expiração da URL.</param>
/// <param name="DurationSeconds">Duração estimada em segundos.</param>
/// <param name="FileSizeBytes">Tamanho do arquivo MP3 em bytes.</param>
/// <param name="MimeType">Tipo MIME (<c>audio/mpeg</c>).</param>
public sealed record FreeVoiceSampleResponse(
  Guid TrackId,
  string Title,
  string AudioUrl,
  DateTimeOffset ExpiresAtUtc,
  int? DurationSeconds,
  long FileSizeBytes,
  string MimeType)
{
  /// <summary>
  /// Converte um <see cref="FreeVoiceSampleDto"/> para o contrato HTTP.
  /// </summary>
  /// <param name="dto">DTO de origem.</param>
  /// <returns>Contrato HTTP da amostra gratuita.</returns>
  public static FreeVoiceSampleResponse FromDto(FreeVoiceSampleDto dto) =>
    new(
      dto.TrackId,
      dto.Title,
      dto.AudioUrl,
      dto.ExpiresAtUtc,
      dto.DurationSeconds,
      dto.FileSizeBytes,
      dto.MimeType);
}
