using Liturg.SharedKernel;

namespace Liturg.Modules.Subscriptions.Application.Contracts;

/// <summary>
/// Contrato público inter-módulos para verificação de assinatura ativa no servidor (ADR-0034).
/// </summary>
public interface ISubscriptionAccessService
{
  /// <summary>
  /// Verifica se o usuário informado possui assinatura ativa que autoriza o uso de recursos exclusivos de assinantes.
  /// </summary>
  /// <param name="userId">Identificador único da conta do usuário no LITURG.</param>
  /// <param name="cancellationToken">Token de cancelamento da operação assíncrona.</param>
  /// <returns>Um <see cref="Result{T}"/> contendo o resumo de acesso (<see cref="SubscriptionAccessDto"/>) ou erro previsível.</returns>
  Task<Result<SubscriptionAccessDto>> HasActiveSubscriptionAsync(
    Guid userId,
    CancellationToken cancellationToken = default);
}

