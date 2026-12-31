using Liturg.Client.Shared.Abstractions;
using Liturg.Web.Client.Services;
using Microsoft.JSInterop;

namespace Liturg.Tests.Unit.Client;

/// <summary>
/// Testes unitários da supressão automática de anúncios (AdSense / AdMob) para assinantes ativos (ADR-0040).
/// </summary>
public sealed class AdSuppressionTests
{
  /// <summary>
  /// Garante que a implementação Web invoca <c>liturgAds.setSuppressed</c> no navegador ao ativar e desativar a supressão.
  /// </summary>
  [Fact]
  public async Task WebAdSuppressionService_invokes_js_interop_and_updates_state()
  {
    var js = new RecordingJsRuntime();
    var sut = new WebAdSuppressionService(js);

    await sut.SetAdsSuppressedAsync(true);
    Assert.True(sut.IsAdsSuppressed);
    Assert.Equal(("liturgAds.setSuppressed", true), js.Calls[0]);

    await sut.SetAdsSuppressedAsync(false);
    Assert.False(sut.IsAdsSuppressed);
    Assert.Equal(("liturgAds.setSuppressed", false), js.Calls[1]);
  }

  /// <summary>
  /// Garante que a implementação nula (Mobile atual / SSR) mantém o estado sem lançar exceções.
  /// </summary>
  [Fact]
  public async Task NullAdSuppressionService_tracks_state_without_side_effects()
  {
    var sut = new NullAdSuppressionService();

    Assert.False(sut.IsAdsSuppressed);
    await sut.SetAdsSuppressedAsync(true);
    Assert.True(sut.IsAdsSuppressed);
  }

  /// <summary>
  /// Garante que o bootstrap Web em <c>App.razor</c> e <c>cookie-notice.js</c> respeitam a chave <c>liturg.adsSuppressed</c>
  /// e não injetam <c>adsbygoogle.js</c> globalmente no carregamento inicial (ADR-0040 / ADR-0058).
  /// </summary>
  [Fact]
  public void Web_host_scripts_respect_ads_suppressed_flag_before_loading_adsense()
  {
    var repoRoot = FindRepoRoot();
    var appRazor = File.ReadAllText(Path.Combine(repoRoot, "src/Client/Liturg.Web/Components/App.razor"));
    var cookieNoticeJs = File.ReadAllText(Path.Combine(repoRoot, "src/Client/Liturg.Web/wwwroot/cookie-notice.js"));
    var mobileIndexHtml = File.ReadAllText(Path.Combine(repoRoot, "src/Client/Liturg.Mobile/wwwroot/index.html"));

    Assert.Contains("liturg.adsSuppressed", appRazor, StringComparison.Ordinal);
    Assert.Contains("window.liturgAds", appRazor, StringComparison.Ordinal);
    Assert.Contains("requestSlot:", appRazor, StringComparison.Ordinal);
    Assert.Contains("liturgAds.clearSlots", cookieNoticeJs, StringComparison.Ordinal);
    Assert.DoesNotContain("adsbygoogle", cookieNoticeJs, StringComparison.OrdinalIgnoreCase);
    Assert.DoesNotContain("adsbygoogle", mobileIndexHtml, StringComparison.OrdinalIgnoreCase);
  }

  private static string FindRepoRoot()
  {
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null)
    {
      if (File.Exists(Path.Combine(dir.FullName, "Liturg.slnx")))
      {
        return dir.FullName;
      }

      dir = dir.Parent;
    }

    throw new InvalidOperationException("Não foi possível localizar Liturg.slnx.");
  }

  private sealed class RecordingJsRuntime : IJSRuntime
  {
    public List<(string Identifier, bool Arg)> Calls { get; } = [];

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
      Calls.Add((identifier, args is { Length: > 0 } && args[0] is bool b && b));
      return ValueTask.FromResult(default(TValue)!);
    }

    public ValueTask<TValue> InvokeAsync<TValue>(
      string identifier,
      CancellationToken cancellationToken,
      object?[]? args)
    {
      Calls.Add((identifier, args is { Length: > 0 } && args[0] is bool b && b));
      return ValueTask.FromResult(default(TValue)!);
    }
  }
}
