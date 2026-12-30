namespace Liturg.Modules.Audio.Domain;

/// <summary>
/// Metadados estruturais e constantes de fronteira do módulo de Narração em Áudio (ADR-0055 e ADR-0056).
/// </summary>
public static class AudioModule
{
  /// <summary>
  /// Nome do schema dedicado no SQL Server para persistência exclusiva do módulo <c>Audio</c>.
  /// </summary>
  public const string SchemaName = "audio";

  /// <summary>
  /// Nome padrão do bucket privado no MinIO (S3) que armazena as faixas MP3 cacheadas globalmente.
  /// </summary>
  public const string DefaultBucketName = "liturg-audio";

  /// <summary>
  /// Formato padrão de saída de áudio (MP3 mono 64 kbps a 44,1 kHz) compatível com Web, Android e iOS.
  /// </summary>
  public const string DefaultOutputFormat = "mp3_44100_64";

  /// <summary>
  /// Identificador padrão do modelo TTS ElevenLabs adotado para naturalidade em Português do Brasil.
  /// </summary>
  public const string DefaultModelId = "eleven_multilingual_v2";

  /// <summary>
  /// Tempo padrão de validade (em minutos) das Presigned GET URLs emitidas pela API.
  /// </summary>
  public const int DefaultPresignedUrlTtlMinutes = 15;

  /// <summary>
  /// Janela padrão de tolerância offline (em dias) para reprodução local de áudios baixados no aplicativo Mobile (ADR-0057).
  /// </summary>
  public const int DefaultOfflineGracePeriodDays = 7;
}
