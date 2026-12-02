using AngleSharp.Dom;
using Bunit;
using Liturg.UI.Razor.Components;
using Xunit;

namespace Liturg.Tests.Ui;

/// <summary>
/// Formulário de conta nos ajustes.
/// </summary>
public sealed class AccountSettingsSectionTests
{
  /// <summary>
  /// Exibe e-mail autenticado.
  /// </summary>
  [Fact]
  public void Exibe_perfil_quando_autenticado()
  {
    using var ctx = new BunitContext();
    var cut = ctx.Render<AccountSettingsSection>(parameters => parameters
      .Add(p => p.IsAuthenticated, true)
      .Add(p => p.Email, "devota@liturg.test")
      .Add(p => p.DisplayName, "Devota"));

    Assert.Contains("Devota", cut.Markup);
    Assert.Contains("devota@liturg.test", cut.Markup);
  }
}