using System.Net;
using System.Text;
using Liturg.Modules.Subscriptions.Application;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.Modules.Subscriptions.Infrastructure.Providers;
using Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe;
using Liturg.SharedKernel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Liturg.Tests.Unit.Subscriptions;

/// <summary>
/// Testa a matriz completa dos 8 eventos de webhook da Stripe na API <c>2026-06-24.dahlia</c>,
/// enriquecimento sob demanda, eventos fora de ordem, alertas e segurança (Fase 3 — ADR-0050).
/// </summary>
public sealed class StripeWebhookLifecycleTests
{
  private const string TestWebhookSecret = "whsec_dahlia_test_secret_01";
  private static readonly DateTimeOffset BaseNow = new(2026, 12, 10, 15, 0, 0, TimeSpan.Zero);

  [Fact]
  public async Task Checkout_session_completed_parses_subscription_customer_and_user_for_paid_and_trial()
  {
    var userId = Guid.NewGuid();
    var paidPayload = $$"""
      {
        "id": "evt_cs_paid_01",
        "type": "checkout.session.completed",
        "data": {
          "object": {
            "id": "cs_test_paid_01",
            "mode": "subscription",
            "payment_status": "paid",
            "customer": "cus_dahlia_01",
            "subscription": "sub_dahlia_01",
            "client_reference_id": "{{userId}}",
            "metadata": {
              "user_id": "{{userId}}",
              "plan_code": "liturg_anual"
            }
          }
        }
      }
      """;

    var verifier = CreateVerifier();
    var paidResult = await verifier.VerifyAndParseAsync(SubscriptionProvider.Stripe, paidPayload, Sign(paidPayload));

    Assert.True(paidResult.IsSuccess);
    Assert.Equal(SubscriptionWebhookEventKind.ActivatedOrRenewed, paidResult.Value.Kind);
    Assert.Equal("sub_dahlia_01", paidResult.Value.ExternalSubscriptionId?.Value);
    Assert.Equal("cus_dahlia_01", paidResult.Value.ExternalCustomerId?.Value);
    Assert.Equal(userId, paidResult.Value.UserId);
    Assert.Equal("liturg_anual", paidResult.Value.PlanCode?.Value);

    // Trial sem cobrança imediata (no_payment_required) também ativa.
    var trialPayload = paidPayload
      .Replace("evt_cs_paid_01", "evt_cs_trial_01", StringComparison.Ordinal)
      .Replace("\"paid\"", "\"no_payment_required\"", StringComparison.Ordinal);
    var trialResult = await verifier.VerifyAndParseAsync(SubscriptionProvider.Stripe, trialPayload, Sign(trialPayload));
    Assert.True(trialResult.IsSuccess);
    Assert.Equal(SubscriptionWebhookEventKind.ActivatedOrRenewed, trialResult.Value.Kind);

    // Sessão ainda não paga ou mode != subscription deve ser ignorada.
    var unpaidPayload = paidPayload
      .Replace("evt_cs_paid_01", "evt_cs_unpaid_01", StringComparison.Ordinal)
      .Replace("\"paid\"", "\"unpaid\"", StringComparison.Ordinal);
    var unpaidResult = await verifier.VerifyAndParseAsync(SubscriptionProvider.Stripe, unpaidPayload, Sign(unpaidPayload));
    Assert.True(unpaidResult.IsSuccess);
    Assert.Equal(SubscriptionWebhookEventKind.Ignored, unpaidResult.Value.Kind);
  }

  [Fact]
  public async Task Customer_subscription_created_reads_dahlia_item_period_end_price_and_ignores_incomplete()
  {
    var userId = Guid.NewGuid();
    var periodEnd = BaseNow.AddDays(30).ToUnixTimeSeconds();
    var payload = $$"""
      {
        "id": "evt_sub_created_01",
        "type": "customer.subscription.created",
        "data": {
          "object": {
            "id": "sub_dahlia_created_01",
            "customer": "cus_dahlia_02",
            "status": "active",
            "metadata": {
              "user_id": "{{userId}}",
              "plan_code": "liturg_mensal"
            },
            "items": {
              "data": [
                {
                  "current_period_end": {{periodEnd}},
                  "price": { "id": "price_mensal_01" }
                }
              ]
            }
          }
        }
      }
      """;

    var verifier = CreateVerifier();
    var result = await verifier.VerifyAndParseAsync(SubscriptionProvider.Stripe, payload, Sign(payload));

    Assert.True(result.IsSuccess);
    Assert.Equal(SubscriptionWebhookEventKind.ActivatedOrRenewed, result.Value.Kind);
    Assert.Equal("sub_dahlia_created_01", result.Value.ExternalSubscriptionId?.Value);
    Assert.Equal("cus_dahlia_02", result.Value.ExternalCustomerId?.Value);
    Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(periodEnd), result.Value.CurrentPeriodEndUtc);
    Assert.Equal("price_mensal_01", result.Value.ProviderPriceId);

