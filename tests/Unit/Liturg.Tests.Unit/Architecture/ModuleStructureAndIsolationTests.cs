using System.Xml.Linq;

namespace Liturg.Tests.Unit.Architecture;

/// <summary>
/// Garante a presença na solution e o isolamento arquitetural das camadas dos módulos Subscriptions e Assistant.
/// </summary>
public sealed class ModuleStructureAndIsolationTests
{
    private static readonly string RepositoryRoot = FindRepositoryRoot();

    private static readonly string[] RequiredModuleProjects =
    [
        "src/Modules/Subscriptions/Liturg.Modules.Subscriptions.Domain/Liturg.Modules.Subscriptions.Domain.csproj",
        "src/Modules/Subscriptions/Liturg.Modules.Subscriptions.Application/Liturg.Modules.Subscriptions.Application.csproj",
        "src/Modules/Subscriptions/Liturg.Modules.Subscriptions.Infrastructure/Liturg.Modules.Subscriptions.Infrastructure.csproj",
        "src/Modules/Subscriptions/Liturg.Modules.Subscriptions.Api/Liturg.Modules.Subscriptions.Api.csproj",
        "src/Modules/Assistant/Liturg.Modules.Assistant.Domain/Liturg.Modules.Assistant.Domain.csproj",
        "src/Modules/Assistant/Liturg.Modules.Assistant.Application/Liturg.Modules.Assistant.Application.csproj",
        "src/Modules/Assistant/Liturg.Modules.Assistant.Infrastructure/Liturg.Modules.Assistant.Infrastructure.csproj",
        "src/Modules/Assistant/Liturg.Modules.Assistant.Api/Liturg.Modules.Assistant.Api.csproj",
        "src/Modules/Backoffice/Liturg.Modules.Backoffice.Domain/Liturg.Modules.Backoffice.Domain.csproj",
        "src/Modules/Backoffice/Liturg.Modules.Backoffice.Application/Liturg.Modules.Backoffice.Application.csproj",
        "src/Modules/Backoffice/Liturg.Modules.Backoffice.Infrastructure/Liturg.Modules.Backoffice.Infrastructure.csproj",
        "src/Modules/Backoffice/Liturg.Modules.Backoffice.Api/Liturg.Modules.Backoffice.Api.csproj",
        "src/Modules/Bible/Liturg.Modules.Bible.Domain/Liturg.Modules.Bible.Domain.csproj",
        "src/Modules/Bible/Liturg.Modules.Bible.Application/Liturg.Modules.Bible.Application.csproj",
        "src/Modules/Bible/Liturg.Modules.Bible.Infrastructure/Liturg.Modules.Bible.Infrastructure.csproj",
        "src/Modules/Bible/Liturg.Modules.Bible.Api/Liturg.Modules.Bible.Api.csproj",
        "src/Modules/Audio/Liturg.Modules.Audio.Domain/Liturg.Modules.Audio.Domain.csproj",
        "src/Modules/Audio/Liturg.Modules.Audio.Application/Liturg.Modules.Audio.Application.csproj",
        "src/Modules/Audio/Liturg.Modules.Audio.Infrastructure/Liturg.Modules.Audio.Infrastructure.csproj",
        "src/Modules/Audio/Liturg.Modules.Audio.Api/Liturg.Modules.Audio.Api.csproj",
    ];

