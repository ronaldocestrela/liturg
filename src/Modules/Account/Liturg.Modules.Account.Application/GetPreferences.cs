using Liturg.Modules.Account.Domain;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Lê preferências da conta.
/// </summary>
public sealed class GetPreferences(IAccountRepository repository)
{
  /// <summary>
  /// Obtém documento atual.
  /// </summary>
  public Task<PreferenceSnapshot> ExecuteAsync(Guid userId, CancellationToken cancellationToken) =>
    repository.GetPreferencesAsync(userId, cancellationToken);
}