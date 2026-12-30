using System.Reflection;
using System.Runtime.InteropServices;
using System.Xml.Linq;

namespace Liturg.Tests.Unit.Architecture;

/// <summary>
/// Garante que os clientes de interface não referenciam persistência nem camadas de infraestrutura dos módulos.
/// </summary>
public sealed class ClientUiBoundaryTests
{
    private static readonly string RepositoryRoot = FindRepositoryRoot();

    private static readonly string BuildConfiguration =
        typeof(ClientUiBoundaryTests).Assembly
            .GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration
        ??
#if DEBUG
        "Debug";
#else
        "Release";
#endif

    private static readonly (string Name, string CsprojRelativePath, string? AssemblyRelativePath)[] ClientProjects =
    [
        ("Liturg.Backoffice", "src/Client/Liturg.Backoffice/Liturg.Backoffice.csproj", $"src/Client/Liturg.Backoffice/bin/{BuildConfiguration}/net10.0/Liturg.Backoffice.dll"),
        ("Liturg.UI.Razor", "src/Client/Liturg.UI.Razor/Liturg.UI.Razor.csproj", $"src/Client/Liturg.UI.Razor/bin/{BuildConfiguration}/net10.0/Liturg.UI.Razor.dll"),
        ("Liturg.Client.Shared", "src/Client/Liturg.Client.Shared/Liturg.Client.Shared.csproj", $"src/Client/Liturg.Client.Shared/bin/{BuildConfiguration}/net10.0/Liturg.Client.Shared.dll"),
        ("Liturg.Client.Device", "src/Client/Liturg.Client.Device/Liturg.Client.Device.csproj", $"src/Client/Liturg.Client.Device/bin/{BuildConfiguration}/net10.0/Liturg.Client.Device.dll"),
        ("Liturg.Web", "src/Client/Liturg.Web/Liturg.Web.csproj", $"src/Client/Liturg.Web/bin/{BuildConfiguration}/net10.0/Liturg.Web.dll"),
        ("Liturg.Web.Client", "src/Client/Liturg.Web.Client/Liturg.Web.Client.csproj", $"src/Client/Liturg.Web.Client/bin/{BuildConfiguration}/net10.0/Liturg.Web.Client.dll"),
        ("Liturg.Mobile", "src/Client/Liturg.Mobile/Liturg.Mobile.csproj", $"src/Client/Liturg.Mobile/bin/{BuildConfiguration}/net10.0-android/Liturg.Mobile.dll"),
    ];

