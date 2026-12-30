namespace Liturg.SharedKernel.Bible;

/// <summary>
/// Testamento bíblico ao qual pertence um livro canônico.
/// </summary>
public enum Testament
{
  /// <summary>
  /// Antigo Testamento (46 livros, incluindo os 7 deuterocanônicos).
  /// </summary>
  OldTestament = 1,

  /// <summary>
  /// Novo Testamento (27 livros).
  /// </summary>
  NewTestament = 2
}

/// <summary>
/// Extensões de apresentação canônica para <see cref="Testament"/>.
/// </summary>
public static class TestamentExtensions
{
  /// <summary>
  /// Retorna o rótulo em Português do Brasil para o testamento informado.
  /// </summary>
  /// <param name="testament">Testamento bíblico.</param>
  /// <returns><c>"Antigo Testamento"</c> ou <c>"Novo Testamento"</c>.</returns>
  public static string ToPortugueseLabel(this Testament testament) => testament switch
  {
    Testament.OldTestament => "Antigo Testamento",
    Testament.NewTestament => "Novo Testamento",
    _ => throw new ArgumentOutOfRangeException(nameof(testament), testament, "Testamento desconhecido.")
  };
}
