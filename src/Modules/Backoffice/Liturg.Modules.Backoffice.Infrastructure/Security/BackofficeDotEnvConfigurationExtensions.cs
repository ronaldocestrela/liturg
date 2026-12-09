using Microsoft.Extensions.Configuration;

namespace Liturg.Modules.Backoffice.Infrastructure.Security;

/// <summary>
/// Extensões para carregar configurações administrativas do módulo Backoffice a partir do arquivo <c>.env</c> local (ADR-0042 e ADR-0047).
/// </summary>
public static class BackofficeDotEnvConfigurationExtensions
{
  private static readonly IReadOnlyDictionary<string, string> EnvKeyMap =
    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
      ["BACKOFFICE_JWT_SIGNING_KEY"] = "Backoffice:Jwt:SigningKey",
      ["BACKOFFICE_PUBLIC_URL"] = "Cors:BackofficeAllowedOrigins:0",
      ["BACKOFFICE_ADMIN_SEED_EMAIL"] = "Backoffice:BootstrapAdmin:Email",
      ["BACKOFFICE_ADMIN_SEED_PASSWORD"] = "Backoffice:BootstrapAdmin:Password",
      ["BACKOFFICE_ADMIN_SEED_DISPLAY_NAME"] = "Backoffice:BootstrapAdmin:DisplayName",
      ["BACKOFFICE_RATE_LIMIT_PERMIT"] = "RateLimiting:BackofficePermitLimit",
      ["BACKOFFICE_AUTH_RATE_LIMIT_PERMIT"] = "RateLimiting:BackofficeAuthPermitLimit"
    };

  /// <summary>
  /// Carrega variáveis <c>BACKOFFICE_*</c> do arquivo <c>.env</c> sem sobrescrever variáveis já presentes no ambiente do processo.
  /// </summary>
  /// <param name="builder">Construtor de configuração da aplicação.</param>
  /// <param name="startDirectory">Diretório inicial para busca do arquivo <c>.env</c>.</param>
  /// <returns>O próprio <see cref="IConfigurationBuilder"/> para encadeamento.</returns>
  public static IConfigurationBuilder AddBackofficeDotEnv(
    this IConfigurationBuilder builder,
    string? startDirectory = null)
  {
    var envPath = FindDotEnvFile(startDirectory ?? Directory.GetCurrentDirectory());
    if (envPath is null)
    {
      return builder;
    }

    var parsed = ParseToBackofficeSettings(File.ReadAllText(envPath));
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
  /// Converte o conteúdo textual de um arquivo <c>.env</c> nas chaves de configuração do módulo Backoffice.
  /// </summary>
  /// <param name="content">Conteúdo textual do arquivo <c>.env</c>.</param>
  /// <returns>Dicionário mapeado para as chaves de configuração do Backoffice.</returns>
  public static Dictionary<string, string?> ParseToBackofficeSettings(string content)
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
