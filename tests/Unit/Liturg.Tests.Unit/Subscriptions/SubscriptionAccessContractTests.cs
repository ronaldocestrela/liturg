using Liturg.Modules.Subscriptions.Application.Contracts;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Subscriptions;

/// <summary>
/// Valida a assinatura e os valores do contrato público de verificação de assinaturas (ADR-0034).
/// </summary>
public sealed class SubscriptionAccessContractTests
{
  /// <summary>
  /// Garante que o contrato ISubscriptionAccessService expõe HasActiveSubscriptionAsync retornando Result&lt;SubscriptionAccessDto&gt;.
  /// </summary>
  [Fact]
  public void ISubscriptionAccessService_exposes_expected_result_contract()
  {
    var method = typeof(ISubscriptionAccessService).GetMethod(nameof(ISubscriptionAccessService.HasActiveSubscriptionAsync));

    Assert.NotNull(method);
    Assert.Equal(typeof(Task<Result<SubscriptionAccessDto>>), method!.ReturnType);

    var parameters = method.GetParameters();
    Assert.Equal(2, parameters.Length);
    Assert.Equal(typeof(Guid), parameters[0].ParameterType);
    Assert.Equal(typeof(CancellationToken), parameters[1].ParameterType);
  }

  /// <summary>
  /// Garante que SubscriptionAccessDto preserva os metadados de acesso de forma imutável.
  /// </summary>
  [Fact]
  public void SubscriptionAccessDto_preserves_entitlement_fields()
  {
    var periodEnd = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
    var dto = new SubscriptionAccessDto(true, "liturg_mensal", periodEnd);

    Assert.True(dto.HasActiveAccess);
    Assert.Equal("liturg_mensal", dto.PlanCode);
    Assert.Equal(periodEnd, dto.CurrentPeriodEndUtc);
  }
}