    var incompletePayload = payload
      .Replace("evt_sub_created_01", "evt_sub_incomplete_01", StringComparison.Ordinal)
      .Replace("\"active\"", "\"incomplete\"", StringComparison.Ordinal);
    var incompleteResult = await verifier.VerifyAndParseAsync(SubscriptionProvider.Stripe, incompletePayload, Sign(incompletePayload));
    Assert.True(incompleteResult.IsSuccess);
    Assert.Equal(SubscriptionWebhookEventKind.Ignored, incompleteResult.Value.Kind);
  }

  [Theory]
  [InlineData("active", true, SubscriptionWebhookEventKind.Canceled)]
  [InlineData("past_due", false, SubscriptionWebhookEventKind.EnteredGracePeriod)]
  [InlineData("active", false, SubscriptionWebhookEventKind.ActivatedOrRenewed)]
  [InlineData("trialing", false, SubscriptionWebhookEventKind.ActivatedOrRenewed)]
  [InlineData("unpaid", false, SubscriptionWebhookEventKind.Expired)]
  [InlineData("incomplete_expired", false, SubscriptionWebhookEventKind.Expired)]
  public async Task Customer_subscription_updated_maps_all_dahlia_lifecycle_states(
    string status,
    bool cancelAtPeriodEnd,
    SubscriptionWebhookEventKind expectedKind)
  {
    var periodEnd = BaseNow.AddDays(30).ToUnixTimeSeconds();
    var cancelJson = cancelAtPeriodEnd ? "true" : "false";
    var payload = $$"""
      {
        "id": "evt_sub_upd_{{status}}_{{cancelJson}}",
        "type": "customer.subscription.updated",
        "data": {
          "object": {
            "id": "sub_upd_01",
            "customer": "cus_upd_01",
            "status": "{{status}}",
            "cancel_at_period_end": {{cancelJson}},
            "items": {
              "data": [
                {
                  "current_period_end": {{periodEnd}},
                  "price": { "id": "price_anual_01" }
                }
              ]
            }
          }
        }
      }
      """;

    var verifier = CreateVerifier();
    var result = await verifier.VerifyAndParseAsync(SubscriptionProvider.Stripe, payload, Sign(payload));

    Assert.True(result.IsSuccess);
    Assert.Equal(expectedKind, result.Value.Kind);
    Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(periodEnd), result.Value.CurrentPeriodEndUtc);
    Assert.Equal("price_anual_01", result.Value.ProviderPriceId);
  }

  [Fact]
  public async Task Customer_subscription_deleted_maps_to_expired()
  {
    var periodEnd = BaseNow.ToUnixTimeSeconds();
    var payload = $$"""
      {
        "id": "evt_sub_del_01",
        "type": "customer.subscription.deleted",
        "data": {
          "object": {
            "id": "sub_del_01",
            "customer": "cus_del_01",
            "status": "canceled",
            "items": { "data": [ { "current_period_end": {{periodEnd}} } ] }
          }
        }
      }
      """;

    var verifier = CreateVerifier();
    var result = await verifier.VerifyAndParseAsync(SubscriptionProvider.Stripe, payload, Sign(payload));

    Assert.True(result.IsSuccess);
    Assert.Equal(SubscriptionWebhookEventKind.Expired, result.Value.Kind);
    Assert.Equal("sub_del_01", result.Value.ExternalSubscriptionId?.Value);
  }

  [Fact]
  public async Task Invoice_paid_reads_dahlia_parent_subscription_details_and_line_period_end()
  {
    var userId = Guid.NewGuid();
    var periodEnd = BaseNow.AddDays(30).ToUnixTimeSeconds();
    var payload = $$"""
      {
        "id": "evt_inv_paid_01",
        "type": "invoice.paid",
        "data": {
          "object": {
            "id": "in_dahlia_01",
            "customer": "cus_inv_01",
            "parent": {
              "subscription_details": {
                "subscription": "sub_inv_dahlia_01",
                "metadata": {
                  "user_id": "{{userId}}",
                  "plan_code": "liturg_mensal"
                }
              }
            },
            "lines": {
              "data": [
                {
                  "period": { "end": {{periodEnd}} },
                  "pricing": {
                    "price_details": { "price": "price_mensal_01" }
                  }
                }
              ]
            }
          }
        }
      }
      """;

    var verifier = CreateVerifier();
    var result = await verifier.VerifyAndParseAsync(SubscriptionProvider.Stripe, payload, Sign(payload));

    Assert.True(result.IsSuccess);
    Assert.Equal(SubscriptionWebhookEventKind.ActivatedOrRenewed, result.Value.Kind);
    Assert.Equal("sub_inv_dahlia_01", result.Value.ExternalSubscriptionId?.Value);
    Assert.Equal("cus_inv_01", result.Value.ExternalCustomerId?.Value);
    Assert.Equal(userId, result.Value.UserId);
    Assert.Equal("liturg_mensal", result.Value.PlanCode?.Value);
    Assert.Equal("price_mensal_01", result.Value.ProviderPriceId);
    Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(periodEnd), result.Value.CurrentPeriodEndUtc);

    // Fatura avulsa sem assinatura -> Ignored.
    const string oneOffPayload = """
      {
        "id": "evt_inv_oneoff_01",
        "type": "invoice.paid",
        "data": {
          "object": {
            "id": "in_oneoff_01",
            "customer": "cus_inv_01",
            "lines": { "data": [] }
          }
        }
      }
      """;
    var oneOff = await verifier.VerifyAndParseAsync(SubscriptionProvider.Stripe, oneOffPayload, Sign(oneOffPayload));
    Assert.True(oneOff.IsSuccess);
    Assert.Equal(SubscriptionWebhookEventKind.Ignored, oneOff.Value.Kind);
  }

  [Fact]
  public async Task Invoice_payment_failed_extracts_subscription_and_next_payment_attempt()
  {
    var nextAttempt = BaseNow.AddDays(3).ToUnixTimeSeconds();
    var payload = $$"""
      {
        "id": "evt_inv_fail_01",
        "type": "invoice.payment_failed",
        "data": {
          "object": {
            "id": "in_fail_01",
            "customer": "cus_fail_01",
            "next_payment_attempt": {{nextAttempt}},
            "parent": {
              "subscription_details": {
                "subscription": "sub_fail_01"
              }
            }
          }
        }
      }
      """;

    var verifier = CreateVerifier();
    var result = await verifier.VerifyAndParseAsync(SubscriptionProvider.Stripe, payload, Sign(payload));

    Assert.True(result.IsSuccess);
    Assert.Equal(SubscriptionWebhookEventKind.EnteredGracePeriod, result.Value.Kind);
    Assert.Equal("sub_fail_01", result.Value.ExternalSubscriptionId?.Value);
    Assert.Equal("cus_fail_01", result.Value.ExternalCustomerId?.Value);
    Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(nextAttempt), result.Value.CurrentPeriodEndUtc);
  }

  [Fact]
  public async Task Charge_refunded_distinguishes_full_refund_from_partial_refund_and_captures_invoice()
  {
    const string fullRefundPayload = """
      {
        "id": "evt_ch_ref_full",
        "type": "charge.refunded",
        "data": {
          "object": {
            "id": "ch_dahlia_01",
            "customer": "cus_ref_01",
            "invoice": "in_ref_01",
            "amount": 1490,
            "amount_refunded": 1490,
            "refunded": true
          }
        }
      }
      """;

    var verifier = CreateVerifier();
    var full = await verifier.VerifyAndParseAsync(SubscriptionProvider.Stripe, fullRefundPayload, Sign(fullRefundPayload));
    Assert.True(full.IsSuccess);
    Assert.Equal(SubscriptionWebhookEventKind.Revoked, full.Value.Kind);
    Assert.Null(full.Value.ExternalSubscriptionId);
    Assert.Equal("in_ref_01", full.Value.ExternalInvoiceId);
    Assert.Equal("ch_dahlia_01", full.Value.ExternalChargeId);
    Assert.Equal("cus_ref_01", full.Value.ExternalCustomerId?.Value);

    const string partialRefundPayload = """
      {
        "id": "evt_ch_ref_partial",
        "type": "charge.refunded",
        "data": {
          "object": {
            "id": "ch_dahlia_02",
            "customer": "cus_ref_01",
            "invoice": "in_ref_01",
            "amount": 1490,
            "amount_refunded": 500,
            "refunded": false
          }
        }
      }
      """;

    var partial = await verifier.VerifyAndParseAsync(SubscriptionProvider.Stripe, partialRefundPayload, Sign(partialRefundPayload));
    Assert.True(partial.IsSuccess);
    Assert.Equal(SubscriptionWebhookEventKind.Ignored, partial.Value.Kind);
  }

  [Fact]
  public async Task Charge_dispute_created_maps_to_revoked_and_captures_charge_id()
  {
    const string payload = """
      {
        "id": "evt_dp_01",
        "type": "charge.dispute.created",
        "data": {
          "object": {
            "id": "dp_dahlia_01",
            "charge": "ch_disputed_01",
            "amount": 1490,
            "reason": "fraudulent"
          }
        }
      }
      """;

    var verifier = CreateVerifier();
    var result = await verifier.VerifyAndParseAsync(SubscriptionProvider.Stripe, payload, Sign(payload));

    Assert.True(result.IsSuccess);
    Assert.Equal(SubscriptionWebhookEventKind.Revoked, result.Value.Kind);
    Assert.Null(result.Value.ExternalSubscriptionId);
    Assert.Equal("ch_disputed_01", result.Value.ExternalChargeId);
  }

  [Fact]
  public async Task ProcessCommand_activates_via_checkout_session_completed_with_enrichment_and_links_billing_customer()
  {
    var userId = Guid.NewGuid();
    var periodEnd = BaseNow.AddDays(365);
    var subRepo = new InMemorySubscriptionRepository();
    var customerRepo = new InMemoryBillingCustomerRepository();
    var reconciliation = new StubReconciliationGateway(Result.Success(new ReconciledSubscriptionSnapshot(
      SubscriptionProvider.Stripe,
      ExternalSubscriptionId.Create("sub_cs_01").Value,
      ExternalCustomerId.Create("cus_cs_01").Value,
      PlanCode.Create("liturg_anual").Value,
      SubscriptionStatus.Active,
      periodEnd,
      userId)));
    var enricher = new StubWebhookEnricher(Result.Success(new ResolvedWebhookChargeContext(null, null)));

    var verifier = CreateVerifier();
    var command = new ProcessSubscriptionWebhookCommand(
      subRepo,
      customerRepo,
      verifier,
      reconciliation,
      enricher,
      CreatePlanCatalog(),
      new FixedClock(BaseNow),
      NullLogger<ProcessSubscriptionWebhookCommand>.Instance);

    var payload = $$"""
      {
        "id": "evt_cs_complete_01",
        "type": "checkout.session.completed",
        "data": {
          "object": {
            "id": "cs_test_01",
            "mode": "subscription",
            "payment_status": "paid",
            "customer": "cus_cs_01",
            "subscription": "sub_cs_01",
            "client_reference_id": "{{userId}}",
            "metadata": { "plan_code": "liturg_anual" }
          }
        }
      }
      """;

    var first = await command.ExecuteAsync(SubscriptionProvider.Stripe, payload, Sign(payload));
    Assert.True(first.IsSuccess);
    Assert.Equal(WebhookApplyStatus.Processed, first.Value.Status);
    Assert.Equal(1, reconciliation.CallCount);

    var sub = await subRepo.GetLatestByUserIdAsync(userId);
    Assert.NotNull(sub);
    Assert.Equal(SubscriptionStatus.Active, sub!.Status);
    Assert.Equal("liturg_anual", sub.PlanCode.Value);
    Assert.Equal(periodEnd, sub.CurrentPeriodEndUtc);

    var customer = await customerRepo.GetByUserAsync(userId, SubscriptionProvider.Stripe);
    Assert.NotNull(customer);
    Assert.Equal("cus_cs_01", customer!.ExternalCustomerId.Value);

    // Reenvio duplicado deve fazer short-circuit sem chamar a API externa novamente.
    var duplicate = await command.ExecuteAsync(SubscriptionProvider.Stripe, payload, Sign(payload));
    Assert.True(duplicate.IsSuccess);
    Assert.Equal(WebhookApplyStatus.Duplicate, duplicate.Value.Status);
    Assert.Equal(1, reconciliation.CallCount);
  }

  [Fact]
  public async Task ProcessCommand_handles_out_of_order_invoice_paid_by_resolving_user_via_billing_customer_and_catalog_price()
  {
    var userId = Guid.NewGuid();
    var periodEnd = BaseNow.AddDays(365);
    var subRepo = new InMemorySubscriptionRepository();
    var customerRepo = new InMemoryBillingCustomerRepository();
    await customerRepo.UpsertAsync(BillingCustomer.Create(
      userId,
      SubscriptionProvider.Stripe,
      ExternalCustomerId.Create("cus_ooo_01").Value,
      BaseNow).Value);

    var command = new ProcessSubscriptionWebhookCommand(
      subRepo,
      customerRepo,
      CreateVerifier(),
      new StubReconciliationGateway(Result.Failure<ReconciledSubscriptionSnapshot>(SubscriptionErrors.ProviderUnavailable)),
      new StubWebhookEnricher(Result.Success(new ResolvedWebhookChargeContext(null, null))),
      CreatePlanCatalog(),
      new FixedClock(BaseNow),
      NullLogger<ProcessSubscriptionWebhookCommand>.Instance);

    // invoice.paid chega antes de checkout.session.completed e sem metadata.user_id.
    var payload = $$"""
      {
        "id": "evt_ooo_inv_01",
        "type": "invoice.paid",
        "data": {
          "object": {
            "id": "in_ooo_01",
            "customer": "cus_ooo_01",
            "parent": {
              "subscription_details": {
                "subscription": "sub_ooo_01"
              }
            },
            "lines": {
              "data": [
                {
                  "period": { "end": {{periodEnd.ToUnixTimeSeconds()}} },
                  "pricing": { "price_details": { "price": "price_anual_01" } }
                }
              ]
            }
          }
        }
      }
      """;

    var result = await command.ExecuteAsync(SubscriptionProvider.Stripe, payload, Sign(payload));
    Assert.True(result.IsSuccess);
    Assert.Equal(WebhookApplyStatus.Processed, result.Value.Status);

    var sub = await subRepo.GetLatestByUserIdAsync(userId);
    Assert.NotNull(sub);
    Assert.Equal("sub_ooo_01", sub!.ExternalSubscriptionId.Value);
    Assert.Equal("liturg_anual", sub.PlanCode.Value);
    Assert.Equal(SubscriptionStatus.Active, sub.Status);
  }

  [Fact]
  public async Task ProcessCommand_revokes_via_charge_dispute_enrichment_logs_alert_and_ignores_stale_post_revoke_events()
  {
    var userId = Guid.NewGuid();
    var extSubId = ExternalSubscriptionId.Create("sub_dispute_01").Value;
    var subRepo = new InMemorySubscriptionRepository();
    await subRepo.UpsertAsync(Subscription.Create(
      userId,
      PlanCode.Create("liturg_mensal").Value,
      SubscriptionStatus.Active,
      SubscriptionProvider.Stripe,
      extSubId,
      SubscriptionPeriod.Create(BaseNow.AddDays(30)).Value,
      BaseNow).Value);

    var enricher = new StubWebhookEnricher(Result.Success(new ResolvedWebhookChargeContext(
      extSubId,
      ExternalCustomerId.Create("cus_dispute_01").Value)));
    var logger = new CapturingLogger<ProcessSubscriptionWebhookCommand>();

    var command = new ProcessSubscriptionWebhookCommand(
      subRepo,
      new InMemoryBillingCustomerRepository(),
      CreateVerifier(),
      new StubReconciliationGateway(Result.Failure<ReconciledSubscriptionSnapshot>(SubscriptionErrors.ProviderUnavailable)),
      enricher,
      CreatePlanCatalog(),
      new FixedClock(BaseNow),
      logger);

    const string disputePayload = """
      {
        "id": "evt_dispute_01",
        "type": "charge.dispute.created",
        "data": {
          "object": {
            "id": "dp_01",
            "charge": "ch_dispute_01"
          }
        }
      }
      """;

    var disputeResult = await command.ExecuteAsync(SubscriptionProvider.Stripe, disputePayload, Sign(disputePayload));
    Assert.True(disputeResult.IsSuccess);
    Assert.Equal(WebhookApplyStatus.Processed, disputeResult.Value.Status);
    Assert.Contains(logger.Messages, m => m.Contains("ALERTA ANTI-CHARGEBACK", StringComparison.Ordinal));

    var afterDispute = await subRepo.GetLatestByUserIdAsync(userId);
    Assert.Equal(SubscriptionStatus.Revoked, afterDispute!.Status);

    // Evento atrasado chegando após Revoked retorna 200 OK (Processed) sem desfazer a revogação.
    var stalePayload = $$"""
      {
        "id": "evt_stale_paid_01",
        "type": "invoice.paid",
        "data": {
          "object": {
            "id": "in_stale_01",
            "parent": { "subscription_details": { "subscription": "sub_dispute_01" } },
            "lines": { "data": [ { "period": { "end": {{BaseNow.AddDays(60).ToUnixTimeSeconds()}} } } ] }
          }
        }
      }
      """;

    var staleResult = await command.ExecuteAsync(SubscriptionProvider.Stripe, stalePayload, Sign(stalePayload));
    Assert.True(staleResult.IsSuccess);
    Assert.Equal(WebhookApplyStatus.Processed, staleResult.Value.Status);
    Assert.Equal(SubscriptionStatus.Revoked, (await subRepo.GetLatestByUserIdAsync(userId))!.Status);
  }

  [Fact]
  public async Task ProcessCommand_returns_webhook_enrichment_failed_on_transient_stripe_outage()
  {
    var userId = Guid.NewGuid();
    var command = new ProcessSubscriptionWebhookCommand(
      new InMemorySubscriptionRepository(),
      new InMemoryBillingCustomerRepository(),
      CreateVerifier(),
      new StubReconciliationGateway(Result.Failure<ReconciledSubscriptionSnapshot>(SubscriptionErrors.WebhookEnrichmentFailed)),
      new StubWebhookEnricher(Result.Failure<ResolvedWebhookChargeContext>(SubscriptionErrors.WebhookEnrichmentFailed)),
      CreatePlanCatalog(),
      new FixedClock(BaseNow),
      NullLogger<ProcessSubscriptionWebhookCommand>.Instance);

    var payload = $$"""
      {
        "id": "evt_cs_transient_01",
        "type": "checkout.session.completed",
        "data": {
          "object": {
            "id": "cs_transient_01",
            "mode": "subscription",
            "payment_status": "paid",
            "subscription": "sub_transient_01",
            "client_reference_id": "{{userId}}"
          }
        }
      }
      """;

    var result = await command.ExecuteAsync(SubscriptionProvider.Stripe, payload, Sign(payload));
    Assert.True(result.IsFailure);
    Assert.Equal(SubscriptionErrors.WebhookEnrichmentFailed.Code, result.Error.Code);
  }

  [Fact]
  public async Task StripeSubscriptionReconciliationGateway_and_StripeWebhookEnricher_send_rak_and_pinned_dahlia_version()
  {
    var periodEnd = BaseNow.AddDays(30).ToUnixTimeSeconds();
    var subHandler = new StubHttpMessageHandler($$"""
      {
        "id": "sub_rec_01",
        "customer": "cus_rec_01",
        "status": "active",
        "items": {
          "data": [
            {
              "current_period_end": {{periodEnd}},
              "price": { "id": "price_anual_01" }
            }
          ]
        }
      }
      """);

    var options = new StaticOptionsMonitor<SubscriptionsOptions>(CreateOptions());
    var reconciliation = new StripeSubscriptionReconciliationGateway(
      new FakeHttpClientFactory(subHandler),
      options,
      CreatePlanCatalog(),
      NullLogger<StripeSubscriptionReconciliationGateway>.Instance);

    var snap = await reconciliation.FetchSubscriptionAsync(
      SubscriptionProvider.Stripe,
      ExternalSubscriptionId.Create("sub_rec_01").Value);

    Assert.True(snap.IsSuccess);
    Assert.Equal("liturg_anual", snap.Value.PlanCode.Value);
    Assert.Equal("cus_rec_01", snap.Value.ExternalCustomerId?.Value);
    Assert.Equal("rk_test_dahlia", subHandler.LastRequest!.Headers.Authorization?.Parameter);
    Assert.Contains("2026-06-24.dahlia", subHandler.LastRequest.Headers.GetValues("Stripe-Version"));

    var chargeHandler = new StubHttpMessageHandler("""
      {
        "id": "ch_enr_01",
        "customer": "cus_enr_01",
        "invoice": {
          "id": "in_enr_01",
          "parent": {
            "subscription_details": {
              "subscription": "sub_enr_01"
            }
          }
        }
      }
      """);

    var enricher = new StripeWebhookEnricher(
      new FakeHttpClientFactory(chargeHandler),
      options,
      NullLogger<StripeWebhookEnricher>.Instance);

    var ctx = await enricher.ResolveChargeContextAsync(SubscriptionProvider.Stripe, null, "ch_enr_01");
    Assert.True(ctx.IsSuccess);
    Assert.Equal("sub_enr_01", ctx.Value.ExternalSubscriptionId?.Value);
    Assert.Equal("cus_enr_01", ctx.Value.ExternalCustomerId?.Value);
    Assert.Contains("expand[]=invoice", chargeHandler.LastRequest!.RequestUri!.Query, StringComparison.Ordinal);
    Assert.Contains("2026-06-24.dahlia", chargeHandler.LastRequest.Headers.GetValues("Stripe-Version"));
  }

  private static SubscriptionsOptions CreateOptions() =>
    new()
    {
      Stripe = new StripeSubscriptionOptions
      {
        Enabled = true,
        ApiKey = "rk_test_dahlia",
        WebhookSecret = TestWebhookSecret,
        ApiBaseUrl = "https://stripe.local.test",
        PriceMonthly = "price_mensal_01",
        PriceAnnual = "price_anual_01",
        Plans =
        [
          new StripePlanCatalogItemOptions
          {
            PlanCode = "liturg_mensal",
            DisplayName = "Plano Mensal",
            BillingInterval = "month",
            AmountCents = 1490,
            Currency = "BRL"
          },
          new StripePlanCatalogItemOptions
          {
            PlanCode = "liturg_anual",
            DisplayName = "Plano Anual",
            BillingInterval = "year",
            AmountCents = 14900,
            Currency = "BRL"
          }
        ]
      }
    };

  private static ConfiguredPaymentPlanCatalog CreatePlanCatalog() =>
    new(Options.Create(CreateOptions()));

  private static ConfiguredSubscriptionWebhookVerifier CreateVerifier() =>
    new(new StaticOptionsMonitor<SubscriptionsOptions>(CreateOptions()), new FixedClock(BaseNow));

  private static IReadOnlyDictionary<string, string> Sign(string payload)
  {
    var ts = BaseNow.ToUnixTimeSeconds();
    var sig = ConfiguredSubscriptionWebhookVerifier.ComputeHmacSha256Hex(TestWebhookSecret, $"{ts}.{payload}");
    return new Dictionary<string, string> { ["Stripe-Signature"] = $"t={ts},v1={sig}" };
  }

  private sealed class FixedClock(DateTimeOffset now) : TimeProvider
  {
    public override DateTimeOffset GetUtcNow() => now;
  }

  private sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
  {
    public T CurrentValue => value;
    public T Get(string? name) => value;
    public IDisposable? OnChange(Action<T, string?> listener) => null;
  }

  private sealed class FakeHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
  {
    public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
  }

  private sealed class StubHttpMessageHandler(string responseBody) : HttpMessageHandler
  {
    public HttpRequestMessage? LastRequest { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
      LastRequest = request;
      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new StringContent(responseBody, Encoding.UTF8, "application/json")
      });
    }
  }

  private sealed class StubReconciliationGateway(Result<ReconciledSubscriptionSnapshot> next) : ISubscriptionReconciliationGateway
  {
    public int CallCount { get; private set; }

    public Task<Result<ReconciledSubscriptionSnapshot>> FetchSubscriptionAsync(
      SubscriptionProvider provider,
      ExternalSubscriptionId externalSubscriptionId,
      CancellationToken cancellationToken = default)
    {
      CallCount++;
      return Task.FromResult(next);
    }
  }

  private sealed class StubWebhookEnricher(Result<ResolvedWebhookChargeContext> next) : ISubscriptionWebhookEnricher
  {
    public Task<Result<ResolvedWebhookChargeContext>> ResolveChargeContextAsync(
      SubscriptionProvider provider,
      string? externalInvoiceId,
      string? externalChargeId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(next);
  }

  private sealed class CapturingLogger<T> : ILogger<T>
  {
    public List<string> Messages { get; } = [];
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
      LogLevel logLevel,
      EventId eventId,
      TState state,
      Exception? exception,
      Func<TState, Exception?, string> formatter) =>
      Messages.Add(formatter(state, exception));
  }

  private sealed class InMemorySubscriptionRepository : ISubscriptionRepository
  {
    private readonly List<Subscription> _items = [];
    private readonly HashSet<(SubscriptionProvider Provider, string EventId)> _events = [];

    public Task<Subscription?> GetLatestByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
      Task.FromResult(_items.Where(s => s.UserId == userId).OrderByDescending(s => s.UpdatedAtUtc).FirstOrDefault());

    public Task<Subscription?> GetByExternalIdAsync(
      SubscriptionProvider provider,
      ExternalSubscriptionId externalSubscriptionId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(_items.FirstOrDefault(s => s.Provider == provider && s.ExternalSubscriptionId == externalSubscriptionId));

    public Task<Result> UpsertAsync(Subscription subscription, CancellationToken cancellationToken = default)
    {
      var idx = _items.FindIndex(s => s.Id == subscription.Id);
      if (idx >= 0) _items[idx] = subscription;
      else _items.Add(subscription);
      return Task.FromResult(Result.Success());
    }

    public Task<bool> HasProcessedWebhookEventAsync(
      SubscriptionProvider provider,
      string externalEventId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(_events.Contains((provider, externalEventId)));

    public async Task<Result<WebhookApplyStatus>> ApplyWebhookUpdateAsync(
      SubscriptionProvider provider,
      string externalEventId,
      string eventType,
      DateTimeOffset processedAtUtc,
      Func<CancellationToken, Task<Result<Subscription?>>> applyMutation,
      CancellationToken cancellationToken = default,
      Guid? userId = null)
    {
      var key = (provider, externalEventId);
      if (!_events.Add(key))
      {
        return Result.Success(WebhookApplyStatus.Duplicate);
      }

      var mutation = await applyMutation(cancellationToken);
      if (mutation.IsFailure)
      {
        _events.Remove(key);
        return Result.Failure<WebhookApplyStatus>(mutation.Error);
      }

      if (mutation.Value is not null)
      {
        await UpsertAsync(mutation.Value, cancellationToken);
      }

      return Result.Success(WebhookApplyStatus.Processed);
    }

    public Task<IReadOnlyDictionary<Guid, Subscription>> GetLatestByUserIdsAsync(
      IReadOnlyCollection<Guid> userIds,
      CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyDictionary<Guid, Subscription>>(new Dictionary<Guid, Subscription>());

    public Task<IReadOnlyList<Guid>> FindUserIdsByLatestFilterAsync(
      SubscriptionStatus? status,
      SubscriptionProvider? provider,
      CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task<IReadOnlyList<Guid>> ListAllUserIdsWithSubscriptionAsync(CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task<IReadOnlyList<ProcessedWebhookRecord>> ListRecentWebhooksByUserIdAsync(
      Guid userId,
      int limit,
      CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<ProcessedWebhookRecord>>([]);
  }

  private sealed class InMemoryBillingCustomerRepository : IBillingCustomerRepository
  {
    private readonly List<BillingCustomer> _items = [];

    public Task<BillingCustomer?> GetByUserAsync(
      Guid userId,
      SubscriptionProvider provider,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(_items.FirstOrDefault(c => c.UserId == userId && c.Provider == provider));

    public Task<BillingCustomer?> GetByExternalCustomerIdAsync(
      SubscriptionProvider provider,
      ExternalCustomerId externalCustomerId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult(_items.FirstOrDefault(c => c.Provider == provider && c.ExternalCustomerId == externalCustomerId));

    public Task<Result> UpsertAsync(BillingCustomer customer, CancellationToken cancellationToken = default)
    {
      var idx = _items.FindIndex(c => c.Id == customer.Id);
      if (idx >= 0) _items[idx] = customer;
      else _items.Add(customer);
      return Task.FromResult(Result.Success());
    }
  }
}
