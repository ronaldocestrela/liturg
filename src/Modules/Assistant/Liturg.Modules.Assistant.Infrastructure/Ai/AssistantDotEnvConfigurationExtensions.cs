using Microsoft.Extensions.Configuration;

namespace Liturg.Modules.Assistant.Infrastructure.Ai;

/// <summary>
/// Extensões para carregar configurações do módulo Assistant a partir do arquivo <c>.env</c> local (ADR-0032 / ADR-0037).
/// </summary>
public static class AssistantDotEnvConfigurationExtensions
{
  private static readonly IReadOnlyDictionary<string, string> EnvKeyMap =
    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
      ["ASSISTANT_AI_PROVIDER"] = "Assistant:Ai:Provider",
      ["ASSISTANT_AI_CHAT_MODEL"] = "Assistant:Ai:ChatModel",
      ["ASSISTANT_AI_QUERY_EXPANSION_MODEL"] = "Assistant:Ai:QueryExpansionModel",
      ["ASSISTANT_AI_CHAT_BASE_URL"] = "Assistant:Ai:ChatBaseUrl",
      ["ASSISTANT_AI_CHAT_API_KEY"] = "Assistant:Ai:ChatApiKey",
      ["ASSISTANT_AI_EMBEDDING_MODEL"] = "Assistant:Ai:EmbeddingModel",
      ["ASSISTANT_AI_EMBEDDING_BASE_URL"] = "Assistant:Ai:EmbeddingBaseUrl",
      ["ASSISTANT_AI_EMBEDDING_API_KEY"] = "Assistant:Ai:EmbeddingApiKey",
      ["ASSISTANT_AI_MIN_SIMILARITY"] = "Assistant:Ai:MinimumSimilarityThreshold",
      ["ASSISTANT_AI_MODERATE_SIMILARITY"] = "Assistant:Ai:ModerateSimilarityThreshold",
      ["ASSISTANT_AI_REASONING_EFFORT"] = "Assistant:Ai:ReasoningEffort",
      ["ASSISTANT_AI_HTTP_TIMEOUT_SECONDS"] = "Assistant:Ai:HttpTimeoutSeconds",
      ["ASSISTANT_QUOTA_DAILY_MESSAGES"] = "Assistant:Ai:DailyMessageQuotaPerUser",
      ["ASSISTANT_QUOTA_MONTHLY_TOKENS"] = "Assistant:Ai:MonthlyTokenQuotaPerUser",
      ["ASSISTANT_COST_INPUT_PER_1M_USD"] = "Assistant:Ai:InputCostPerMillionTokensUsd",
      ["ASSISTANT_COST_OUTPUT_PER_1M_USD"] = "Assistant:Ai:OutputCostPerMillionTokensUsd",
      ["ASSISTANT_ANOMALY_DAILY_RATIO"] = "Assistant:Ai:AnomalyDailyMessageWarningRatio",
      ["ASSISTANT_ANOMALY_MONTHLY_RATIO"] = "Assistant:Ai:AnomalyMonthlyTokenWarningRatio",
      ["ASSISTANT_ANOMALY_REQUEST_COST_USD"] = "Assistant:Ai:AnomalyEstimatedRequestCostUsdThreshold"
    };

  /// <summary>
  /// Carrega variáveis <c>ASSISTANT_AI_*</c> do arquivo <c>.env</c> sem sobrescrever variáveis já presentes no ambiente.
  /// </summary>
  /// <param name="builder">Construtor de configuração da aplicação.</param>
  /// <param name="startDirectory">Diretório inicial para busca do arquivo <c>.env</c>.</param>
  /// <returns>O próprio <see cref="IConfigurationBuilder"/> para encadeamento.</returns>
  public static IConfigurationBuilder AddAssistantDotEnv(
    this IConfigurationBuilder builder,
    string? startDirectory = null)
  {
    var envPath = FindDotEnvFile(startDirectory ?? Directory.GetCurrentDirectory());
    if (envPath is null)
    {
      return builder;
    }

    var parsed = ParseToAssistantSettings(File.ReadAllText(envPath));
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
  /// Converte o conteúdo textual de um arquivo <c>.env</c> nas chaves <c>Assistant:Ai:*</c>.
  /// </summary>
  /// <param name="content">Conteúdo textual do arquivo <c>.env</c>.</param>
  /// <returns>Dicionário mapeado para as chaves de configuração do módulo Assistant.</returns>
  public static Dictionary<string, string?> ParseToAssistantSettings(string content)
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
