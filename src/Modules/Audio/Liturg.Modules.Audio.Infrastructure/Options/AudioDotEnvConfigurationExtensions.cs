using Microsoft.Extensions.Configuration;

namespace Liturg.Modules.Audio.Infrastructure.Options;

/// <summary>
/// Extensões para carregar configurações do módulo <c>Audio</c> a partir do arquivo <c>.env</c> local (ADR-0055 e ADR-0056).
/// </summary>
public static class AudioDotEnvConfigurationExtensions
{
  private static readonly IReadOnlyDictionary<string, string> EnvKeyMap =
    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
      ["AUDIO_MINIO_INTERNAL_ENDPOINT"] = "Audio:Minio:InternalEndpoint",
      ["AUDIO_MINIO_PUBLIC_ENDPOINT"] = "Audio:Minio:PublicEndpoint",
      ["AUDIO_MINIO_ACCESS_KEY"] = "Audio:Minio:AccessKey",
      ["AUDIO_MINIO_SECRET_KEY"] = "Audio:Minio:SecretKey",
      ["AUDIO_MINIO_BUCKET_NAME"] = "Audio:Minio:BucketName",
      ["AUDIO_MINIO_PRESIGNED_URL_TTL_MINUTES"] = "Audio:Minio:PresignedUrlTtlMinutes",
      ["AUDIO_ELEVENLABS_API_KEY"] = "Audio:ElevenLabs:ApiKey",
      ["AUDIO_ELEVENLABS_VOICE_ID"] = "Audio:ElevenLabs:VoiceId",
      ["AUDIO_ELEVENLABS_MODEL_ID"] = "Audio:ElevenLabs:ModelId",
      ["AUDIO_ELEVENLABS_OUTPUT_FORMAT"] = "Audio:ElevenLabs:OutputFormat",
      ["AUDIO_ELEVENLABS_HTTP_TIMEOUT_SECONDS"] = "Audio:ElevenLabs:HttpTimeoutSeconds",
      ["AUDIO_ELEVENLABS_MAX_CHUNK_CHARACTERS"] = "Audio:ElevenLabs:MaxChunkCharacters",
      ["AUDIO_LIMITS_MAX_ONDEMAND_GENERATIONS_PER_USER_PER_DAY"] = "Audio:Limits:MaxOnDemandGenerationsPerUserPerDay",
      ["AUDIO_LIMITS_MONTHLY_CHARACTER_BUDGET"] = "Audio:Limits:MonthlyCharacterBudget",
      ["AUDIO_DAILY_PREWARM_ENABLED"] = "Audio:DailyPrewarm:Enabled",
      ["AUDIO_DAILY_PREWARM_RUN_AT_LOCAL_TIME"] = "Audio:DailyPrewarm:RunAtLocalTime"
    };

  /// <summary>
  /// Carrega variáveis <c>AUDIO_*</c> do arquivo <c>.env</c> sem sobrescrever variáveis já presentes no ambiente.
  /// </summary>
  /// <param name="builder">Construtor de configuração da aplicação.</param>
  /// <param name="startDirectory">Diretório inicial para busca do arquivo <c>.env</c>.</param>
  /// <returns>O próprio <see cref="IConfigurationBuilder"/> para encadeamento.</returns>
  public static IConfigurationBuilder AddAudioDotEnv(
    this IConfigurationBuilder builder,
    string? startDirectory = null)
  {
    var envPath = FindDotEnvFile(startDirectory ?? Directory.GetCurrentDirectory());
    if (envPath is null)
    {
      return builder;
    }

    var parsed = ParseToAudioSettings(File.ReadAllText(envPath));
    var filtered = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

    foreach (var (configKey, value) in parsed)
    {
      var processEnvKey = configKey.Replace(":", "__", StringComparison.Ordinal);
      if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(processEnvKey)))
      {
        filtered[configKey] = value;
      }
    }

    if (filtered.Count > 0)
    {
      builder.AddInMemoryCollection(filtered);
    }

    return builder;
  }

  /// <summary>
  /// Converte o conteúdo textual de um arquivo <c>.env</c> nas chaves <c>Audio:*</c>.
  /// </summary>
  /// <param name="content">Conteúdo textual do arquivo <c>.env</c>.</param>
  /// <returns>Dicionário mapeado para as chaves de configuração do módulo <c>Audio</c>.</returns>
  public static Dictionary<string, string?> ParseToAudioSettings(string content)
  {
    var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
    if (string.IsNullOrWhiteSpace(content))
    {
      return result;
    }

    using var reader = new StringReader(content);
    while (reader.ReadLine() is { } rawLine)
    {
      var line = rawLine.Trim();
      if (line.Length == 0 || line.StartsWith('#'))
      {
        continue;
      }

      if (line.StartsWith("export ", StringComparison.OrdinalIgnoreCase))
      {
        line = line["export ".Length..].TrimStart();
      }

      var separatorIndex = line.IndexOf('=');
      if (separatorIndex <= 0)
      {
        continue;
      }

      var key = line[..separatorIndex].Trim();
      if (!EnvKeyMap.TryGetValue(key, out var targetConfigKey))
      {
        continue;
      }

      var value = Unquote(line[(separatorIndex + 1)..].Trim());
      if (string.IsNullOrWhiteSpace(value))
      {
        continue;
      }

      result[targetConfigKey] = value;
    }

    return result;
  }

  private static string Unquote(string value)
  {
    if (value.Length >= 2
      && ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
    {
      return value[1..^1];
    }

    return value;
  }

  private static string? FindDotEnvFile(string startDirectory)
  {
    var directory = new DirectoryInfo(startDirectory);
    while (directory is not null)
    {
      var candidate = Path.Combine(directory.FullName, ".env");
      if (File.Exists(candidate))
      {
        return candidate;
      }

      if (File.Exists(Path.Combine(directory.FullName, "Liturg.slnx")))
      {
        return null;
      }

      directory = directory.Parent;
    }

    return null;
  }
}
