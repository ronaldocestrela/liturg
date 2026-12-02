using Liturg.Modules.Rosary.Domain;

namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Persistência do progresso do terço no dispositivo.
/// </summary>
public interface IRosaryProgressStore
{
  /// <summary>
  /// Carrega progresso salvo ou inicia no começo.
  /// </summary>
  Task<RosaryProgress> LoadAsync(RosaryKind kind, MysterySetId mysterySet);

  /// <summary>
  /// Grava progresso atual.
  /// </summary>
  Task SaveAsync(RosaryProgress progress);

  /// <summary>
  /// Remove progresso (reiniciar).
  /// </summary>
  Task ClearAsync(RosaryKind kind);
}