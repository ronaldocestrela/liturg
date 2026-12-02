namespace Liturg.Tests.Unit.Architecture;

/// <summary>
/// Garante que nenhum código de produção desativa validação TLS fora de DEBUG.
/// </summary>
public sealed class TlsValidationGuardTests
{
  private static readonly string RepositoryRoot = ClientUiBoundaryTestsAccessor.RepositoryRoot;

  [Fact]
  public void Src_nao_contem_bypass_de_certificado_fora_de_debug()
  {
    var srcRoot = Path.Combine(RepositoryRoot, "src");
    var csharpFiles = Directory.GetFiles(srcRoot, "*.cs", SearchOption.AllDirectories);
    var violations = new List<string>();

    foreach (var file in csharpFiles)
    {
      var content = File.ReadAllText(file);
      if (!content.Contains("ServerCertificateCustomValidationCallback", StringComparison.Ordinal))
      {
        continue;
      }

      if (IsAllowedDebugOnlyBypass(content))
      {
        continue;
      }

      violations.Add(file);
    }

    Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
  }

  private static bool IsAllowedDebugOnlyBypass(string content)
  {
    const string marker = "ServerCertificateCustomValidationCallback";
    var index = content.IndexOf(marker, StringComparison.Ordinal);
    if (index < 0)
    {
      return false;
    }

    var before = content[..index];
    return before.Contains("#if DEBUG", StringComparison.Ordinal);
  }
}

/// <summary>
/// Expõe a raiz do repositório para outros testes de arquitetura.
/// </summary>
internal static class ClientUiBoundaryTestsAccessor
{
  internal static string RepositoryRoot
  {
    get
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

      throw new InvalidOperationException("Não foi possível localizar Liturg.slnx.");
    }
  }
}