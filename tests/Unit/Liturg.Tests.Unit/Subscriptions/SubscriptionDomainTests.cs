using Liturg.Modules.Subscriptions.Domain;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Subscriptions;

/// <summary>
/// Testa invariantes de domínio, Value Objects e máquina de estados do agregado <see cref="Subscription"/>.
/// </summary>
public sealed class SubscriptionDomainTests
{
  private static readonly DateTimeOffset BaseNow = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

  [Theory]
  [InlineData("stripe", SubscriptionProvider.Stripe)]
  [InlineData("Stripe", SubscriptionProvider.Stripe)]
  [InlineData("google-play", SubscriptionProvider.GooglePlay)]
  [InlineData("googleplay", SubscriptionProvider.GooglePlay)]
  [InlineData("apple-app-store", SubscriptionProvider.AppleAppStore)]
  [InlineData("apple", SubscriptionProvider.AppleAppStore)]
  public void Provider_parser_recognizes_supported_providers(string raw, SubscriptionProvider expected)
  {
    var result = SubscriptionProviderParser.Parse(raw);
    Assert.True(result.IsSuccess);
    Assert.Equal(expected, result.Value);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("paypal")]
  public void Provider_parser_rejects_unknown_or_empty_values(string? raw)
  {
    var result = SubscriptionProviderParser.Parse(raw);
    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
  }

  [Fact]
  public void Value_objects_validate_required_and_trimmed_values()
  {
    Assert.True(PlanCode.Create("  liturg_mensal  ").IsSuccess);
    Assert.Equal("liturg_mensal", PlanCode.Create("  liturg_mensal  ").Value.Value);
    Assert.True(PlanCode.Create("").IsFailure);
    Assert.True(PlanCode.Create(new string('a', PlanCode.MaxLength + 1)).IsFailure);

    Assert.True(ExternalSubscriptionId.Create("sub_123").IsSuccess);
    Assert.True(ExternalSubscriptionId.Create(" ").IsFailure);
    Assert.True(ExternalSubscriptionId.Create(new string('x', ExternalSubscriptionId.MaxLength + 1)).IsFailure);

    Assert.True(ReceiptToken.Create("tok_abc").IsSuccess);
    Assert.True(ReceiptToken.Create(null).IsFailure);

    Assert.True(SubscriptionPeriod.Create(default).IsFailure);
    Assert.True(SubscriptionPeriod.Create(BaseNow.AddDays(30)).IsSuccess);
  }

  [Fact]
  public void HasActiveAccessAt_follows_ADR_0034_state_rules()
  {
    var active = CreateSample(SubscriptionStatus.Active, BaseNow.AddDays(10));
    Assert.True(active.HasActiveAccessAt(BaseNow));
    Assert.False(active.HasActiveAccessAt(BaseNow.AddDays(10)));

    var grace = CreateSample(SubscriptionStatus.GracePeriod, BaseNow.AddDays(3));
    Assert.True(grace.HasActiveAccessAt(BaseNow));
    Assert.False(grace.HasActiveAccessAt(BaseNow.AddDays(4)));

    var canceledValid = CreateSample(SubscriptionStatus.Canceled, BaseNow.AddDays(5));
    Assert.True(canceledValid.HasActiveAccessAt(BaseNow));
    Assert.False(canceledValid.HasActiveAccessAt(BaseNow.AddDays(5)));

    var expired = CreateSample(SubscriptionStatus.Expired, BaseNow.AddDays(5));
    Assert.False(expired.HasActiveAccessAt(BaseNow));

    var revoked = CreateSample(SubscriptionStatus.Revoked, BaseNow.AddDays(5));
    Assert.False(revoked.HasActiveAccessAt(BaseNow));
  }

  [Fact]
  public void IsScheduledForCancellationAt_returns_true_only_when_canceled_and_period_still_active()
  {
    var active = CreateSample(SubscriptionStatus.Active, BaseNow.AddDays(10));
    Assert.False(active.IsScheduledForCancellationAt(BaseNow));

    var grace = CreateSample(SubscriptionStatus.GracePeriod, BaseNow.AddDays(3));
    Assert.False(grace.IsScheduledForCancellationAt(BaseNow));

    var canceledValid = CreateSample(SubscriptionStatus.Canceled, BaseNow.AddDays(5));
    Assert.True(canceledValid.IsScheduledForCancellationAt(BaseNow));
    Assert.False(canceledValid.IsScheduledForCancellationAt(BaseNow.AddDays(5)));
    Assert.False(canceledValid.IsScheduledForCancellationAt(BaseNow.AddDays(6)));

    var expired = CreateSample(SubscriptionStatus.Expired, BaseNow.AddDays(5));
    Assert.False(expired.IsScheduledForCancellationAt(BaseNow));

    var revoked = CreateSample(SubscriptionStatus.Revoked, BaseNow.AddDays(5));
    Assert.False(revoked.IsScheduledForCancellationAt(BaseNow));
  }

