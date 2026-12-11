using Liturg.Modules.Backoffice.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Backoffice.Application;

/// <summary>
/// Executor padronizado para ações administrativas mutáveis que exige motivo válido e persiste auditoria imutável (ADR-0042).
/// </summary>
public sealed class AuditedAdminActionExecutor(
  IAdminAuditLogRepository auditLogRepository,
  TimeProvider? timeProvider = null)
{
  private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

  /// <summary>
  /// Valida previamente o registro de auditoria (incluindo motivo obrigatório), executa a ação mutável e persiste o log em caso de sucesso.
  /// </summary>
  /// <typeparam name="T">Tipo de retorno da ação administrativa.</typeparam>
  /// <param name="audit">Contexto de auditoria da operação.</param>
  /// <param name="action">Delegado assíncrono que executa a mutação de negócio.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> retornado pela ação ou falha de validação da auditoria.</returns>
  public async Task<Result<T>> ExecuteAsync<T>(
    AdminAuditContext audit,
    Func<CancellationToken, Task<Result<T>>> action,
    CancellationToken cancellationToken)
  {
    ArgumentNullException.ThrowIfNull(audit);
    ArgumentNullException.ThrowIfNull(action);

    var entryResult = AdminAuditLog.Create(
      _timeProvider.GetUtcNow(),
      audit.ActorUserId,
      audit.ActorEmail,
      audit.Action,
      audit.TargetType,
      audit.TargetId,
      audit.Reason,
      audit.MetadataJson,
      audit.IpAddress);

    if (entryResult.IsFailure)
    {
      return Result.Failure<T>(entryResult.Error);
    }

    var actionResult = await action(cancellationToken);
    if (actionResult.IsFailure)
    {
      return actionResult;
    }

    await auditLogRepository.AddAsync(entryResult.Value, cancellationToken);
    return actionResult;
  }
}
