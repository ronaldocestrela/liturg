using Liturg.Modules.Account.Domain;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Lê histórico de conclusões.
/// </summary>
public sealed class GetCompletions(IAccountRepository repository)
{
  /// <summary>
  /// Obtém log atual.
  /// </summary>
  public Task<RosaryCompletionLog> ExecuteAsync(Guid userId, CancellationToken cancellationToken) =>
    repository.GetCompletionLogAsync(userId, cancellationToken);
}