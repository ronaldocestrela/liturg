namespace Liturg.Modules.Bible.Domain;

/// <summary>
/// Metadados estruturais e constantes de fronteira do módulo de Leitura Bíblica (ADR-0052).
/// </summary>
public static class BibleModule
{
  /// <summary>
  /// Nome do schema dedicado no SQL Server para persistência exclusiva do módulo <c>Bible</c>.
  /// </summary>
  public const string SchemaName = "bible";

  /// <summary>
  /// Quantidade oficial de livros da Bíblia Católica Apostólica Romana (46 AT + 27 NT).
  /// </summary>
  public const int ExpectedBookCount = 73;

  /// <summary>
  /// Quantidade total de capítulos no corpus canônico da Bíblia Católica.
  /// </summary>
  public const int ExpectedChapterCount = 1301;

  /// <summary>
  /// Quantidade total de versículos no corpus canônico da Bíblia Católica.
  /// </summary>
  public const int ExpectedVerseCount = 34746;

  /// <summary>
  /// Duração padrão em dias do Desafio de Leitura da Bíblia em 1 Ano.
  /// </summary>
  public const int DefaultPlanDays = 365;
}
