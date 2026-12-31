using System.Text.RegularExpressions;
using Xunit;

namespace Liturg.Tests.Ui;

/// <summary>
/// Verifica regras visuais críticas da folha de estilos compartilhada do LITURG.
/// </summary>
public sealed class LiturgCssVisualRulesTests
{
  /// <summary>
  /// Garante que a barra de ações da tela de oração define layout flexível com espaçamento entre botões.
  /// </summary>
  [Fact]
  public void Prayer_detail_actions_define_layout_flex_com_espacamento()
  {
    var css = ReadLiturgCss();
    var match = Regex.Match(css, @"\.prayer-detail-actions\s*\{(?<body>[^}]*)\}", RegexOptions.Singleline);

    Assert.True(match.Success, "A regra .prayer-detail-actions deve existir em liturg.css.");
    var body = match.Groups["body"].Value;
    Assert.Contains("display: flex;", body, StringComparison.Ordinal);
    Assert.Contains("gap:", body, StringComparison.Ordinal);
  }

  /// <summary>
  /// Garante que o reset de botões não usa seletor com especificidade que sobrescreve botões primários.
  /// </summary>
  [Fact]
  public void Reset_de_botoes_usa_where_para_nao_sobrescrever_cores_de_botoes()
  {
    var css = ReadLiturgCss();

    Assert.Contains(":where(.liturg-theme-root) button", css, StringComparison.Ordinal);
    Assert.DoesNotContain("\n.liturg-theme-root button {", css, StringComparison.Ordinal);
  }

  /// <summary>
  /// Garante que botões primários usam o token semântico de contraste (--liturg-on-primary) para Pergaminho e Vigília.
  /// </summary>
  [Fact]
  public void Player_btn_primary_usa_token_on_primary()
  {
    var css = ReadLiturgCss();
    var match = Regex.Match(css, @"\.player-btn-primary\s*\{(?<body>[^}]*)\}", RegexOptions.Singleline);

    Assert.True(match.Success, "A regra .player-btn-primary deve existir em liturg.css.");
    Assert.Contains("color: var(--liturg-on-primary);", match.Groups["body"].Value, StringComparison.Ordinal);
  }

  /// <summary>
  /// Garante que o bloco de anúncio respeita margem vertical mínima de 24px (1.5rem), usa token de borda do tema e não usa position fixed.
  /// </summary>
  [Fact]
  public void Ad_slot_respeita_margem_segura_e_tema()
  {
    var css = ReadLiturgCss();
    var match = Regex.Match(css, @"\.liturg-ad-slot\s*\{(?<body>[^}]*)\}", RegexOptions.Singleline);

    Assert.True(match.Success, "A regra .liturg-ad-slot deve existir em liturg.css.");
    var body = match.Groups["body"].Value;
    Assert.Contains("margin-block: 1.5rem;", body, StringComparison.Ordinal);
    Assert.Contains("var(--liturg-border)", body, StringComparison.Ordinal);
    Assert.DoesNotContain("position: fixed", body, StringComparison.OrdinalIgnoreCase);
  }

  private static string ReadLiturgCss()
  {
    var directory = new DirectoryInfo(AppContext.BaseDirectory);

    while (directory is not null)
    {
      var candidate = Path.Combine(directory.FullName, "src", "Client", "Liturg.UI.Razor", "wwwroot", "liturg.css");
      if (File.Exists(candidate))
      {
        return File.ReadAllText(candidate);
      }

      if (File.Exists(Path.Combine(directory.FullName, "Liturg.slnx")))
      {
        return File.ReadAllText(candidate);
      }

      directory = directory.Parent;
    }

    throw new InvalidOperationException("Não foi possível localizar liturg.css.");
  }
}
