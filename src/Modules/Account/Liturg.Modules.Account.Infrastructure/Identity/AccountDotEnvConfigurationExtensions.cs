using Microsoft.Extensions.Configuration;

namespace Liturg.Modules.Account.Infrastructure.Identity;

/// <summary>
/// Extensões para carregar configurações sensíveis do módulo Account (incluindo login social) a partir do arquivo <c>.env</c>.
/// </summary>
public static class AccountDotEnvConfigurationExtensions
{
  private static readonly IReadOnlyDictionary<string, string> EnvKeyMap =
    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
      ["JWT_SIGNING_KEY"] = "Account:Jwt:SigningKey",
      ["GOOGLE_AUTH_ENABLED"] = "Account:External:Google:Enabled",
      ["GOOGLE_CLIENT_ID"] = "Account:External:Google:ClientId",
      ["GOOGLE_CLIENT_SECRET"] = "Account:External:Google:ClientSecret",
      ["MICROSOFT_AUTH_ENABLED"] = "Account:External:Microsoft:Enabled",
      ["MICROSOFT_CLIENT_ID"] = "Account:External:Microsoft:ClientId",
      ["MICROSOFT_CLIENT_SECRET"] = "Account:External:Microsoft:ClientSecret",
      ["MICROSOFT_TENANT_ID"] = "Account:External:Microsoft:TenantId",
      ["APPLE_AUTH_ENABLED"] = "Account:External:Apple:Enabled",
      ["APPLE_CLIENT_ID"] = "Account:External:Apple:ClientId",
      ["APPLE_CLIENT_SECRET"] = "Account:External:Apple:ClientSecret",
      ["APPLE_TEAM_ID"] = "Account:External:Apple:TeamId",
      ["APPLE_KEY_ID"] = "Account:External:Apple:KeyId",
      ["APPLE_PRIVATE_KEY"] = "Account:External:Apple:PrivateKey"
    };

  /// <summary>
  /// Carrega credenciais de conta e login social do arquivo <c>.env</c> encontrado a partir do diretório informado.
  /// Variáveis já presentes no ambiente do processo têm precedência sobre o arquivo <c>.env</c>.
  /// </summary>
  /// <param name="builder">Construtor de configuração da aplicação.</param>
  /// <param name="startDirectory">Diretório inicial para busca do arquivo <c>.env</c>.</param>
  /// <returns>O próprio <see cref="IConfigurationBuilder"/> para encadeamento.</returns>
  public static IConfigurationBuilder AddAccountDotEnv(
    this IConfigurationBuilder builder,
    string? startDirectory = null)
  {
    var envPath = FindDotEnvFile(startDirectory ?? Directory.GetCurrentDirectory());
    if (envPath is null)
    {
      return builder;
    }

    var parsed = ParseToAccountSettings(File.ReadAllText(envPath));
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
  /// Converte o conteúdo de um arquivo <c>.env</c> nas chaves de configuração <c>Account:*</c>.
  /// </summary>
  /// <param name="content">Conteúdo textual do arquivo <c>.env</c>.</param>
  /// <returns>Dicionário mapeado para as chaves de configuração do módulo Account.</returns>
  public static Dictionary<string, string?> ParseToAccountSettings(string content)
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
