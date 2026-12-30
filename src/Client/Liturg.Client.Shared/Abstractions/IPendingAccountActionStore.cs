using Liturg.Client.Shared.Services;

namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Armazenamento de curto prazo para a ação devocional pendente durante o fluxo de autenticação.
/// </summary>
public interface IPendingAccountActionStore
{
  /// <summary>
  /// Carrega a ação pendente salva, se houver.
  /// </summary>
  Task<PendingAccountAction?> LoadAsync();

  /// <summary>
  /// Persiste a ação pendente atual.
  /// </summary>
  Task SaveAsync(PendingAccountAction action);

  /// <summary>
  /// Remove a ação pendente atual.
  /// </summary>
  Task ClearAsync();
}
