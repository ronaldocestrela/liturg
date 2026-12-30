namespace Liturg.Modules.Audio.Application.Contracts;

/// <summary>
/// Metadados e Presigned GET URL de uma faixa individual pronta para reprodução no player.
/// </summary>
/// <param name="TrackId">Identificador único da faixa persistida.</param>
/// <param name="ResourceKey">Chave canônica do recurso narrado (ex.: <c>liturgy:2026-12-30:gospel</c> ou <c>bible:chapter:1</c>).</param>
/// <param name="SectionKey">Chave curta da seção ou capítulo para controle do player (ex.: <c>FirstReading</c>, <c>Psalm</c>, <c>chapter-1</c>).</param>
/// <param name="Title">Título amigável exibido no player.</param>
/// <param name="AudioUrl">Presigned GET URL temporária apontando diretamente para o MinIO.</param>
/// <param name="ExpiresAtUtc">Instante UTC de expiração da Presigned URL.</param>
/// <param name="DurationSeconds">Duração estimada em segundos inteiros.</param>
/// <param name="FileSizeBytes">Tamanho do arquivo MP3 em bytes.</param>
/// <param name="MimeType">Tipo MIME do áudio (<c>audio/mpeg</c>).</param>
/// <param name="CacheHit">Indica se a faixa já estava em cache global sem acionar o provedor TTS.</param>
public sealed record AudioTrackPlaybackDto(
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
/// Playlist contínua da Liturgia da Palavra para uma data litúrgica.
/// </summary>
/// <param name="DateKey">Data no formato ISO <c>yyyy-MM-dd</c>.</param>
/// <param name="CelebrationTitle">Título da celebração litúrgica.</param>
/// <param name="Tracks">Faixas ordenadas da Liturgia da Palavra (<c>FirstReading</c>, <c>Psalm</c>, <c>SecondReading?</c>, <c>Gospel</c>).</param>
public sealed record LiturgyWordAudioPlaylistDto(
  string DateKey,
  string CelebrationTitle,
  IReadOnlyList<AudioTrackPlaybackDto> Tracks);

/// <summary>
/// Playlist contínua dos capítulos de um dia específico do Desafio da Bíblia em 1 Ano.
/// </summary>
/// <param name="DayNumber">Número do dia no cronograma ativo do assinante.</param>
/// <param name="ScheduledDate">Data prevista para esse dia no cronograma.</param>
/// <param name="Tracks">Faixas ordenadas dos capítulos do dia.</param>
public sealed record BibleDayAudioPlaylistDto(
  int DayNumber,
  DateOnly ScheduledDate,
  IReadOnlyList<AudioTrackPlaybackDto> Tracks);

/// <summary>
/// Metadados e URL da amostra gratuita fixa (~15s) utilizada para conversão no paywall.
/// </summary>
/// <param name="TrackId">Identificador da faixa de amostra cadastrada.</param>
/// <param name="Title">Título amigável da amostra.</param>
/// <param name="AudioUrl">URL assinada para reprodução direta do MinIO.</param>
/// <param name="ExpiresAtUtc">Instante UTC de expiração da URL.</param>
/// <param name="DurationSeconds">Duração estimada em segundos.</param>
/// <param name="FileSizeBytes">Tamanho do MP3 em bytes.</param>
/// <param name="MimeType">Tipo MIME (<c>audio/mpeg</c>).</param>
public sealed record FreeVoiceSampleDto(
  Guid TrackId,
  string Title,
  string AudioUrl,
  DateTimeOffset ExpiresAtUtc,
  int? DurationSeconds,
  long FileSizeBytes,
  string MimeType);

/// <summary>
/// Relatório consolidado de execução de pré-aquecimento (Job Diário ou CLI <c>prewarm-bible-audio</c>).
/// </summary>
/// <param name="TotalItems">Quantidade total de faixas/capítulos avaliados.</param>
/// <param name="CacheHits">Quantidade de itens já presentes no cache global.</param>
/// <param name="SynthesizedCount">Quantidade de itens efetivamente sintetizados e enviados ao MinIO.</param>
/// <param name="FailedCount">Quantidade de itens que falharam durante o processamento.</param>
/// <param name="TotalCharacters">Soma de caracteres das faixas que precisaram (ou precisariam no dry-run) ser sintetizadas.</param>
/// <param name="EstimatedCostUsd">Custo estimado em USD para as faixas não cacheadas.</param>
/// <param name="DryRun">Indica se a execução foi apenas uma simulação sem chamadas externas.</param>
/// <param name="Errors">Lista de resumos seguros de eventuais falhas.</param>
public sealed record AudioPrewarmReportDto(
  int TotalItems,
  int CacheHits,
  int SynthesizedCount,
  int FailedCount,
  long TotalCharacters,
  decimal EstimatedCostUsd,
  bool DryRun,
  IReadOnlyList<string> Errors);

/// <summary>
/// Resultado do upload da amostra fixa gratuita de voz via CLI.
/// </summary>
/// <param name="TrackId">Identificador da faixa persistida no catálogo.</param>
/// <param name="ObjectKey">Chave do objeto MP3 no bucket privado do MinIO.</param>
/// <param name="DurationSeconds">Duração estimada em segundos.</param>
/// <param name="FileSizeBytes">Tamanho do arquivo em bytes.</param>
public sealed record UploadFreeVoiceSampleResultDto(
  Guid TrackId,
  string ObjectKey,
  int? DurationSeconds,
  long FileSizeBytes);

/// <summary>
/// Item resumido de uma faixa de áudio exibido no painel administrativo de TTS.
/// </summary>
/// <param name="Id">Identificador único da faixa.</param>
/// <param name="Scope">Escopo funcional (<c>LiturgySection</c>, <c>BibleChapter</c>, <c>FreeSample</c>).</param>
/// <param name="ResourceKey">Chave canônica do recurso.</param>
/// <param name="Status">Estado atual (<c>Ready</c>, <c>Generating</c>, <c>Failed</c>).</param>
/// <param name="CharacterCount">Quantidade de caracteres sintetizados.</param>
/// <param name="FileSizeBytes">Tamanho em bytes no MinIO.</param>
/// <param name="DurationSeconds">Duração estimada em segundos.</param>
/// <param name="ErrorMessage">Mensagem de erro quando em estado de falha.</param>
/// <param name="CreatedAtUtc">Data/hora UTC de criação.</param>
/// <param name="LastAccessedAtUtc">Data/hora UTC do último acesso ou atualização.</param>
public sealed record AudioBackofficeTrackItemDto(
  Guid Id,
  string Scope,
  string ResourceKey,
  string Status,
  int CharacterCount,
  long FileSizeBytes,
  int? DurationSeconds,
  string? ErrorMessage,
  DateTimeOffset CreatedAtUtc,
  DateTimeOffset LastAccessedAtUtc);

/// <summary>
/// Métricas operacionais consolidadas do módulo de Áudio TTS para monitoramento no Backoffice (Fase 5).
/// </summary>
/// <param name="MonthStartUtc">Início inclusivo do mês UTC avaliado.</param>
/// <param name="MonthEndUtc">Fim exclusivo do mês UTC avaliado.</param>
/// <param name="LiturgyReadyTracks">Total de faixas de Liturgia cacheadas e prontas.</param>
/// <param name="BibleReadyTracks">Total de capítulos bíblicos cacheados e prontos.</param>
/// <param name="FreeSampleReadyTracks">Total de amostras gratuitas prontas.</param>
/// <param name="FailedTracks">Total de faixas em estado de falha.</param>
/// <param name="TotalCachedBytes">Espaço total ocupado pelas faixas prontas no MinIO em bytes.</param>
/// <param name="MonthlySynthesizedCharacters">Caracteres sintetizados no mês corrente (cache miss).</param>
/// <param name="MonthlyCharacterBudget">Teto mensal configurado de caracteres (circuit breaker).</param>
/// <param name="MonthlyBudgetUsagePercent">Percentual consumido do teto mensal (0 a 100+).</param>
/// <param name="MonthlyEstimatedCostUsd">Custo estimado acumulado em USD no mês corrente.</param>
/// <param name="MonthlyTotalRequests">Total de requisições de resolução de áudio no mês.</param>
/// <param name="MonthlyCacheHits">Total de requisições atendidas via cache global no mês.</param>
/// <param name="MonthlyCacheMisses">Total de sínteses novas disparadas no mês.</param>
/// <param name="CacheHitRatePercent">Taxa percentual de cache hit no mês (0 a 100).</param>
/// <param name="TodayDateKey">Data atual no fuso de Brasília (<c>yyyy-MM-dd</c>).</param>
/// <param name="TodayLiturgyReadyTracks">Quantidade de seções da Liturgia da Palavra de hoje prontas no cache.</param>
/// <param name="TodayLiturgySections">Lista de seções da Liturgia de hoje já prontas.</param>
/// <param name="TodayPrewarmStatus">Status consolidado da pré-geração do dia (<c>Pronto</c>, <c>Parcial</c> ou <c>Pendente</c>).</param>
/// <param name="LastDailyPrewarmAtUtc">Instante UTC do último evento do job diário de pré-geração, quando houver.</param>
/// <param name="RecentTracks">Faixas mais recentes (priorizando falhas) para inspeção e re-geração.</param>
public sealed record AudioBackofficeMetricsDto(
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
  IReadOnlyList<AudioBackofficeTrackItemDto> RecentTracks);
