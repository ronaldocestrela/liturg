using Liturg.Modules.Backoffice.Infrastructure.Security;
using Microsoft.Extensions.Configuration;

namespace Liturg.Tests.Unit.Backoffice;

/// <summary>
/// Testes unitários para o carregador de variáveis <c>BACKOFFICE_*</c> a partir de <c>.env</c> (ADR-0047).
/// </summary>
public sealed class BackofficeDotEnvConfigurationTests
{
  /// <summary>
  /// Verifica o mapeamento completo das variáveis <c>BACKOFFICE_*</c> ignorando comentários e valores vazios.
  /// </summary>
  [Fact]
  public void ParseToBackofficeSettings_maps_all_supported_variables_and_strips_quotes()
  {
    const string envContent = """
      # Configuração do Backoffice
      BACKOFFICE_JWT_SIGNING_KEY="chave-secreta-backoffice-com-mais-de-32-chars"
      export BACKOFFICE_PUBLIC_URL='https://admin.liturg.exemplo'
      BACKOFFICE_ADMIN_SEED_EMAIL=admin@liturg.exemplo
      BACKOFFICE_ADMIN_SEED_PASSWORD="SenhaForte#2026"
      BACKOFFICE_ADMIN_SEED_DISPLAY_NAME="Administrador Principal"
      BACKOFFICE_RATE_LIMIT_PERMIT=150
      BACKOFFICE_AUTH_RATE_LIMIT_PERMIT=8
      BACKOFFICE_UNUSED_VAR=ignorar
      BACKOFFICE_EMPTY_VALUE=
      """;

    var settings = BackofficeDotEnvConfigurationExtensions.ParseToBackofficeSettings(envContent);

    Assert.Equal("chave-secreta-backoffice-com-mais-de-32-chars", settings["Backoffice:Jwt:SigningKey"]);
    Assert.Equal("https://admin.liturg.exemplo", settings["Cors:BackofficeAllowedOrigins:0"]);
    Assert.Equal("admin@liturg.exemplo", settings["Backoffice:BootstrapAdmin:Email"]);
    Assert.Equal("SenhaForte#2026", settings["Backoffice:BootstrapAdmin:Password"]);
    Assert.Equal("Administrador Principal", settings["Backoffice:BootstrapAdmin:DisplayName"]);
    Assert.Equal("150", settings["RateLimiting:BackofficePermitLimit"]);
    Assert.Equal("8", settings["RateLimiting:BackofficeAuthPermitLimit"]);
    Assert.DoesNotContain("BACKOFFICE_UNUSED_VAR", settings.Keys);
  }

  /// <summary>
  /// Garante que variáveis de ambiente do processo têm precedência sobre o arquivo <c>.env</c>.
  /// </summary>
  [Fact]
  public void AddBackofficeDotEnv_does_not_override_existing_process_environment_variables()
  {
    var tempDir = Directory.CreateTempSubdirectory("liturg-bo-dotenv-");
    var envVarName = "Backoffice__BootstrapAdmin__Email";
    var previousValue = Environment.GetEnvironmentVariable(envVarName);

    try
    {
      File.WriteAllText(
        Path.Combine(tempDir.FullName, ".env"),
        """
        BACKOFFICE_ADMIN_SEED_EMAIL=from-dotenv@liturg.exemplo
        BACKOFFICE_PUBLIC_URL=https://admin.liturg.exemplo
        """);

      Environment.SetEnvironmentVariable(envVarName, "from-process@liturg.exemplo");

      var config = new ConfigurationBuilder()
        .AddBackofficeDotEnv(tempDir.FullName)
        .Build();

      Assert.Null(config["Backoffice:BootstrapAdmin:Email"]);
      Assert.Equal("https://admin.liturg.exemplo", config["Cors:BackofficeAllowedOrigins:0"]);
    }
    finally
    {
      Environment.SetEnvironmentVariable(envVarName, previousValue);
      tempDir.Delete(recursive: true);
    }
  }
}
