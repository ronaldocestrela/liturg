namespace Liturg.Tests.Unit.Architecture;

/// <summary>
/// Garante que o pipeline de CI/CD, os scripts de migração SQL, o checklist de rollout e a documentação do módulo <c>Bible</c> atendem aos critérios da Fase 5.
/// </summary>
public sealed class BibleDeploymentGuardTests
{
  private static readonly string RepositoryRoot = FindRepositoryRoot();

  /// <summary>
  /// Verifica que o script de migrations e o workflow de CI cobrem <c>08-bible.idempotent.sql</c> e validam o build em <c>Release</c> dos hosts e clientes.
  /// </summary>
  [Fact]
  public void Migration_script_and_ci_workflow_must_cover_bible_migrations_and_release_builds()
  {
    var scriptPath = Path.Combine(RepositoryRoot, "scripts/generate-migration-scripts.sh");
    Assert.True(File.Exists(scriptPath), $"Script de migrations ausente: {scriptPath}");

    var scriptContent = File.ReadAllText(scriptPath);
    Assert.Contains("08-bible", scriptContent);
    Assert.Contains("BibleDbContext", scriptContent);

    var ciPath = Path.Combine(RepositoryRoot, ".github/workflows/ci-tests.yml");
    Assert.True(File.Exists(ciPath), $"Workflow de CI ausente: {ciPath}");

    var ciContent = File.ReadAllText(ciPath);
    Assert.Contains("08-bible.idempotent.sql", ciContent);
    Assert.Contains("src/Host/Liturg.ApiHost/Liturg.ApiHost.csproj", ciContent);
    Assert.Contains("src/Client/Liturg.Web/Liturg.Web.csproj", ciContent);
    Assert.Contains("src/Client/Liturg.Web.Client/Liturg.Web.Client.csproj", ciContent);
    Assert.Contains("src/Client/Liturg.Mobile/Liturg.Mobile.csproj", ciContent);
    Assert.Contains("--configuration Release", ciContent);
  }

  /// <summary>
  /// Verifica que o checklist operacional de rollout da Bíblia existe e documenta migration idempotente, ingestão CLI, smoke tests e rollback.
  /// </summary>
  [Fact]
  public void Bible_rollout_checklist_must_document_migration_ingestion_smoke_tests_and_rollback()
  {
    var checklistPath = Path.Combine(RepositoryRoot, "docs/bible/rollout-checklist.md");
    Assert.True(File.Exists(checklistPath), $"Checklist de rollout ausente: {checklistPath}");

    var content = File.ReadAllText(checklistPath);
    Assert.Contains("08-bible.idempotent.sql", content);
    Assert.Contains("ingest-bible", content);
    Assert.Contains("docs/data_fonts/biblia-catolica.json", content);
    Assert.Contains("--dry-run", content);
    Assert.Contains("/biblia", content);
    Assert.Contains("/conta?aba=calendario", content);
    Assert.Contains("/conta?aba=conquistas", content);
    Assert.Contains("Rollback", content, StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>
  /// Verifica que o <c>README.md</c> documenta o 8º módulo (<c>Bible</c>), as rotas <c>/api/v1/biblia/*</c>, a rota <c>/biblia</c>, o checklist de rollout e os ADRs 0052–0054.
  /// </summary>
  [Fact]
  public void Readme_must_document_bible_module_endpoints_route_and_adrs()
  {
    var readmePath = Path.Combine(RepositoryRoot, "README.md");
    Assert.True(File.Exists(readmePath), $"README.md ausente: {readmePath}");

    var content = File.ReadAllText(readmePath);
    Assert.Contains("Bible", content);
    Assert.Contains("/api/v1/biblia/desafio", content);
    Assert.Contains("/biblia", content);
    Assert.Contains("ingest-bible", content);
    Assert.Contains("docs/bible/rollout-checklist.md", content);
    Assert.Contains("0052-modulo-bible-canon-compartilhado-e-ingestao-cli.md", content);
    Assert.Contains("0053-dominio-desafio-biblia-balanceamento-e-ciclos.md", content);
    Assert.Contains("0054-experiencia-biblia-cache-local-e-integracao-conta.md", content);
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
