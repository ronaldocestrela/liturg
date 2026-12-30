using System.Xml.Linq;

namespace Liturg.Tests.Unit.Architecture;

/// <summary>
/// Garante o gerenciamento centralizado de pacotes, o isolamento das dependências de IA e a exigência de documentação XML.
/// </summary>
public sealed class ContractsAndPackagingGuardTests
{
  private static readonly string RepositoryRoot = FindRepositoryRoot();

  private static readonly string[] XmlDocRequiredProjects =
  [
    "Liturg.SharedKernel",
    "Liturg.ApiHost",
    "Liturg.Modules.Subscriptions.Domain",
    "Liturg.Modules.Subscriptions.Application",
    "Liturg.Modules.Subscriptions.Infrastructure",
    "Liturg.Modules.Subscriptions.Api",
    "Liturg.Modules.Assistant.Domain",
    "Liturg.Modules.Assistant.Application",
    "Liturg.Modules.Assistant.Infrastructure",
    "Liturg.Modules.Assistant.Api",
    "Liturg.Modules.Backoffice.Domain",
    "Liturg.Modules.Backoffice.Application",
    "Liturg.Modules.Backoffice.Infrastructure",
    "Liturg.Modules.Backoffice.Api",
    "Liturg.Modules.Bible.Domain",
    "Liturg.Modules.Bible.Application",
    "Liturg.Modules.Bible.Infrastructure",
    "Liturg.Modules.Bible.Api",
    "Liturg.Modules.Audio.Domain",
    "Liturg.Modules.Audio.Application",
    "Liturg.Modules.Audio.Infrastructure",
    "Liturg.Modules.Audio.Api",
    "Liturg.Backoffice",
  ];

  /// <summary>
  /// Verifica se Directory.Packages.props existe na raiz com gerenciamento centralizado ativo e pacotes de IA declarados.
  /// </summary>
  [Fact]
  public void Directory_packages_props_must_enable_central_management_and_declare_ai_packages()
  {
    var propsPath = Path.Combine(RepositoryRoot, "Directory.Packages.props");
    Assert.True(File.Exists(propsPath), "Arquivo Directory.Packages.props ausente na raiz do repositório.");

    var document = XDocument.Load(propsPath);
    XNamespace msbuild = document.Root?.Name.Namespace ?? XNamespace.None;

    var manageCentrally = document
      .Descendants(msbuild + "ManagePackageVersionsCentrally")
      .Select(e => e.Value.Trim())
      .FirstOrDefault();

    Assert.Equal("true", manageCentrally, ignoreCase: true);

    var declaredPackages = document
      .Descendants(msbuild + "PackageVersion")
      .Select(e => e.Attribute("Include")?.Value)
      .Where(v => !string.IsNullOrWhiteSpace(v))
      .ToHashSet(StringComparer.OrdinalIgnoreCase);

    Assert.Contains("Microsoft.Extensions.AI.Abstractions", declaredPackages);
    Assert.Contains("Microsoft.Extensions.AI", declaredPackages);
  }

  /// <summary>
  /// Verifica se nenhum projeto da solution declara versões inline em PackageReference.
  /// </summary>
  [Fact]
  public void No_csproj_may_declare_inline_package_versions()
  {
    var csprojFiles = Directory.EnumerateFiles(Path.Combine(RepositoryRoot, "src"), "*.csproj", SearchOption.AllDirectories)
      .Concat(Directory.EnumerateFiles(Path.Combine(RepositoryRoot, "tests"), "*.csproj", SearchOption.AllDirectories));

    var violations = new List<string>();

    foreach (var csprojPath in csprojFiles)
    {
      var document = XDocument.Load(csprojPath);
      XNamespace msbuild = document.Root?.Name.Namespace ?? XNamespace.None;
      var relativePath = Path.GetRelativePath(RepositoryRoot, csprojPath).Replace('\\', '/');

      foreach (var pkg in document.Descendants(msbuild + "PackageReference"))
      {
        var versionAttr = pkg.Attribute("Version");
        var versionElement = pkg.Element(msbuild + "Version");
        if (versionAttr is not null || versionElement is not null)
        {
          var include = pkg.Attribute("Include")?.Value ?? "(desconhecido)";
          violations.Add($"{relativePath}: PackageReference '{include}' não deve declarar Version inline.");
        }
      }
    }

    Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
  }

