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

/// <summary>
/// Contrato HTTP de item resumido de faixa de áudio exibido no Backoffice.
/// </summary>
/// <param name="Id">Identificador único da faixa.</param>
/// <param name="Scope">Escopo funcional da faixa.</param>
/// <param name="ResourceKey">Chave canônica do recurso narrado.</param>
/// <param name="Status">Estado atual (<c>Ready</c>, <c>Generating</c>, <c>Failed</c>).</param>
/// <param name="CharacterCount">Quantidade de caracteres sintetizados.</param>
/// <param name="FileSizeBytes">Tamanho do arquivo MP3 em bytes.</param>
/// <param name="DurationSeconds">Duração estimada em segundos.</param>
/// <param name="ErrorMessage">Mensagem diagnóstica em caso de falha.</param>
/// <param name="CreatedAtUtc">Data/hora UTC de criação.</param>
/// <param name="LastAccessedAtUtc">Data/hora UTC do último acesso ou atualização.</param>
public sealed record AudioBackofficeTrackItemResponse(
  Guid Id,
  string Scope,
  string ResourceKey,
  string Status,
  int CharacterCount,
  long FileSizeBytes,
  int? DurationSeconds,
  string? ErrorMessage,
  DateTimeOffset CreatedAtUtc,
  DateTimeOffset LastAccessedAtUtc)
{
  /// <summary>
  /// Converte um <see cref="AudioBackofficeTrackItemDto"/> para o contrato HTTP.
  /// </summary>
  public static AudioBackofficeTrackItemResponse FromDto(AudioBackofficeTrackItemDto dto) =>
    new(
      dto.Id,
      dto.Scope,
      dto.ResourceKey,
      dto.Status,
      dto.CharacterCount,
      dto.FileSizeBytes,
      dto.DurationSeconds,
      dto.ErrorMessage,
      dto.CreatedAtUtc,
      dto.LastAccessedAtUtc);
}

/// <summary>
/// Contrato HTTP de métricas consolidadas de cache, consumo ElevenLabs e pré-geração diária no Backoffice.
/// </summary>
/// <param name="MonthStartUtc">Início inclusivo do mês UTC avaliado.</param>
/// <param name="MonthEndUtc">Fim exclusivo do mês UTC avaliado.</param>
/// <param name="LiturgyReadyTracks">Total de faixas de Liturgia prontas no cache.</param>
/// <param name="BibleReadyTracks">Total de capítulos bíblicos prontos no cache.</param>
/// <param name="FreeSampleReadyTracks">Total de amostras gratuitas prontas no cache.</param>
/// <param name="FailedTracks">Total de faixas em estado de falha.</param>
/// <param name="TotalCachedBytes">Volume total ocupado no MinIO pelas faixas prontas em bytes.</param>
/// <param name="MonthlySynthesizedCharacters">Caracteres sintetizados no mês corrente.</param>
/// <param name="MonthlyCharacterBudget">Orçamento mensal global de caracteres (circuit breaker).</param>
/// <param name="MonthlyBudgetUsagePercent">Percentual utilizado do orçamento mensal.</param>
/// <param name="MonthlyEstimatedCostUsd">Custo estimado acumulado em USD no mês corrente.</param>
/// <param name="MonthlyTotalRequests">Total de requisições de resolução de áudio no mês.</param>
/// <param name="MonthlyCacheHits">Total de requisições atendidas via cache global.</param>
/// <param name="MonthlyCacheMisses">Total de sínteses novas realizadas no mês.</param>
/// <param name="CacheHitRatePercent">Taxa percentual de cache hit no mês.</param>
/// <param name="TodayDateKey">Data atual em Brasília (<c>yyyy-MM-dd</c>).</param>
/// <param name="TodayLiturgyReadyTracks">Quantidade de seções da Liturgia de hoje já prontas.</param>
/// <param name="TodayLiturgySections">Seções da Liturgia de hoje prontas no cache.</param>
/// <param name="TodayPrewarmStatus">Status da pré-geração do dia (<c>Pronto</c>, <c>Parcial</c> ou <c>Pendente</c>).</param>
/// <param name="LastDailyPrewarmAtUtc">Instante UTC da última execução do job diário.</param>
/// <param name="RecentTracks">Faixas mais recentes (priorizando falhas) para inspeção operacional.</param>
public sealed record AudioBackofficeMetricsResponse(
  DateTimeOffset MonthStartUtc,
  DateTimeOffset MonthEndUtc,
  int LiturgyReadyTracks,
  int BibleReadyTracks,
  int FreeSampleReadyTracks,
  int FailedTracks,
  long TotalCachedBytes,
  long MonthlySynthesizedCharacters,
  long MonthlyCharacterBudget,
  double MonthlyBudgetUsagePercent,
  decimal MonthlyEstimatedCostUsd,
  long MonthlyTotalRequests,
  long MonthlyCacheHits,
  long MonthlyCacheMisses,
  double CacheHitRatePercent,
  string TodayDateKey,
  int TodayLiturgyReadyTracks,
  IReadOnlyList<string> TodayLiturgySections,
  string TodayPrewarmStatus,
  DateTimeOffset? LastDailyPrewarmAtUtc,
  IReadOnlyList<AudioBackofficeTrackItemResponse> RecentTracks)
{
  /// <summary>
  /// Converte um <see cref="AudioBackofficeMetricsDto"/> para o contrato HTTP.
  /// </summary>
  public static AudioBackofficeMetricsResponse FromDto(AudioBackofficeMetricsDto dto) =>
    new(
      dto.MonthStartUtc,
      dto.MonthEndUtc,
      dto.LiturgyReadyTracks,
      dto.BibleReadyTracks,
      dto.FreeSampleReadyTracks,
      dto.FailedTracks,
      dto.TotalCachedBytes,
      dto.MonthlySynthesizedCharacters,
      dto.MonthlyCharacterBudget,
      dto.MonthlyBudgetUsagePercent,
      dto.MonthlyEstimatedCostUsd,
      dto.MonthlyTotalRequests,
      dto.MonthlyCacheHits,
      dto.MonthlyCacheMisses,
      dto.CacheHitRatePercent,
      dto.TodayDateKey,
      dto.TodayLiturgyReadyTracks,
      dto.TodayLiturgySections,
      dto.TodayPrewarmStatus,
      dto.LastDailyPrewarmAtUtc,
      dto.RecentTracks.Select(AudioBackofficeTrackItemResponse.FromDto).ToArray());
}

