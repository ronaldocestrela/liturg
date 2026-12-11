using Liturg.Modules.Account.Application;
using Liturg.Modules.Backoffice.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Backoffice.Application;

/// <summary>
/// Caso de uso que retorna o perfil atualizado do operador administrativo autenticado (ADR-0042).
/// </summary>
public sealed class GetCurrentBackofficeOperator(IBackofficeIdentityService identityService)
{
  /// <summary>
  /// Consulta o operador atual garantindo que permaneça ativo e com papel administrativo válido.
  /// </summary>
  /// <param name="userId">Identificador extraído do JWT administrativo.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com o perfil do operador ou erro de acesso.</returns>
  public async Task<Result<BackofficeOperatorProfile>> ExecuteAsync(
    Guid userId,
    CancellationToken cancellationToken)
  {
    var lookup = await identityService.FindOperatorByIdAsync(userId, cancellationToken);
    if (lookup.IsFailure)
    {
      return Result.Failure<BackofficeOperatorProfile>(lookup.Error);
    }

    var op = lookup.Value;
    if (op.IsSuspended)
    {
      return Result.Failure<BackofficeOperatorProfile>(BackofficeErrors.OperatorSuspended);
    }

    if (!op.IsAdministrativeRole)
    {
      return Result.Failure<BackofficeOperatorProfile>(BackofficeErrors.InsufficientRole);
    }

    return Result.Success(new BackofficeOperatorProfile(op.UserId, op.Email, op.DisplayName, op.Role));
  }
}
