using Liturg.SharedKernel;

namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Metadados persistidos de uma faixa de áudio baixada localmente no armazenamento privado do dispositivo (ADR-0057).
/// </summary>
/// <param name="ResourceKey">Chave canônica do recurso narrado (ex.: <c>liturgy:2026-12-30:gospel</c> ou <c>bible:chapter:1</c>).</param>
/// <param name="Scope">Escopo da faixa (<c>LiturgySection</c> ou <c>BibleChapter</c>).</param>
/// <param name="Title">Título amigável da faixa exibido no player.</param>
/// <param name="Subtitle">Subtítulo contextual opcional (ex.: celebração litúrgica ou dia do Desafio Bíblico).</param>
/// <param name="SectionKey">Chave curta da seção (<c>FirstReading</c>, <c>Psalm</c>, <c>SecondReading</c>, <c>Gospel</c> ou <c>chapter-N</c>).</param>
/// <param name="LocalFileName">Nome opaco do arquivo MP3 dentro de <c>audio_cache/</c>.</param>
/// <param name="FileSizeBytes">Tamanho real em bytes do arquivo MP3 salvo em disco.</param>
/// <param name="DurationSeconds">Duração estimada em segundos inteiros, quando conhecida.</param>
/// <param name="DownloadedAtUtc">Instante UTC em que a faixa foi baixada.</param>
/// <param name="LastPlayedAtUtc">Instante UTC da última reprodução offline da faixa.</param>
public sealed record OfflineAudioTrackRecord(
  string ResourceKey,
  string Scope,
  string Title,
  string? Subtitle,
  string SectionKey,
  string LocalFileName,
  long FileSizeBytes,
  int? DurationSeconds,
  DateTimeOffset DownloadedAtUtc,
  DateTimeOffset LastPlayedAtUtc);

/// <summary>
/// Solicitação para gravar uma faixa de áudio baixada no armazenamento offline privado.
/// </summary>
/// <param name="ResourceKey">Chave canônica do recurso narrado.</param>
/// <param name="Scope">Escopo da faixa (<c>LiturgySection</c> ou <c>BibleChapter</c>).</param>
/// <param name="Title">Título amigável da faixa.</param>
/// <param name="Subtitle">Subtítulo contextual opcional.</param>
/// <param name="SectionKey">Chave curta da seção ou capítulo.</param>
/// <param name="DurationSeconds">Duração estimada em segundos, quando conhecida.</param>
/// <param name="DownloadedAtUtc">Instante UTC do download.</param>
public sealed record OfflineAudioTrackWriteRequest(
  string ResourceKey,
  string Scope,
  string Title,
  string? Subtitle,
  string SectionKey,
  int? DurationSeconds,
  DateTimeOffset DownloadedAtUtc);

/// <summary>
/// Resumo consolidado do espaço ocupado pelos áudios offline salvos no dispositivo.
/// </summary>
/// <param name="TrackCount">Quantidade total de faixas offline salvas.</param>
/// <param name="TotalBytes">Espaço total ocupado em bytes.</param>
public sealed record OfflineAudioStorageSummary(int TrackCount, long TotalBytes)
{
  /// <summary>
  /// Resumo vazio quando não há downloads offline no dispositivo.
  /// </summary>
  public static OfflineAudioStorageSummary Empty { get; } = new(0, 0);
}

/// <summary>
/// Abstração de armazenamento local privado (SQLite + arquivos MP3 em <c>AppDataDirectory/audio_cache/</c>)
/// para reprodução offline exclusiva do cliente Mobile (.NET MAUI — ADR-0057).
/// </summary>
public interface IOfflineAudioStore
{
  /// <summary>
  /// Indica se o host atual suporta armazenamento e download de áudios offline.
  /// </summary>
  bool IsSupported { get; }

  /// <summary>
  /// Obtém os metadados de uma faixa baixada pela sua <paramref name="resourceKey"/>, ou <c>null</c> se não existir.
  /// </summary>
  /// <param name="resourceKey">Chave canônica do recurso narrado.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task<OfflineAudioTrackRecord?> TryGetAsync(string resourceKey, CancellationToken ct = default);

  /// <summary>
  /// Lista todas as faixas offline atualmente salvas no dispositivo.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  Task<IReadOnlyList<OfflineAudioTrackRecord>> ListAllAsync(CancellationToken ct = default);

  /// <summary>
  /// Lista todas as faixas offline cuja <c>ResourceKey</c> começa com o prefixo informado (ex.: <c>liturgy:2026-12-30:</c>).
  /// </summary>
  /// <param name="resourceKeyPrefix">Prefixo da chave canônica.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task<IReadOnlyList<OfflineAudioTrackRecord>> ListByResourcePrefixAsync(string resourceKeyPrefix, CancellationToken ct = default);

