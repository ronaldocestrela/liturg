using Liturg.Modules.Audio.Domain;

namespace Liturg.Modules.Audio.Infrastructure.Options;

/// <summary>
/// Configurações de conexão e assinatura de Presigned URLs do armazenamento MinIO/S3 (ADR-0056).
/// </summary>
public sealed class AudioMinioOptions
{
  /// <summary>
  /// Seção de configuração em <c>IConfiguration</c>.
  /// </summary>
  public const string SectionName = "Audio:Minio";

  /// <summary>
  /// Endpoint interno utilizado pela API para upload, verificação e remoção de objetos (ex.: <c>http://minio:9000</c>).
  /// </summary>
  public string InternalEndpoint { get; set; } = "http://minio:9000";

  /// <summary>
  /// Endpoint público TLS utilizado para assinar Presigned GET URLs com SigV4 compatível com o domínio externo (ex.: <c>https://media.liturg.exemplo</c>).
  /// </summary>
  public string? PublicEndpoint { get; set; }

  /// <summary>
  /// Chave de acesso (Access Key) do MinIO.
  /// </summary>
  public string AccessKey { get; set; } = string.Empty;

  /// <summary>
  /// Chave secreta (Secret Key) do MinIO.
  /// </summary>
  public string SecretKey { get; set; } = string.Empty;

  /// <summary>
  /// Nome do bucket privado que armazena os MP3s.
  /// </summary>
  public string BucketName { get; set; } = AudioModule.DefaultBucketName;

  /// <summary>
  /// Tempo padrão de validade (em minutos) das Presigned GET URLs.
  /// </summary>
  public int PresignedUrlTtlMinutes { get; set; } = AudioModule.DefaultPresignedUrlTtlMinutes;

  /// <summary>
  /// Região S3 nominal usada na assinatura SigV4 (padrão <c>us-east-1</c>).
  /// </summary>
  public string Region { get; set; } = "us-east-1";

  /// <summary>
  /// Indica se as credenciais e endpoint mínimos do MinIO estão preenchidos.
  /// </summary>
  public bool IsConfigured =>
    !string.IsNullOrWhiteSpace(InternalEndpoint)
    && !string.IsNullOrWhiteSpace(AccessKey)
    && !string.IsNullOrWhiteSpace(SecretKey)
    && !string.IsNullOrWhiteSpace(BucketName);
}

/// <summary>
/// Configurações do provedor TTS ElevenLabs (ADR-0055).
/// </summary>
public sealed class AudioElevenLabsOptions
{
  /// <summary>
  /// Seção de configuração em <c>IConfiguration</c>.
  /// </summary>
  public const string SectionName = "Audio:ElevenLabs";

  /// <summary>
  /// URL base da API HTTP do ElevenLabs.
  /// </summary>
  public string BaseUrl { get; set; } = "https://api.elevenlabs.io/";

  /// <summary>
  /// Chave de API (<c>xi-api-key</c>) do ElevenLabs.
  /// </summary>
  public string ApiKey { get; set; } = string.Empty;

  /// <summary>
  /// Identificador da voz principal única utilizada para narração litúrgica e bíblica.
  /// </summary>
  public string VoiceId { get; set; } = string.Empty;

  /// <summary>
  /// Identificador do modelo TTS (padrão <c>eleven_multilingual_v2</c>; configurável para <c>eleven_flash_v2_5</c>).
  /// </summary>
  public string ModelId { get; set; } = AudioModule.DefaultModelId;

  /// <summary>
  /// Formato de saída MP3 (padrão <c>mp3_44100_64</c>).
  /// </summary>
  public string OutputFormat { get; set; } = AudioModule.DefaultOutputFormat;

  /// <summary>
  /// Timeout HTTP em segundos para cada tentativa de síntese no ElevenLabs.
  /// </summary>
  public int HttpTimeoutSeconds { get; set; } = 90;

  /// <summary>
  /// Quantidade máxima de caracteres por requisição individual ao ElevenLabs antes de aplicar fatiamento automático.
  /// </summary>
  public int MaxChunkCharacters { get; set; } = 4500;

  /// <summary>
  /// Estabilidade da voz (0.0 a 1.0) enviada em <c>voice_settings</c>.
  /// </summary>
  public double VoiceStability { get; set; } = 0.55;

  /// <summary>
  /// Similaridade da voz (0.0 a 1.0) enviada em <c>voice_settings</c>.
  /// </summary>
  public double VoiceSimilarityBoost { get; set; } = 0.75;

  /// <summary>
  /// Indica se as credenciais mínimas do ElevenLabs estão configuradas.
  /// </summary>
  public bool IsConfigured =>
    !string.IsNullOrWhiteSpace(ApiKey)
    && !string.IsNullOrWhiteSpace(VoiceId);
}

/// <summary>
/// Guardrails de custo e cotas de geração sob demanda (somente cache miss) do módulo <c>Audio</c> (ADR-0056).
/// </summary>
public sealed class AudioLimitsOptions
{
  /// <summary>
  /// Seção de configuração em <c>IConfiguration</c>.
  /// </summary>
  public const string SectionName = "Audio:Limits";

  /// <summary>
  /// Máximo diário de novas gerações sob demanda por usuário assinante.
  /// </summary>
  public int MaxOnDemandGenerationsPerUserPerDay { get; set; } = 15;

  /// <summary>
  /// Orçamento mensal global de caracteres sintetizados (circuit breaker).
  /// </summary>
  public long MonthlyCharacterBudget { get; set; } = 500_000;
}

/// <summary>
/// Configurações da rotina diária de pré-geração da Liturgia da Palavra (ADR-0056).
/// </summary>
public sealed class AudioDailyPrewarmOptions
{
  /// <summary>
  /// Seção de configuração em <c>IConfiguration</c>.
  /// </summary>
  public const string SectionName = "Audio:DailyPrewarm";

  /// <summary>
  /// Habilita ou desabilita a execução automática do worker diário.
  /// </summary>
  public bool Enabled { get; set; } = true;

  /// <summary>
  /// Horário local de execução diária no formato <c>HH:mm</c> (padrão <c>03:00</c>).
  /// </summary>
  public string RunAtLocalTime { get; set; } = "03:00";
}
