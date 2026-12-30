using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Domain.Entities;

/// <summary>
/// Chave determinística de cache global que identifica univocamente uma faixa de áudio sintetizada (ADR-0055).
/// </summary>
/// <param name="ResourceKey">Chave estável do recurso (ex.: <c>liturgy:2026-12-29:gospel</c> ou <c>bible:chapter:1</c>).</param>
/// <param name="ContentHash">Hash SHA-256 hexadecimal (64 caracteres) do texto normalizado e dos parâmetros de síntese.</param>
/// <param name="VoiceId">Identificador da voz utilizada no provedor TTS.</param>
/// <param name="ModelId">Identificador do modelo TTS utilizado (ex.: <c>eleven_multilingual_v2</c>).</param>
/// <param name="NormalizerVersion">Versão semântica do <c>LiturgicalTextNormalizer</c> aplicada ao texto.</param>
public sealed record AudioCacheKey(
  string ResourceKey,
  string ContentHash,
  string VoiceId,
  string ModelId,
  string NormalizerVersion);

/// <summary>
/// Metadados persistidos de uma faixa de áudio MP3 armazenada globalmente no MinIO (schema <c>audio</c>).
/// </summary>
public sealed class AudioTrack
{
  /// <summary>
  /// MIME type padrão adotado para as faixas de áudio MP3 (ADR-0055).
  /// </summary>
  public const string DefaultMimeType = "audio/mpeg";

  private AudioTrack()
  {
    ResourceKey = string.Empty;
    ContentHash = string.Empty;
    VoiceId = string.Empty;
    ModelId = string.Empty;
    NormalizerVersion = string.Empty;
    ObjectKey = string.Empty;
    MimeType = DefaultMimeType;
  }

  /// <summary>
  /// Identificador único da faixa de áudio.
  /// </summary>
  public Guid Id { get; private set; }

  /// <summary>
  /// Escopo funcional da faixa (Liturgia, Capítulo Bíblico ou Amostra Gratuita).
  /// </summary>
  public AudioTrackScope Scope { get; private set; }

  /// <summary>
  /// Chave canônica do recurso narrado (ex.: <c>liturgy:2026-12-29:gospel</c>, <c>bible:chapter:1</c>, <c>sample:default</c>).
  /// </summary>
  public string ResourceKey { get; private set; }

  /// <summary>
  /// Hash determinístico SHA-256 (64 caracteres hexadecimais minúsculos) do conteúdo normalizado e identidade de síntese.
  /// </summary>
  public string ContentHash { get; private set; }

  /// <summary>
  /// Identificador da voz utilizada na síntese TTS.
  /// </summary>
  public string VoiceId { get; private set; }

  /// <summary>
  /// Identificador do modelo TTS utilizado na síntese.
  /// </summary>
  public string ModelId { get; private set; }

  /// <summary>
  /// Versão do normalizador litúrgico aplicada ao texto antes da síntese.
  /// </summary>
  public string NormalizerVersion { get; private set; }

  /// <summary>
  /// Caminho (key) do objeto MP3 no bucket privado do MinIO.
  /// </summary>
  public string ObjectKey { get; private set; }

  /// <summary>
  /// Tipo MIME do arquivo de áudio armazenado (padrão <c>audio/mpeg</c>).
  /// </summary>
  public string MimeType { get; private set; }

  /// <summary>
  /// Duração estimada em segundos inteiros quando calculada a partir do MP3 gerado.
  /// </summary>
  public int? DurationSeconds { get; private set; }

  /// <summary>
  /// Tamanho do arquivo MP3 em bytes.
  /// </summary>
  public long FileSizeBytes { get; private set; }

  /// <summary>
  /// Quantidade de caracteres enviados ao provedor TTS para gerar a faixa.
  /// </summary>
  public int CharacterCount { get; private set; }

  /// <summary>
  /// Estado atual da faixa (<see cref="AudioTrackStatus"/>).
  /// </summary>
  public AudioTrackStatus Status { get; private set; }

  /// <summary>
  /// Mensagem diagnóstica da última falha de geração, quando <see cref="Status"/> for <see cref="AudioTrackStatus.Failed"/>.
  /// </summary>
  public string? ErrorMessage { get; private set; }

  /// <summary>
  /// Data/hora UTC de criação do registro.
  /// </summary>
  public DateTimeOffset CreatedAtUtc { get; private set; }

  /// <summary>
  /// Data/hora UTC do último acesso ou atualização de uso da faixa.
  /// </summary>
  public DateTimeOffset LastAccessedAtUtc { get; private set; }

  /// <summary>
  /// Retorna a chave determinística composta desta faixa.
  /// </summary>
  public AudioCacheKey CacheKey => new(ResourceKey, ContentHash, VoiceId, ModelId, NormalizerVersion);

