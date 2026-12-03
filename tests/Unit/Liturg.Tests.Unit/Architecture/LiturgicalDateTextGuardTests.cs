namespace Liturg.Tests.Unit.Architecture;

/// <summary>
/// Garante que rótulos litúrgicos no cliente WASM não dependem de ICU.
/// </summary>
public sealed class LiturgicalDateTextGuardTests
{
  private static readonly string RepositoryRoot = ClientUiBoundaryTestsAccessor.RepositoryRoot;

  [Fact]
  public void LiturgicalDateText_nao_usa_culture_info()
  {
    var path = Path.Combine(
      RepositoryRoot,
      "src",
      "BuildingBlocks",
      "Liturg.SharedKernel",
      "LiturgicalDateText.cs");

    Assert.True(File.Exists(path));
    var content = File.ReadAllText(path);

    Assert.DoesNotContain("CultureInfo", content, StringComparison.Ordinal);
    Assert.DoesNotContain("GetCultureInfo", content, StringComparison.Ordinal);
    Assert.DoesNotContain("Globalization", content, StringComparison.Ordinal);
  }
}