  [Fact]
  public void State_transitions_cover_renew_grace_cancel_expire_and_revoke()
  {
    var sub = CreateSample(SubscriptionStatus.Active, BaseNow.AddDays(30));

    var graceResult = sub.EnterGracePeriod(SubscriptionPeriod.Create(BaseNow.AddDays(33)).Value, BaseNow.AddDays(30));
    Assert.True(graceResult.IsSuccess);
    Assert.Equal(SubscriptionStatus.GracePeriod, sub.Status);

    var renewResult = sub.Renew(
      SubscriptionPeriod.Create(BaseNow.AddDays(60)).Value,
      PlanCode.Create("liturg_anual").Value,
      BaseNow.AddDays(31));
    Assert.True(renewResult.IsSuccess);
    Assert.Equal(SubscriptionStatus.Active, sub.Status);
    Assert.Equal("liturg_anual", sub.PlanCode.Value);

    var cancelResult = sub.Cancel(SubscriptionPeriod.Create(BaseNow.AddDays(60)).Value, BaseNow.AddDays(32));
    Assert.True(cancelResult.IsSuccess);
    Assert.Equal(SubscriptionStatus.Canceled, sub.Status);
    Assert.True(sub.HasActiveAccessAt(BaseNow.AddDays(40)));

    var expireResult = sub.Expire(BaseNow.AddDays(61));
    Assert.True(expireResult.IsSuccess);
    Assert.Equal(SubscriptionStatus.Expired, sub.Status);
    Assert.False(sub.HasActiveAccessAt(BaseNow.AddDays(40)));
  }

  [Fact]
  public void Revoke_immediately_denies_access_and_blocks_later_non_sync_transitions()
  {
    var sub = CreateSample(SubscriptionStatus.Active, BaseNow.AddDays(30));
    var revokeAt = BaseNow.AddHours(2);

    var revokeResult = sub.Revoke(revokeAt);
    Assert.True(revokeResult.IsSuccess);
    Assert.Equal(SubscriptionStatus.Revoked, sub.Status);
    Assert.False(sub.HasActiveAccessAt(revokeAt));
    Assert.Equal(revokeAt, sub.CurrentPeriodEndUtc);

    Assert.True(sub.Renew(SubscriptionPeriod.Create(BaseNow.AddDays(60)).Value, null, revokeAt.AddMinutes(1)).IsFailure);
    Assert.True(sub.EnterGracePeriod(SubscriptionPeriod.Create(BaseNow.AddDays(35)).Value, revokeAt.AddMinutes(1)).IsFailure);
    Assert.True(sub.Cancel(SubscriptionPeriod.Create(BaseNow.AddDays(30)).Value, revokeAt.AddMinutes(1)).IsFailure);
    Assert.True(sub.Expire(revokeAt.AddMinutes(1)).IsFailure);
  }

  [Fact]
  public void Create_rejects_empty_user_id()
  {
    var result = Subscription.Create(
      Guid.Empty,
      PlanCode.Create("liturg_mensal").Value,
      SubscriptionStatus.Active,
      SubscriptionProvider.Stripe,
      ExternalSubscriptionId.Create("sub_01").Value,
      SubscriptionPeriod.Create(BaseNow.AddDays(30)).Value,
      BaseNow);

    Assert.True(result.IsFailure);
    Assert.Equal(SubscriptionErrors.InvalidUserId.Code, result.Error.Code);
  }

  private static Subscription CreateSample(SubscriptionStatus status, DateTimeOffset periodEndUtc)
  {
    var result = Subscription.Create(
      Guid.NewGuid(),
      PlanCode.Create("liturg_mensal").Value,
      status,
      SubscriptionProvider.Stripe,
      ExternalSubscriptionId.Create("sub_sample").Value,
      SubscriptionPeriod.Create(periodEndUtc).Value,
      BaseNow);

    Assert.True(result.IsSuccess);
    return result.Value;
  }
}
