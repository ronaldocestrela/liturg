using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Subscriptions;

/// <summary>
/// Testa invariantes de domínio do agregado <see cref="BillingCustomer"/> e dos Value Objects de gateway de pagamento.
/// </summary>
public sealed class BillingCustomerAndValueObjectsTests
{
  private static readonly DateTimeOffset BaseNow = new(2026, 12, 10, 14, 0, 0, TimeSpan.Zero);

  [Fact]
  public void ExternalCustomerId_validates_required_trimmed_and_max_length()
  {
    var valid = ExternalCustomerId.Create("  cus_AbC123  ");
    Assert.True(valid.IsSuccess);
    Assert.Equal("cus_AbC123", valid.Value.Value);
    Assert.Equal("cus_AbC123", valid.Value.ToString());

    Assert.True(ExternalCustomerId.Create(null).IsFailure);
    Assert.True(ExternalCustomerId.Create("").IsFailure);
    Assert.True(ExternalCustomerId.Create("   ").IsFailure);

    var tooLong = ExternalCustomerId.Create(new string('c', ExternalCustomerId.MaxLength + 1));
    Assert.True(tooLong.IsFailure);
    Assert.Equal(SubscriptionErrors.InvalidExternalCustomerId.Code, tooLong.Error.Code);
    Assert.Equal(ErrorType.Validation, tooLong.Error.ErrorType);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("/relativo")]
  [InlineData("http://checkout.stripe.com/c/pay/cs_123")]
  [InlineData("javascript:alert(1)")]
  public void CheckoutSessionUrl_rejects_invalid_or_non_https_urls(string? raw)
  {
    var result = CheckoutSessionUrl.Create(raw);
    Assert.True(result.IsFailure);
    Assert.Equal(SubscriptionErrors.InvalidCheckoutSessionUrl.Code, result.Error.Code);
  }

  [Fact]
  public void CheckoutSessionUrl_accepts_valid_https_url_and_trims()
  {
    var result = CheckoutSessionUrl.Create("  https://checkout.stripe.com/c/pay/cs_test_123  ");
    Assert.True(result.IsSuccess);
    Assert.Equal("https://checkout.stripe.com/c/pay/cs_test_123", result.Value.Value);

    var tooLong = CheckoutSessionUrl.Create("https://checkout.stripe.com/" + new string('a', CheckoutSessionUrl.MaxLength));
    Assert.True(tooLong.IsFailure);
    Assert.Equal(SubscriptionErrors.InvalidCheckoutSessionUrl.Code, tooLong.Error.Code);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("/conta")]
  [InlineData("http://billing.stripe.com/p/session/bps_123")]
  [InlineData("ftp://billing.stripe.com/p/session/bps_123")]
  public void BillingPortalUrl_rejects_invalid_or_non_https_urls(string? raw)
  {
    var result = BillingPortalUrl.Create(raw);
    Assert.True(result.IsFailure);
    Assert.Equal(SubscriptionErrors.InvalidBillingPortalUrl.Code, result.Error.Code);
  }

  [Fact]
  public void BillingPortalUrl_accepts_valid_https_url_and_trims()
  {
    var result = BillingPortalUrl.Create("  https://billing.stripe.com/p/session/bps_test_123  ");
    Assert.True(result.IsSuccess);
    Assert.Equal("https://billing.stripe.com/p/session/bps_test_123", result.Value.Value);

    var tooLong = BillingPortalUrl.Create("https://billing.stripe.com/" + new string('b', BillingPortalUrl.MaxLength));
    Assert.True(tooLong.IsFailure);
    Assert.Equal(SubscriptionErrors.InvalidBillingPortalUrl.Code, tooLong.Error.Code);
  }