/// <summary>
/// Requisição administrativa para invalidar e re-gerar uma faixa específica de áudio.
/// </summary>
/// <param name="ResourceKey">Chave canônica do recurso (<c>liturgy:yyyy-MM-dd:secao</c> ou <c>bible:chapter:N</c>).</param>
/// <param name="ForceRefreshLiturgy">Quando <c>true</c>, força atualização ao vivo da liturgia antes da re-síntese.</param>
public sealed record RegenerateAudioTrackRequest(
  string ResourceKey,
  bool ForceRefreshLiturgy = true);

/// <summary>
/// Requisição administrativa para disparar manualmente a pré-geração da Liturgia da Palavra para uma data.
/// </summary>
/// <param name="Date">Data litúrgica opcional no formato <c>yyyy-MM-dd</c> (quando omitida, usa a data atual de Brasília).</param>
public sealed record PrewarmLiturgyAudioRequest(string? Date);

/// <summary>
/// Contrato HTTP com o relatório consolidado de uma execução de pré-geração da Liturgia da Palavra.
/// </summary>
/// <param name="DateKey">Data processada no formato <c>yyyy-MM-dd</c>.</param>
/// <param name="TotalItems">Total de faixas avaliadas.</param>
/// <param name="CacheHits">Quantidade de faixas já disponíveis em cache.</param>
/// <param name="SynthesizedCount">Quantidade de faixas recém-sintetizadas.</param>
/// <param name="FailedCount">Quantidade de falhas registradas.</param>
/// <param name="Errors">Lista resumida de erros ocorridos, se houver.</param>
public sealed record AudioPrewarmReportResponse(
  string DateKey,
  int TotalItems,
  int CacheHits,
  int SynthesizedCount,
  int FailedCount,
  IReadOnlyList<string> Errors)
{
  /// <summary>
  /// Converte um <see cref="AudioPrewarmReportDto"/> para o contrato HTTP.
  /// </summary>
  public static AudioPrewarmReportResponse FromDto(string dateKey, AudioPrewarmReportDto dto) =>
    new(
      dateKey,
      dto.TotalItems,
      dto.CacheHits,
      dto.SynthesizedCount,
      dto.FailedCount,
      dto.Errors);
}