    /// <summary>
    /// Verifica se todos os projetos dos módulos Subscriptions e Assistant existem no disco e estão registrados na Liturg.slnx.
    /// </summary>
    [Fact]
    public void Subscriptions_and_Assistant_projects_must_exist_and_be_in_solution()
    {
        var slnxPath = Path.Combine(RepositoryRoot, "Liturg.slnx");
        var slnxDocument = XDocument.Load(slnxPath);
        var solutionProjectPaths = slnxDocument
            .Descendants("Project")
            .Select(e => (e.Attribute("Path")?.Value ?? string.Empty).Replace('\\', '/'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var violations = new List<string>();

        foreach (var relativePath in RequiredModuleProjects)
        {
            var fullPath = Path.Combine(RepositoryRoot, relativePath);
            if (!File.Exists(fullPath))
            {
                violations.Add($"Arquivo de projeto ausente: {relativePath}");
            }

            if (!solutionProjectPaths.Contains(relativePath))
            {
                violations.Add($"Projeto não registrado em Liturg.slnx: {relativePath}");
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    /// <summary>
    /// Verifica se as camadas Domain e Application respeitam o isolamento do monólito modular e das ADRs 0002 e 0034.
    /// </summary>
    [Fact]
    public void Subscriptions_and_Assistant_layers_must_respect_dependency_boundaries()
    {
        var violations = new List<string>();

        AssertAllowedProjectReferences(
            "src/Modules/Subscriptions/Liturg.Modules.Subscriptions.Domain/Liturg.Modules.Subscriptions.Domain.csproj",
            allowedProjectNames: ["Liturg.SharedKernel"],
            forbidEfCore: true,
            violations);

        AssertAllowedProjectReferences(
            "src/Modules/Subscriptions/Liturg.Modules.Subscriptions.Application/Liturg.Modules.Subscriptions.Application.csproj",
            allowedProjectNames: ["Liturg.SharedKernel", "Liturg.Modules.Subscriptions.Domain"],
            forbidEfCore: true,
            violations);

        AssertAllowedProjectReferences(
            "src/Modules/Subscriptions/Liturg.Modules.Subscriptions.Infrastructure/Liturg.Modules.Subscriptions.Infrastructure.csproj",
            allowedProjectNames: ["Liturg.Modules.Subscriptions.Application", "Liturg.Modules.Subscriptions.Domain"],
            forbidEfCore: false,
            violations);

        AssertAllowedProjectReferences(
            "src/Modules/Subscriptions/Liturg.Modules.Subscriptions.Api/Liturg.Modules.Subscriptions.Api.csproj",
            allowedProjectNames: ["Liturg.Modules.Subscriptions.Application", "Liturg.Modules.Subscriptions.Domain"],
            forbidEfCore: true,
            violations);

        AssertAllowedProjectReferences(
            "src/Modules/Assistant/Liturg.Modules.Assistant.Domain/Liturg.Modules.Assistant.Domain.csproj",
            allowedProjectNames: ["Liturg.SharedKernel"],
            forbidEfCore: true,
            violations);

        // ADR-0034: Assistant comunica-se com Subscriptions exclusivamente pelo contrato público de Subscriptions.Application.
        AssertAllowedProjectReferences(
            "src/Modules/Assistant/Liturg.Modules.Assistant.Application/Liturg.Modules.Assistant.Application.csproj",
            allowedProjectNames:
            [
                "Liturg.SharedKernel",
                "Liturg.Modules.Assistant.Domain",
                "Liturg.Modules.Subscriptions.Application"
            ],
            forbidEfCore: true,
            violations);

        AssertAllowedProjectReferences(
            "src/Modules/Assistant/Liturg.Modules.Assistant.Infrastructure/Liturg.Modules.Assistant.Infrastructure.csproj",
            allowedProjectNames: ["Liturg.Modules.Assistant.Application", "Liturg.Modules.Assistant.Domain"],
            forbidEfCore: false,
            violations);

        AssertAllowedProjectReferences(
            "src/Modules/Assistant/Liturg.Modules.Assistant.Api/Liturg.Modules.Assistant.Api.csproj",
            allowedProjectNames: ["Liturg.Modules.Assistant.Application", "Liturg.Modules.Assistant.Domain"],
            forbidEfCore: true,
            violations);

        AssertAllowedProjectReferences(
            "src/Modules/Backoffice/Liturg.Modules.Backoffice.Domain/Liturg.Modules.Backoffice.Domain.csproj",
            allowedProjectNames: ["Liturg.SharedKernel"],
            forbidEfCore: true,
            violations);

        // ADR-0041: Backoffice comunica-se com outros módulos exclusivamente pelos contratos públicos de Application.
        AssertAllowedProjectReferences(
            "src/Modules/Backoffice/Liturg.Modules.Backoffice.Application/Liturg.Modules.Backoffice.Application.csproj",
            allowedProjectNames:
            [
                "Liturg.SharedKernel",
                "Liturg.Modules.Backoffice.Domain",
                "Liturg.Modules.Account.Application",
                "Liturg.Modules.Subscriptions.Application",
                "Liturg.Modules.Assistant.Application"
            ],
            forbidEfCore: true,
            violations);

        AssertAllowedProjectReferences(
            "src/Modules/Backoffice/Liturg.Modules.Backoffice.Infrastructure/Liturg.Modules.Backoffice.Infrastructure.csproj",
            allowedProjectNames: ["Liturg.Modules.Backoffice.Application", "Liturg.Modules.Backoffice.Domain"],
            forbidEfCore: false,
            violations);

        AssertAllowedProjectReferences(
            "src/Modules/Backoffice/Liturg.Modules.Backoffice.Api/Liturg.Modules.Backoffice.Api.csproj",
            allowedProjectNames: ["Liturg.Modules.Backoffice.Application", "Liturg.Modules.Backoffice.Domain"],
            forbidEfCore: true,
            violations);

        // ADR-0052: Módulo Bible permanece isolado, consumindo o cânon católico via Liturg.SharedKernel.
        AssertAllowedProjectReferences(
            "src/Modules/Bible/Liturg.Modules.Bible.Domain/Liturg.Modules.Bible.Domain.csproj",
            allowedProjectNames: ["Liturg.SharedKernel"],
            forbidEfCore: true,
            violations);

        AssertAllowedProjectReferences(
            "src/Modules/Bible/Liturg.Modules.Bible.Application/Liturg.Modules.Bible.Application.csproj",
            allowedProjectNames: ["Liturg.SharedKernel", "Liturg.Modules.Bible.Domain"],
            forbidEfCore: true,
            violations);

        AssertAllowedProjectReferences(
            "src/Modules/Bible/Liturg.Modules.Bible.Infrastructure/Liturg.Modules.Bible.Infrastructure.csproj",
            allowedProjectNames: ["Liturg.Modules.Bible.Application", "Liturg.Modules.Bible.Domain"],
            forbidEfCore: false,
            violations);

        AssertAllowedProjectReferences(
            "src/Modules/Bible/Liturg.Modules.Bible.Api/Liturg.Modules.Bible.Api.csproj",
            allowedProjectNames: ["Liturg.Modules.Bible.Application", "Liturg.Modules.Bible.Domain"],
            forbidEfCore: true,
            violations);

        // ADR-0055/ADR-0056: Módulo Audio comunica-se com Subscriptions, Liturgy e Bible exclusivamente via contratos públicos de Application.
        AssertAllowedProjectReferences(
            "src/Modules/Audio/Liturg.Modules.Audio.Domain/Liturg.Modules.Audio.Domain.csproj",
            allowedProjectNames: ["Liturg.SharedKernel"],
            forbidEfCore: true,
            violations);

        AssertAllowedProjectReferences(
            "src/Modules/Audio/Liturg.Modules.Audio.Application/Liturg.Modules.Audio.Application.csproj",
            allowedProjectNames:
            [
                "Liturg.SharedKernel",
                "Liturg.Modules.Audio.Domain",
                "Liturg.Modules.Subscriptions.Application",
                "Liturg.Modules.Liturgy.Application",
                "Liturg.Modules.Bible.Application"
            ],
            forbidEfCore: true,
            violations);

        AssertAllowedProjectReferences(
            "src/Modules/Audio/Liturg.Modules.Audio.Infrastructure/Liturg.Modules.Audio.Infrastructure.csproj",
            allowedProjectNames: ["Liturg.Modules.Audio.Application", "Liturg.Modules.Audio.Domain"],
            forbidEfCore: false,
            violations);

        AssertAllowedProjectReferences(
            "src/Modules/Audio/Liturg.Modules.Audio.Api/Liturg.Modules.Audio.Api.csproj",
            allowedProjectNames: ["Liturg.Modules.Audio.Application", "Liturg.Modules.Audio.Domain"],
            forbidEfCore: true,
            violations);

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    private static void AssertAllowedProjectReferences(
        string csprojRelativePath,
        string[] allowedProjectNames,
        bool forbidEfCore,
        List<string> violations)
    {
        var fullPath = Path.Combine(RepositoryRoot, csprojRelativePath);
        if (!File.Exists(fullPath))
        {
            violations.Add($"Arquivo de projeto ausente: {csprojRelativePath}");
            return;
        }

        var allowed = allowedProjectNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var document = XDocument.Load(fullPath);
        XNamespace msbuild = document.Root?.Name.Namespace ?? XNamespace.None;
        var projectName = Path.GetFileNameWithoutExtension(csprojRelativePath);

        foreach (var reference in document.Descendants(msbuild + "ProjectReference"))
        {
            var include = reference.Attribute("Include")?.Value ?? string.Empty;
            var referencedName = Path.GetFileNameWithoutExtension(include.Replace('\\', '/'));

            if (!allowed.Contains(referencedName))
            {
                violations.Add($"{projectName}: ProjectReference não permitida '{referencedName}'.");
            }
        }

        if (forbidEfCore)
        {
            foreach (var package in document.Descendants(msbuild + "PackageReference"))
            {
                var include = package.Attribute("Include")?.Value ?? string.Empty;
                if (include.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase)
                    || include.Equals("Microsoft.Data.SqlClient", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{projectName}: PackageReference de persistência proibida '{include}'.");
                }
            }
        }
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