  [Fact]
  public void SubscriptionPlanOption_validates_invariants_and_normalizes_currency()
  {
    var planCode = PlanCode.Create("liturg_anual").Value;

    var valid = SubscriptionPlanOption.Create(
      planCode,
      "  Plano Anual  ",
      SubscriptionBillingInterval.Year,
      14900,
      " brl ",
      7,
      isHighlighted: true);

    Assert.True(valid.IsSuccess);
    Assert.Equal(planCode, valid.Value.PlanCode);
    Assert.Equal("Plano Anual", valid.Value.DisplayName);
    Assert.Equal(SubscriptionBillingInterval.Year, valid.Value.BillingInterval);
    Assert.Equal(14900, valid.Value.AmountCents);
    Assert.Equal("BRL", valid.Value.Currency);
    Assert.Equal(7, valid.Value.TrialDays);
    Assert.True(valid.Value.IsHighlighted);

    Assert.True(SubscriptionPlanOption.Create(planCode, " ", SubscriptionBillingInterval.Month, 1490, "BRL", 0, false).IsFailure);
    Assert.True(SubscriptionPlanOption.Create(planCode, "Mensal", (SubscriptionBillingInterval)99, 1490, "BRL", 0, false).IsFailure);
    Assert.True(SubscriptionPlanOption.Create(planCode, "Mensal", SubscriptionBillingInterval.Month, 0, "BRL", 0, false).IsFailure);
    Assert.True(SubscriptionPlanOption.Create(planCode, "Mensal", SubscriptionBillingInterval.Month, -100, "BRL", 0, false).IsFailure);
    Assert.True(SubscriptionPlanOption.Create(planCode, "Mensal", SubscriptionBillingInterval.Month, 1490, "BR", 0, false).IsFailure);
    Assert.True(SubscriptionPlanOption.Create(planCode, "Mensal", SubscriptionBillingInterval.Month, 1490, "BRL", -1, false).IsFailure);
  }

  [Fact]
  public void BillingCustomer_create_validates_invariants_and_updates_external_id()
  {
    var userId = Guid.NewGuid();
    var externalId = ExternalCustomerId.Create("cus_001").Value;
    var localNow = new DateTimeOffset(2026, 12, 10, 11, 0, 0, TimeSpan.FromHours(-3));

    var created = BillingCustomer.Create(userId, SubscriptionProvider.Stripe, externalId, localNow);
    Assert.True(created.IsSuccess);
    Assert.NotEqual(Guid.Empty, created.Value.Id);
    Assert.Equal(userId, created.Value.UserId);
    Assert.Equal(SubscriptionProvider.Stripe, created.Value.Provider);
    Assert.Equal(externalId, created.Value.ExternalCustomerId);
    Assert.Equal(TimeSpan.Zero, created.Value.CreatedAtUtc.Offset);
    Assert.Equal(BaseNow, created.Value.CreatedAtUtc);
    Assert.Equal(BaseNow, created.Value.UpdatedAtUtc);

    var updatedId = ExternalCustomerId.Create("cus_002").Value;
    var updatedAt = BaseNow.AddMinutes(15);
    created.Value.UpdateExternalCustomerId(updatedId, updatedAt);
    Assert.Equal(updatedId, created.Value.ExternalCustomerId);
    Assert.Equal(updatedAt, created.Value.UpdatedAtUtc);
  }

  [Fact]
  public void BillingCustomer_create_rejects_empty_user_or_invalid_provider()
  {
    var externalId = ExternalCustomerId.Create("cus_001").Value;

    var emptyUser = BillingCustomer.Create(Guid.Empty, SubscriptionProvider.Stripe, externalId, BaseNow);
    Assert.True(emptyUser.IsFailure);
    Assert.Equal(SubscriptionErrors.InvalidUserId.Code, emptyUser.Error.Code);

    var invalidProvider = BillingCustomer.Create(Guid.NewGuid(), (SubscriptionProvider)999, externalId, BaseNow);
    Assert.True(invalidProvider.IsFailure);
    Assert.Equal(SubscriptionErrors.InvalidProvider.Code, invalidProvider.Error.Code);
  }
}
