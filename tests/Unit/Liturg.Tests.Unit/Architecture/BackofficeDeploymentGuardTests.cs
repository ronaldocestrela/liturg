namespace Liturg.Tests.Unit.Architecture;

/// <summary>
/// Garante que os artefatos de empacotamento, produção, migração e CI/CD da Fase 6 do Backoffice respeitam as regras de isolamento e segurança (ADR-0047).
/// </summary>
public sealed class BackofficeDeploymentGuardTests
{
  private static readonly string RepositoryRoot = FindRepositoryRoot();

  /// <summary>
  /// Verifica que o Dockerfile do Backoffice existe, usa runtime non-root e publica exclusivamente <c>Liturg.Backoffice</c>.
  /// </summary>
  [Fact]
  public void Backoffice_dockerfile_must_exist_and_follow_hardened_multistage_pattern()
  {
    var dockerfilePath = Path.Combine(RepositoryRoot, "src/Client/Liturg.Backoffice/Dockerfile");
    Assert.True(File.Exists(dockerfilePath), $"Dockerfile ausente: {dockerfilePath}");

    var content = File.ReadAllText(dockerfilePath);

    Assert.Contains("FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build", content);
    Assert.Contains("FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final", content);
    Assert.Contains("src/Client/Liturg.Backoffice/Liturg.Backoffice.csproj", content);
    Assert.Contains("USER $APP_UID", content);
    Assert.Contains("/home/app/.aspnet/DataProtection-Keys", content);
    Assert.Contains("chown -R \"$APP_UID:$APP_UID\" /home/app/.aspnet", content);
    Assert.True(
      content.IndexOf("/home/app/.aspnet/DataProtection-Keys", StringComparison.Ordinal)
      < content.IndexOf("USER $APP_UID", StringComparison.Ordinal),
      "O diretório de chaves DataProtection deve ser criado com chown para $APP_UID antes de USER $APP_UID.");
    Assert.Contains("EXPOSE 8080", content);
    Assert.Contains("ENTRYPOINT [\"dotnet\", \"Liturg.Backoffice.dll\"]", content);
    Assert.DoesNotContain("Liturg.Web", content, StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>
  /// Verifica que <c>docker-compose.prod.yml</c> declara o serviço isolado <c>backoffice</c> com bind restrito, healthcheck e segredos obrigatórios no <c>api</c>.
  /// </summary>
  [Fact]
  public void Production_compose_must_define_hardened_backoffice_service_and_api_env_vars()
  {
    var composePath = Path.Combine(RepositoryRoot, "docker-compose.prod.yml");
    Assert.True(File.Exists(composePath), $"docker-compose.prod.yml ausente: {composePath}");

    var content = File.ReadAllText(composePath);

    Assert.Contains("Backoffice__Jwt__SigningKey: ${BACKOFFICE_JWT_SIGNING_KEY:?", content);
    Assert.Contains("Cors__BackofficeAllowedOrigins__0: ${BACKOFFICE_PUBLIC_URL:?", content);
    Assert.Contains("Backoffice__BootstrapAdmin__Email: ${BACKOFFICE_ADMIN_SEED_EMAIL:-}", content);
    Assert.Contains("Backoffice__BootstrapAdmin__Password: ${BACKOFFICE_ADMIN_SEED_PASSWORD:-}", content);
    Assert.Contains("dockerfile: src/Client/Liturg.Backoffice/Dockerfile", content);
    Assert.Contains("container_name: liturg-prod-backoffice", content);
    Assert.Contains("${BACKOFFICE_BIND_ADDRESS:-127.0.0.1}:${BACKOFFICE_HTTP_PORT:-8082}:8080", content);
    Assert.Contains("http://127.0.0.1:8080/health", content);
    Assert.Contains("liturg-prod-backoffice-keys:", content);
  }

  /// <summary>
  /// Verifica que <c>.env.example</c> documenta as variáveis do Backoffice sem incluir credenciais preenchidas.
  /// </summary>
  [Fact]
  public void Env_example_must_document_backoffice_variables_without_hardcoded_secrets()
  {
    var envExamplePath = Path.Combine(RepositoryRoot, ".env.example");
    Assert.True(File.Exists(envExamplePath), $".env.example ausente: {envExamplePath}");

    var lines = File.ReadAllLines(envExamplePath);
    var values = new Dictionary<string, string>(StringComparer.Ordinal);

    foreach (var raw in lines)
    {
      var trimmed = raw.Trim();
      if (trimmed.Length == 0 || trimmed.StartsWith('#'))
      {
        continue;
      }

      var idx = trimmed.IndexOf('=');
      if (idx > 0)
      {
        values[trimmed[..idx].Trim()] = trimmed[(idx + 1)..].Trim();
      }
    }

    Assert.True(values.ContainsKey("BACKOFFICE_JWT_SIGNING_KEY"));
    Assert.Equal(string.Empty, values["BACKOFFICE_JWT_SIGNING_KEY"]);

    Assert.True(values.ContainsKey("BACKOFFICE_PUBLIC_URL"));
    Assert.Equal("127.0.0.1", values["BACKOFFICE_BIND_ADDRESS"]);
    Assert.Equal("8082", values["BACKOFFICE_HTTP_PORT"]);
    Assert.Equal("http://api:8080", values["BACKOFFICE_API_BASE_URL"]);

    Assert.True(values.ContainsKey("BACKOFFICE_ADMIN_SEED_EMAIL"));
    Assert.Equal(string.Empty, values["BACKOFFICE_ADMIN_SEED_EMAIL"]);
    Assert.True(values.ContainsKey("BACKOFFICE_ADMIN_SEED_PASSWORD"));
    Assert.Equal(string.Empty, values["BACKOFFICE_ADMIN_SEED_PASSWORD"]);
  }

  /// <summary>
  /// Verifica que o script de migrations e o workflow de CI validam os scripts de Account, Assistant e Backoffice além do build Docker.
  /// </summary>
  [Fact]
  public void Migration_script_and_ci_workflow_must_cover_backoffice_migrations_and_docker()
  {
    var scriptPath = Path.Combine(RepositoryRoot, "scripts/generate-migration-scripts.sh");
    var scriptContent = File.ReadAllText(scriptPath);

    Assert.Contains("04-account", scriptContent);
    Assert.Contains("06-assistant", scriptContent);
    Assert.Contains("07-backoffice", scriptContent);
    Assert.Contains("BackofficeDbContext", scriptContent);

    var ciPath = Path.Combine(RepositoryRoot, ".github/workflows/ci-tests.yml");
    var ciContent = File.ReadAllText(ciPath);

    Assert.Contains("07-backoffice.idempotent.sql", ciContent);
    Assert.Contains("04-account.idempotent.sql", ciContent);
    Assert.Contains("06-assistant.idempotent.sql", ciContent);
    Assert.Contains("src/Client/Liturg.Backoffice/Dockerfile", ciContent);
    Assert.Contains("docker-compose.prod.yml", ciContent);
  }

  private static string FindRepositoryRoot()
  {
    var directory = new DirectoryInfo(AppContext.BaseDirectory);

    while (directory is not null)
    {
      if (File.Exists(Path.Combine(directory.FullName, "Liturg.slnx")))
      {
        return directory.FullName;
      }

      directory = directory.Parent;
    }

    throw new InvalidOperationException("Não foi possível localizar a raiz do repositório (Liturg.slnx).");
  }
}
