namespace Liturg.Modules.Rosary.Infrastructure.Persistence;

/// <summary>
/// Marcador de schema do módulo Rosary (sem dados de negócio nesta fase).
/// </summary>
public sealed class RosarySchemaVersion
{
  /// <summary>
  /// Identificador fixo (sempre 1).
  /// </summary>
  public int Id { get; set; }
}