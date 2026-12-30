namespace Liturg.Modules.Assistant.Domain.Knowledge;

/// <summary>
/// Origem doutrinária oficial de um trecho da base de conhecimento do assistente (ADR-0032).
/// </summary>
public enum KnowledgeSourceType
{
  /// <summary>
  /// Catecismo da Igreja Católica (CIC §§ 1–2865).
  /// </summary>
  Catechism = 1,

  /// <summary>
  /// Bíblia Católica Apostólica Romana (73 livros, incluindo deuterocanônicos).
  /// </summary>
  Bible = 2
}

/// <summary>
/// Extensões de serialização canônica para os metadados de origem da base de conhecimento.
/// </summary>
public static class KnowledgeSourceTypeExtensions
{
  /// <summary>
  /// Código textual canônico do Catecismo da Igreja Católica conforme ADR-0033.
  /// </summary>
  public const string CatechismCode = "CIC";

  /// <summary>
  /// Código textual canônico da Bíblia Católica conforme ADR-0033.
  /// </summary>
  public const string BibleCode = "Biblia";

  /// <summary>
  /// Converte o tipo de origem para seu código canônico persistido no banco de dados.
  /// </summary>
  /// <param name="sourceType">Tipo de origem doutrinária.</param>
  /// <returns><c>"CIC"</c> ou <c>"Biblia"</c>.</returns>
  public static string ToCanonicalCode(this KnowledgeSourceType sourceType) => sourceType switch
  {
    KnowledgeSourceType.Catechism => CatechismCode,
    KnowledgeSourceType.Bible => BibleCode,
    _ => throw new ArgumentOutOfRangeException(nameof(sourceType), sourceType, "Tipo de origem desconhecido.")
  };

  /// <summary>
  /// Converte o código persistido no banco para <see cref="KnowledgeSourceType"/>.
  /// </summary>
  /// <param name="code">Código textual (<c>"CIC"</c> ou <c>"Biblia"</c>).</param>
  /// <returns>Valor correspondente de <see cref="KnowledgeSourceType"/>.</returns>
  public static KnowledgeSourceType FromCanonicalCode(string code) => code switch
  {
    CatechismCode => KnowledgeSourceType.Catechism,
    BibleCode => KnowledgeSourceType.Bible,
    _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Código de origem desconhecido.")
  };
}
