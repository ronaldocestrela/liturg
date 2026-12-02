namespace Liturg.Modules.Prayers.Infrastructure.Persistence;

/// <summary>
/// Marcador de schema do módulo Prayers (sem catálogo no banco).
/// </summary>
public sealed class PrayersSchemaVersion
{
  /// <summary>
  /// Identificador fixo (sempre 1).
  /// </summary>
  public int Id { get; set; }
}