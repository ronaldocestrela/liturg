namespace Liturg.SharedKernel;

/// <summary>
/// Cor do tempo litúrgico usada no selo de 10px da interface.
/// </summary>
public sealed class LiturgicalColor : IEquatable<LiturgicalColor>
{
  private LiturgicalColor(string displayName, string badgeHex)
  {
    DisplayName = displayName;
    BadgeHex = badgeHex;
  }

  /// <summary>
  /// Tempo ordinário e demais casos não mapeados explicitamente.
  /// </summary>
  public static LiturgicalColor Verde { get; } = new("Verde", "#2A6647");

  /// <summary>
  /// Advento, Quaresma e textos com roxo ou violeta.
  /// </summary>
  public static LiturgicalColor Roxo { get; } = new("Roxo", "#5D347A");

  /// <summary>
  /// Natal, Páscoa, branco ou dourado na fonte ao vivo.
  /// </summary>
  public static LiturgicalColor Branco { get; } = new("Branco", "#C59B38");

  /// <summary>
  /// Paixão, Pentecostes e festas com vermelho.
  /// </summary>
  public static LiturgicalColor Vermelho { get; } = new("Vermelho", "#9F1D2C");

  /// <summary>
  /// Gaudete e Laetare.
  /// </summary>
  public static LiturgicalColor Rosa { get; } = new("Rosa", "#B55D77");

  /// <summary>
  /// Nome estável exibido ao usuário.
  /// </summary>
  public string DisplayName { get; }

  /// <summary>
  /// Cor hexadecimal do ponto de 10px conforme <c>agents.md</c>.
  /// </summary>
  public string BadgeHex { get; }

  /// <summary>
  /// Normaliza o texto bruto da API pública na mesma ordem do protótipo Android.
  /// </summary>
  /// <param name="raw">Texto retornado pelo campo de cor da API ou vazio.</param>
  public static LiturgicalColor FromRaw(string? raw)
  {
    var normalized = raw?.Trim().ToLowerInvariant() ?? string.Empty;

    if (normalized.Contains("roxo", StringComparison.Ordinal) ||
        normalized.Contains("violeta", StringComparison.Ordinal))
    {
      return Roxo;
    }

    if (normalized.Contains("branco", StringComparison.Ordinal) ||
        normalized.Contains("dourado", StringComparison.Ordinal))
    {
      return Branco;
    }

    if (normalized.Contains("vermelho", StringComparison.Ordinal))
    {
      return Vermelho;
    }

    if (normalized.Contains("rosa", StringComparison.Ordinal))
    {
      return Rosa;
    }

    return Verde;
  }

  /// <inheritdoc />
  public bool Equals(LiturgicalColor? other) =>
    other is not null && BadgeHex == other.BadgeHex && DisplayName == other.DisplayName;

  /// <inheritdoc />
  public override bool Equals(object? obj) => Equals(obj as LiturgicalColor);

  /// <inheritdoc />
  public override int GetHashCode() => HashCode.Combine(DisplayName, BadgeHex);
}