  /// <summary>
  /// Garante que a camada Domain do Assistant permaneça livre de SDKs de IA e que Application dependa apenas de abstrações (ADR-0032).
  /// </summary>
  [Fact]
  public void Assistant_ai_package_references_must_respect_clean_boundaries()
  {
    var domainPackages = ReadPackageReferences("src/Modules/Assistant/Liturg.Modules.Assistant.Domain/Liturg.Modules.Assistant.Domain.csproj");
    var applicationPackages = ReadPackageReferences("src/Modules/Assistant/Liturg.Modules.Assistant.Application/Liturg.Modules.Assistant.Application.csproj");
    var infrastructurePackages = ReadPackageReferences("src/Modules/Assistant/Liturg.Modules.Assistant.Infrastructure/Liturg.Modules.Assistant.Infrastructure.csproj");

    Assert.DoesNotContain(domainPackages, p => p.StartsWith("Microsoft.Extensions.AI", StringComparison.OrdinalIgnoreCase));
    Assert.Contains("Microsoft.Extensions.AI.Abstractions", applicationPackages, StringComparer.OrdinalIgnoreCase);
    Assert.DoesNotContain("Microsoft.Extensions.AI", applicationPackages, StringComparer.OrdinalIgnoreCase);
    Assert.Contains("Microsoft.Extensions.AI", infrastructurePackages, StringComparer.OrdinalIgnoreCase);
  }

  /// <summary>
  /// Verifica se os módulos Subscriptions, Assistant, SharedKernel e ApiHost geram arquivo de documentação XML (impondo &lt;summary&gt; via CS1591).
  /// </summary>
  [Fact]
  public void Required_projects_must_generate_xml_documentation_files()
  {
    var buildPropsPath = Path.Combine(RepositoryRoot, "Directory.Build.props");
    var buildPropsText = File.ReadAllText(buildPropsPath);

    var missing = new List<string>();

    foreach (var projectName in XmlDocRequiredProjects)
    {
      var csprojPath = Directory.EnumerateFiles(Path.Combine(RepositoryRoot, "src"), $"{projectName}.csproj", SearchOption.AllDirectories)
        .FirstOrDefault();

      Assert.NotNull(csprojPath);

      var csprojText = File.ReadAllText(csprojPath!);
      var hasInCsproj = csprojText.Contains("<GenerateDocumentationFile>true</GenerateDocumentationFile>", StringComparison.OrdinalIgnoreCase);
      var hasInBuildProps = buildPropsText.Contains("<GenerateDocumentationFile>true</GenerateDocumentationFile>", StringComparison.OrdinalIgnoreCase)
        && (buildPropsText.Contains(projectName, StringComparison.OrdinalIgnoreCase)
          || (projectName.StartsWith("Liturg.Modules.Subscriptions.", StringComparison.Ordinal) && buildPropsText.Contains("Liturg.Modules.Subscriptions.", StringComparison.Ordinal))
          || (projectName.StartsWith("Liturg.Modules.Assistant.", StringComparison.Ordinal) && buildPropsText.Contains("Liturg.Modules.Assistant.", StringComparison.Ordinal))
          || (projectName.StartsWith("Liturg.Modules.Backoffice.", StringComparison.Ordinal) && buildPropsText.Contains("Liturg.Modules.Backoffice.", StringComparison.Ordinal))
          || (projectName.StartsWith("Liturg.Modules.Bible.", StringComparison.Ordinal) && buildPropsText.Contains("Liturg.Modules.Bible.", StringComparison.Ordinal))
          || (projectName.StartsWith("Liturg.Modules.Audio.", StringComparison.Ordinal) && buildPropsText.Contains("Liturg.Modules.Audio.", StringComparison.Ordinal)));

      if (!hasInCsproj && !hasInBuildProps)
      {
        missing.Add(projectName);
      }
    }

    Assert.True(missing.Count == 0, $"Projetos sem GenerateDocumentationFile=true: {string.Join(", ", missing)}");
  }

  private static HashSet<string> ReadPackageReferences(string relativePath)
  {
    var fullPath = Path.Combine(RepositoryRoot, relativePath);
    var document = XDocument.Load(fullPath);
    XNamespace msbuild = document.Root?.Name.Namespace ?? XNamespace.None;

    return document
      .Descendants(msbuild + "PackageReference")
      .Select(e => e.Attribute("Include")?.Value)
      .Where(v => !string.IsNullOrWhiteSpace(v))
      .Select(v => v!)
      .ToHashSet(StringComparer.OrdinalIgnoreCase);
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

