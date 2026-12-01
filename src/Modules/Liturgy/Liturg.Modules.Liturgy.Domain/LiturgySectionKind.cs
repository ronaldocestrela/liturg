namespace Liturg.Modules.Liturgy.Domain;

/// <summary>
/// Seção navegável da tela de liturgia (equivalente às abas do protótipo).
/// </summary>
public enum LiturgySectionKind
{
  /// <summary>
  /// Primeira leitura.
  /// </summary>
  FirstReading,

  /// <summary>
  /// Salmo responsorial.
  /// </summary>
  Psalm,

  /// <summary>
  /// Segunda leitura (quando existir).
  /// </summary>
  SecondReading,

  /// <summary>
  /// Evangelho.
  /// </summary>
  Gospel,

  /// <summary>
  /// Orações da Missa.
  /// </summary>
  Prayers
}