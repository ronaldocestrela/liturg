namespace Liturg.Backoffice.Contracts;

/// <summary>
/// Item resumido de faixa de áudio exibido na tabela operacional do Backoffice.
/// </summary>
public sealed record AdminAudioTrackItemModel(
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
/// Métricas consolidadas de cache, consumo ElevenLabs e pré-geração diária de Áudio TTS.
/// </summary>
public sealed record AdminAudioMetricsModel(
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
  IReadOnlyList<AdminAudioTrackItemModel> RecentTracks);

/// <summary>
/// Requisição administrativa para invalidar e re-gerar uma faixa específica de áudio.
/// </summary>
public sealed record AdminAudioRegenerateRequest(
  string ResourceKey,
  bool ForceRefreshLiturgy = true);

/// <summary>
/// Faixa de áudio recém-sintetizada devolvida após operação administrativa de re-geração.
/// </summary>
public sealed record AdminAudioTrackResultModel(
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
/// Requisição administrativa para disparar manualmente a pré-geração da Liturgia da Palavra.
/// </summary>
public sealed record AdminAudioPrewarmLiturgyRequest(string? Date);

/// <summary>
/// Relatório consolidado da execução manual de pré-geração da Liturgia da Palavra.
/// </summary>
public sealed record AdminAudioPrewarmReportModel(
  string DateKey,
  int TotalItems,
  int CacheHits,
  int SynthesizedCount,
  int FailedCount,
  IReadOnlyList<string> Errors);
