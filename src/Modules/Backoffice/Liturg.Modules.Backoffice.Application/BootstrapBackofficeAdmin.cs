using System.Text.Json;
using Liturg.Modules.Account.Application;
using Liturg.Modules.Backoffice.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Backoffice.Application;

/// <summary>
/// Caso de uso de bootstrap seguro e idempotente do primeiro administrador do Backoffice via configuração externa (ADR-0042).
/// </summary>
public sealed class BootstrapBackofficeAdmin(
  IBackofficeIdentityService identityService,
  IAdminAuditLogRepository auditLogRepository,
  TimeProvider? timeProvider = null)
{
  private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

  /// <summary>
  /// Executa o provisionamento ou promoção do administrador inicial quando configurado, registrando auditoria imutável.
  /// </summary>
  /// <param name="email">E-mail configurado via variável de ambiente (vazio = no-op).</param>
  /// <param name="password">Senha inicial obrigatória apenas se a conta não existir.</param>
  /// <param name="displayName">Nome de exibição opcional.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com o desfecho do bootstrap.</returns>
  public async Task<Result<BootstrapAdminResult>> ExecuteAsync(
    string? email,
    string? password,
    string? displayName,
    CancellationToken cancellationToken)
  {
    var result = await identityService.EnsureBootstrapAdminAsync(email, password, displayName, cancellationToken);
    if (result.IsFailure)
    {
      return result;
    }

    var outcome = result.Value.Outcome;
    var op = result.Value.Operator;

    if (op is not null && outcome is BootstrapAdminOutcome.Created or BootstrapAdminOutcome.Promoted)
    {
      var action = outcome == BootstrapAdminOutcome.Created
        ? "admin.bootstrap.created"
        : "admin.bootstrap.promoted";

      var reason = outcome == BootstrapAdminOutcome.Created
        ? "Bootstrap inicial criou a primeira conta administradora via configuração de ambiente."
        : "Bootstrap inicial promoveu conta existente ao papel Admin via configuração de ambiente.";

      var auditEntry = AdminAuditLog.Create(
        _timeProvider.GetUtcNow(),
        Guid.Empty,
        "system",
        action,
        "User",
        op.UserId.ToString(),
        reason,
        JsonSerializer.Serialize(new { email = op.Email, outcome = outcome.ToString() }));

      if (auditEntry.IsSuccess)
      {
        await auditLogRepository.AddAsync(auditEntry.Value, cancellationToken);
      }
    }

    return result;
  }
}
