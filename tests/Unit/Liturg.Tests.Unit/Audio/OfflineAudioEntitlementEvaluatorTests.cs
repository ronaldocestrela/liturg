using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Services;

namespace Liturg.Tests.Unit.Audio;

/// <summary>
/// Testes unitários da regra pura de tolerância offline de 7 dias para áudios baixados no Mobile (ADR-0057).
/// </summary>
public sealed class OfflineAudioEntitlementEvaluatorTests
{
  private static readonly DateTimeOffset BaseNow = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

  [Fact]
  public void Evaluate_permite_assinatura_ativa_verificada_agora_e_exatamente_em_7_dias()
  {
    var snapshot = new OfflineSubscriptionSnapshot(
      HasActiveSubscription: true,
      LastVerifiedAtUtc: BaseNow,
      SubscriptionExpiresAtUtc: BaseNow.AddDays(30));

    var sameDay = OfflineAudioEntitlementEvaluator.Evaluate(snapshot, BaseNow);
    var day3 = OfflineAudioEntitlementEvaluator.Evaluate(snapshot, BaseNow.AddDays(3));
    var exactLimit = OfflineAudioEntitlementEvaluator.Evaluate(snapshot, BaseNow.AddDays(7));

    Assert.True(sameDay.IsAllowed);
    Assert.False(sameDay.ShouldPurgeCache);
    Assert.True(day3.IsAllowed);
    Assert.True(exactLimit.IsAllowed);
  }

  [Fact]
  public void Evaluate_bloqueia_e_solicita_limpeza_apos_7_dias_e_1_segundo_sem_revalidacao()
  {
    var snapshot = new OfflineSubscriptionSnapshot(
      HasActiveSubscription: true,
      LastVerifiedAtUtc: BaseNow,
      SubscriptionExpiresAtUtc: BaseNow.AddDays(30));

    var result = OfflineAudioEntitlementEvaluator.Evaluate(snapshot, BaseNow.AddDays(7).AddSeconds(1));

    Assert.False(result.IsAllowed);
    Assert.Equal(OfflineAudioEntitlementStatus.ExpiredGraceWindow, result.Status);
    Assert.True(result.ShouldPurgeCache);
    Assert.False(string.IsNullOrWhiteSpace(result.ReasonMessage));
  }

  [Fact]
  public void Evaluate_bloqueia_quando_assinatura_expirou_alem_da_tolerancia_de_7_dias()
  {
    var snapshot = new OfflineSubscriptionSnapshot(
      HasActiveSubscription: true,
      LastVerifiedAtUtc: BaseNow.AddDays(5),
      SubscriptionExpiresAtUtc: BaseNow);

    var withinGrace = OfflineAudioEntitlementEvaluator.Evaluate(snapshot, BaseNow.AddDays(7));
    var pastGrace = OfflineAudioEntitlementEvaluator.Evaluate(snapshot, BaseNow.AddDays(7).AddSeconds(1));

    Assert.True(withinGrace.IsAllowed);
    Assert.False(pastGrace.IsAllowed);
    Assert.Equal(OfflineAudioEntitlementStatus.ExpiredSubscription, pastGrace.Status);
    Assert.True(pastGrace.ShouldPurgeCache);
  }

  [Fact]
  public void Evaluate_bloqueia_e_limpa_quando_assinatura_constar_inativa()
  {
    var snapshot = new OfflineSubscriptionSnapshot(
      HasActiveSubscription: false,
      LastVerifiedAtUtc: BaseNow,
      SubscriptionExpiresAtUtc: null);

    var result = OfflineAudioEntitlementEvaluator.Evaluate(snapshot, BaseNow);

    Assert.False(result.IsAllowed);
    Assert.Equal(OfflineAudioEntitlementStatus.RevokedInactive, result.Status);
    Assert.True(result.ShouldPurgeCache);
  }

  [Fact]
  public void Evaluate_bloqueia_quando_nao_ha_snapshot_salvo()
  {
    var result = OfflineAudioEntitlementEvaluator.Evaluate(null, BaseNow);

    Assert.False(result.IsAllowed);
    Assert.Equal(OfflineAudioEntitlementStatus.MissingSnapshot, result.Status);
    Assert.True(result.ShouldPurgeCache);
  }
}
