using Liturg.Modules.Account.Domain;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Lê o histórico append-only de atividades devocionais sincronizadas da conta.
/// </summary>
public sealed class GetDevotionalActivities(IAccountRepository repository)
{
  /// <summary>
  /// Obtém o log atual de atividades devocionais do usuário.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Log versionado de atividades devocionais.</returns>
  public Task<DevotionalActivityLog> ExecuteAsync(Guid userId, CancellationToken cancellationToken) =>
    repository.GetActivityLogAsync(userId, cancellationToken);
}