  /// <summary>
  /// Persiste de forma atômica o stream de bytes do MP3 no diretório privado do app e registra os metadados no índice local.
  /// </summary>
  /// <param name="request">Metadados da faixa a ser gravada.</param>
  /// <param name="audioStream">Stream de leitura contendo os bytes do MP3.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com o registro persistido ou falha previsível de I/O.</returns>
  Task<Result<OfflineAudioTrackRecord>> SaveTrackStreamAsync(
    OfflineAudioTrackWriteRequest request,
    Stream audioStream,
    CancellationToken ct = default);

  /// <summary>
  /// Atualiza a data/hora UTC da última reprodução de uma faixa baixada.
  /// </summary>
  /// <param name="resourceKey">Chave canônica do recurso narrado.</param>
  /// <param name="playedAtUtc">Instante UTC da reprodução.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task TouchLastPlayedAsync(string resourceKey, DateTimeOffset playedAtUtc, CancellationToken ct = default);

  /// <summary>
  /// Remove uma faixa específica do índice local e apaga o arquivo MP3 correspondente no disco.
  /// </summary>
  /// <param name="resourceKey">Chave canônica do recurso narrado.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task<Result> DeleteAsync(string resourceKey, CancellationToken ct = default);

  /// <summary>
  /// Remove todas as faixas offline do índice local e apaga todos os arquivos do diretório privado <c>audio_cache/</c>.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  Task<Result> ClearAllAsync(CancellationToken ct = default);

  /// <summary>
  /// Retorna a quantidade total de faixas e o espaço ocupado em disco pelos downloads offline.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  Task<OfflineAudioStorageSummary> GetSummaryAsync(CancellationToken ct = default);

  /// <summary>
  /// Resolve o caminho absoluto do arquivo MP3 local caso ele exista fisicamente em disco, ou <c>null</c> caso contrário.
  /// </summary>
  /// <param name="track">Registro da faixa offline.</param>
  string? ResolveExistingFilePath(OfflineAudioTrackRecord track);
}

/// <summary>
/// Implementação sem efeitos colaterais de <see cref="IOfflineAudioStore"/> para Web/PWA e SSR,
/// onde o áudio opera exclusivamente via streaming online (ADR-0057).
/// </summary>
public sealed class NullOfflineAudioStore : IOfflineAudioStore
{
  /// <inheritdoc />
  public bool IsSupported => false;

  /// <inheritdoc />
  public Task<OfflineAudioTrackRecord?> TryGetAsync(string resourceKey, CancellationToken ct = default) =>
    Task.FromResult<OfflineAudioTrackRecord?>(null);

  /// <inheritdoc />
  public Task<IReadOnlyList<OfflineAudioTrackRecord>> ListAllAsync(CancellationToken ct = default) =>
    Task.FromResult<IReadOnlyList<OfflineAudioTrackRecord>>([]);

  /// <inheritdoc />
  public Task<IReadOnlyList<OfflineAudioTrackRecord>> ListByResourcePrefixAsync(string resourceKeyPrefix, CancellationToken ct = default) =>
    Task.FromResult<IReadOnlyList<OfflineAudioTrackRecord>>([]);

  /// <inheritdoc />
  public Task<Result<OfflineAudioTrackRecord>> SaveTrackStreamAsync(
    OfflineAudioTrackWriteRequest request,
    Stream audioStream,
    CancellationToken ct = default) =>
    Task.FromResult(Result.Failure<OfflineAudioTrackRecord>(new Error(
      "audio.offline_not_supported",
      "O download de áudios offline está disponível apenas no aplicativo móvel.",
      ErrorType.Validation)));

  /// <inheritdoc />
  public Task TouchLastPlayedAsync(string resourceKey, DateTimeOffset playedAtUtc, CancellationToken ct = default) =>
    Task.CompletedTask;

  /// <inheritdoc />
  public Task<Result> DeleteAsync(string resourceKey, CancellationToken ct = default) =>
    Task.FromResult(Result.Success());

  /// <inheritdoc />
  public Task<Result> ClearAllAsync(CancellationToken ct = default) =>
    Task.FromResult(Result.Success());

  /// <inheritdoc />
  public Task<OfflineAudioStorageSummary> GetSummaryAsync(CancellationToken ct = default) =>
    Task.FromResult(OfflineAudioStorageSummary.Empty);

  /// <inheritdoc />
  public string? ResolveExistingFilePath(OfflineAudioTrackRecord track) => null;
}