  /// <summary>
  /// Cria uma nova faixa em estado <see cref="AudioTrackStatus.Generating"/> pronta para persistência inicial.
  /// </summary>
  /// <param name="scope">Escopo funcional da faixa.</param>
  /// <param name="resourceKey">Chave estável do recurso narrado.</param>
  /// <param name="contentHash">Hash SHA-256 (64 caracteres hexadecimais).</param>
  /// <param name="voiceId">Identificador da voz TTS.</param>
  /// <param name="modelId">Identificador do modelo TTS.</param>
  /// <param name="normalizerVersion">Versão do normalizador litúrgico.</param>
  /// <param name="objectKey">Chave de destino do objeto no MinIO.</param>
  /// <param name="characterCount">Quantidade de caracteres do texto normalizado.</param>
  /// <param name="nowUtc">Instante UTC atual.</param>
  /// <param name="mimeType">Tipo MIME opcional (padrão <c>audio/mpeg</c>).</param>
  /// <returns><see cref="Result{T}"/> com a nova entidade ou erro de validação.</returns>
  public static Result<AudioTrack> CreateGenerating(
    AudioTrackScope scope,
    string resourceKey,
    string contentHash,
    string voiceId,
    string modelId,
    string normalizerVersion,
    string objectKey,
    int characterCount,
    DateTimeOffset nowUtc,
    string? mimeType = null)
  {
    if (string.IsNullOrWhiteSpace(resourceKey) || resourceKey.Trim().Length > 160)
    {
      return Result.Failure<AudioTrack>(AudioErrors.InvalidResourceKey);
    }

    var trimmedHash = contentHash?.Trim().ToLowerInvariant() ?? string.Empty;
    if (trimmedHash.Length != 64 || !IsHexString(trimmedHash))
    {
      return Result.Failure<AudioTrack>(AudioErrors.InvalidContentHash);
    }

    if (string.IsNullOrWhiteSpace(voiceId)
      || string.IsNullOrWhiteSpace(modelId)
      || string.IsNullOrWhiteSpace(normalizerVersion))
    {
      return Result.Failure<AudioTrack>(AudioErrors.InvalidSynthesisIdentity);
    }

    if (string.IsNullOrWhiteSpace(objectKey) || objectKey.Trim().Length > 320)
    {
      return Result.Failure<AudioTrack>(AudioErrors.InvalidObjectKey);
    }

    if (characterCount < 0)
    {
      return Result.Failure<AudioTrack>(AudioErrors.InvalidUsageMetrics);
    }

    var track = new AudioTrack
    {
      Id = Guid.NewGuid(),
      Scope = scope,
      ResourceKey = resourceKey.Trim(),
      ContentHash = trimmedHash,
      VoiceId = voiceId.Trim(),
      ModelId = modelId.Trim(),
      NormalizerVersion = normalizerVersion.Trim(),
      ObjectKey = objectKey.Trim(),
      MimeType = string.IsNullOrWhiteSpace(mimeType) ? DefaultMimeType : mimeType.Trim(),
      DurationSeconds = null,
      FileSizeBytes = 0,
      CharacterCount = characterCount,
      Status = AudioTrackStatus.Generating,
      ErrorMessage = null,
      CreatedAtUtc = nowUtc,
      LastAccessedAtUtc = nowUtc
    };

    return Result.Success(track);
  }

  /// <summary>
  /// Marca a faixa como pronta (<see cref="AudioTrackStatus.Ready"/>) após upload bem-sucedido no MinIO.
  /// </summary>
  /// <param name="objectKey">Chave final do objeto MP3 no bucket.</param>
  /// <param name="durationSeconds">Duração estimada em segundos (opcional).</param>
  /// <param name="fileSizeBytes">Tamanho do arquivo MP3 em bytes (deve ser maior que zero).</param>
  /// <param name="nowUtc">Instante UTC da conclusão.</param>
  /// <returns><see cref="Result"/> indicando sucesso ou erro de validação/transição.</returns>
  public Result MarkReady(
    string objectKey,
    int? durationSeconds,
    long fileSizeBytes,
    DateTimeOffset nowUtc)
  {
    if (string.IsNullOrWhiteSpace(objectKey) || objectKey.Trim().Length > 320)
    {
      return Result.Failure(AudioErrors.InvalidObjectKey);
    }

    if (fileSizeBytes <= 0 || durationSeconds is < 0)
    {
      return Result.Failure(AudioErrors.InvalidUsageMetrics);
    }

    ObjectKey = objectKey.Trim();
    DurationSeconds = durationSeconds;
    FileSizeBytes = fileSizeBytes;
    Status = AudioTrackStatus.Ready;
    ErrorMessage = null;
    LastAccessedAtUtc = nowUtc;
    return Result.Success();
  }

  /// <summary>
  /// Marca a faixa com falha (<see cref="AudioTrackStatus.Failed"/>) preservando mensagem segura para diagnóstico.
  /// </summary>
  /// <param name="errorMessage">Resumo seguro do erro ocorrido (truncado em 512 caracteres).</param>
  /// <param name="nowUtc">Instante UTC da falha.</param>
  /// <returns><see cref="Result"/> indicando sucesso ou erro de validação.</returns>
  public Result MarkFailed(string errorMessage, DateTimeOffset nowUtc)
  {
    if (string.IsNullOrWhiteSpace(errorMessage))
    {
      return Result.Failure(AudioErrors.InvalidTrackTransition);
    }

    var sanitized = errorMessage.Trim();
    ErrorMessage = sanitized.Length <= 512 ? sanitized : sanitized[..512];
    Status = AudioTrackStatus.Failed;
    LastAccessedAtUtc = nowUtc;
    return Result.Success();
  }

  /// <summary>
  /// Reabre uma faixa em estado de falha ou pronta para nova geração controlada.
  /// </summary>
  /// <param name="nowUtc">Instante UTC da reinicialização.</param>
  /// <returns><see cref="Result"/> indicando sucesso.</returns>
  public Result MarkGenerating(DateTimeOffset nowUtc)
  {
    Status = AudioTrackStatus.Generating;
    ErrorMessage = null;
    LastAccessedAtUtc = nowUtc;
    return Result.Success();
  }

  /// <summary>
  /// Atualiza o carimbo de último acesso da faixa.
  /// </summary>
  /// <param name="nowUtc">Instante UTC do acesso.</param>
  public void TouchAccess(DateTimeOffset nowUtc)
  {
    LastAccessedAtUtc = nowUtc;
  }

  private static bool IsHexString(string value)
  {
    foreach (var ch in value)
    {
      var isHex = (ch is >= '0' and <= '9') || (ch is >= 'a' and <= 'f');
      if (!isHex)
      {
        return false;
      }
    }

    return true;
  }
}