    /// <summary>
    /// Verifica referências de projeto e pacotes proibidos nos csproj dos clientes.
    /// </summary>
    [Fact]
    public void Client_csproj_must_not_reference_infrastructure_or_ef_core()
    {
        var violations = new List<string>();

        foreach (var client in ClientProjects)
        {
            var csprojPath = Path.Combine(RepositoryRoot, client.CsprojRelativePath);
            Assert.True(File.Exists(csprojPath), $"Csproj ausente: {csprojPath}");

            var document = XDocument.Load(csprojPath);
            XNamespace msbuild = document.Root?.Name.Namespace ?? XNamespace.None;

            foreach (var reference in document.Descendants(msbuild + "ProjectReference"))
            {
                var include = reference.Attribute("Include")?.Value ?? string.Empty;
                if (include.Contains("Infrastructure", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{client.Name}: ProjectReference proibida '{include}'.");
                }
            }

            foreach (var package in document.Descendants(msbuild + "PackageReference"))
            {
                var include = package.Attribute("Include")?.Value ?? string.Empty;
                if (IsForbiddenPackage(include))
                {
                    violations.Add($"{client.Name}: PackageReference proibida '{include}'.");
                }
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    /// <summary>
    /// Verifica referências de assembly compiladas nos três clientes de interface.
    /// </summary>
    [Fact]
    public void Client_assemblies_must_not_reference_infrastructure_or_ef_core()
    {
        var violations = new List<string>();

        foreach (var client in ClientProjects)
        {
            if (client.AssemblyRelativePath is null)
            {
                continue;
            }

            var assemblyPath = Path.Combine(RepositoryRoot, client.AssemblyRelativePath);
            Assert.True(File.Exists(assemblyPath), $"Assembly ausente (execute dotnet build antes): {assemblyPath}");

            violations.AddRange(GetAssemblyReferenceViolations(client.Name, assemblyPath));
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    /// <summary>
    /// Garante que o Backoffice web permanece desacoplado do aplicativo devocional público (Liturg.Web, Liturg.UI.Razor, Liturg.Mobile).
    /// </summary>
    [Fact]
    public void Backoffice_client_must_not_reference_public_devotional_clients()
    {
        var csprojPath = Path.Combine(RepositoryRoot, "src/Client/Liturg.Backoffice/Liturg.Backoffice.csproj");
        Assert.True(File.Exists(csprojPath), $"Csproj ausente: {csprojPath}");

        var document = XDocument.Load(csprojPath);
        XNamespace msbuild = document.Root?.Name.Namespace ?? XNamespace.None;
        string[] forbiddenClients =
        [
            "Liturg.Web",
            "Liturg.Web.Client",
            "Liturg.UI.Razor",
            "Liturg.Client.Shared",
            "Liturg.Client.Device",
            "Liturg.Mobile"
        ];

        var violations = new List<string>();
        foreach (var reference in document.Descendants(msbuild + "ProjectReference"))
        {
            var include = reference.Attribute("Include")?.Value ?? string.Empty;
            if (forbiddenClients.Any(f => include.Contains(f, StringComparison.OrdinalIgnoreCase)))
            {
                violations.Add($"Liturg.Backoffice não pode referenciar cliente devocional '{include}'.");
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    /// <summary>
    /// Garante que nenhum projeto cliente referencia <c>Liturg.Modules.Audio.Infrastructure</c> (ADR-0055).
    /// </summary>
    [Fact]
    public void Client_projects_must_not_reference_audio_infrastructure()
    {
        var violations = new List<string>();

        foreach (var client in ClientProjects)
        {
            var csprojPath = Path.Combine(RepositoryRoot, client.CsprojRelativePath);
            Assert.True(File.Exists(csprojPath), $"Csproj ausente: {csprojPath}");

            var document = XDocument.Load(csprojPath);
            XNamespace msbuild = document.Root?.Name.Namespace ?? XNamespace.None;

            foreach (var reference in document.Descendants(msbuild + "ProjectReference"))
            {
                var include = reference.Attribute("Include")?.Value ?? string.Empty;
                if (include.Contains("Liturg.Modules.Audio.Infrastructure", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{client.Name}: referência proibida a '{include}'.");
                }
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    private static IEnumerable<string> GetAssemblyReferenceViolations(string projectName, string assemblyPath)
    {
        var runtimeAssemblies = Directory.GetFiles(RuntimeEnvironment.GetRuntimeDirectory(), "*.dll");
        var resolver = new PathAssemblyResolver(runtimeAssemblies);
        using var context = new MetadataLoadContext(resolver);

        var assembly = context.LoadFromAssemblyPath(Path.GetFullPath(assemblyPath));
        var referencedNames = assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty);

        foreach (var name in referencedNames)
        {
            if (name.EndsWith(".Infrastructure", StringComparison.OrdinalIgnoreCase) || IsForbiddenPackage(name))
            {
                yield return $"{projectName}: referência de assembly proibida '{name}'.";
            }
        }
    }

    private static bool IsForbiddenPackage(string name) =>
        name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase)
        || name.Equals("Microsoft.Data.SqlClient", StringComparison.OrdinalIgnoreCase)
        || name.Equals("Stripe.net", StringComparison.OrdinalIgnoreCase)
        || name.Equals("Stripe", StringComparison.OrdinalIgnoreCase);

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