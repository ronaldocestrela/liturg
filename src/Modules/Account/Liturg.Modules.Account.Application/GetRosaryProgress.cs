using Liturg.Modules.Account.Domain;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Lê progresso de um terço na conta.
/// </summary>
public sealed class GetRosaryProgress(IAccountRepository repository)
{
  /// <summary>
  /// Obtém registro atual.
  /// </summary>
  public Task<RosaryProgressSnapshot> ExecuteAsync(
    Guid userId,
    string rosaryKind,
    string mysterySet,
    CancellationToken cancellationToken) =>
    repository.GetRosaryProgressAsync(
      userId,
      rosaryKind.Trim().ToUpperInvariant(),
      mysterySet.Trim().ToUpperInvariant(),
      cancellationToken);
}