using Bunit;
using Liturg.Backoffice.Components.Pages;
using Liturg.Backoffice.Contracts;
using Liturg.Backoffice.Services;
using Liturg.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Ui.Backoffice;

/// <summary>
/// Testes de interface (<c>bUnit</c>) do detalhe 360° de usuário (<c>/usuarios/{Id}</c>):
/// renderização condicional por papel (<c>Analyst</c> vs. <c>Support</c> vs. <c>Admin</c>) e motivo obrigatório.
/// </summary>
public sealed class BackofficeUserDetailTests
{
  [Fact]
  public void Papel_Analyst_renderiza_em_modo_somente_leitura_sem_botoes_de_mutacao()
  {
    using var ctx = new BunitContext();
    var targetId = Guid.NewGuid();
    var (store, api) = SetupContext(ctx, "Analyst", targetId);

    var cut = ctx.Render<UserDetail>(p => p.Add(x => x.Id, targetId));

    Assert.Contains("Modo somente leitura (Analista)", cut.Markup, StringComparison.Ordinal);
    Assert.Empty(cut.FindAll("[data-bo-action-suspend=\"true\"]"));
    Assert.Empty(cut.FindAll("[data-bo-action-revoke-sessions=\"true\"]"));
    Assert.Empty(cut.FindAll("[data-bo-action-change-role=\"true\"]"));

    cut.Find("[data-bo-tab-subscription=\"true\"]").Click();
    Assert.Empty(cut.FindAll("[data-bo-action-subscription-override=\"true\"]"));
    Assert.Empty(cut.FindAll("[data-bo-action-subscription-reconcile=\"true\"]"));
    Assert.Equal("cus_123", cut.Find("[data-bo-external-customer-id=\"true\"]").TextContent.Trim());

    cut.Find("[data-bo-tab-llm=\"true\"]").Click();
    Assert.Empty(cut.FindAll("[data-bo-action-quota-override=\"true\"]"));

    Assert.True(store.IsAuthenticated);
    Assert.NotNull(api);
  }

  [Fact]
  public void Papel_Support_ve_acoes_de_suporte_mas_nao_ve_acoes_exclusivas_de_Admin()
  {
    using var ctx = new BunitContext();
    var targetId = Guid.NewGuid();
    SetupContext(ctx, "Support", targetId);

    var cut = ctx.Render<UserDetail>(p => p.Add(x => x.Id, targetId));

    Assert.NotNull(cut.Find("[data-bo-action-suspend=\"true\"]"));
    Assert.NotNull(cut.Find("[data-bo-action-revoke-sessions=\"true\"]"));
    Assert.Empty(cut.FindAll("[data-bo-action-change-role=\"true\"]"));

    cut.Find("[data-bo-tab-subscription=\"true\"]").Click();
    Assert.Empty(cut.FindAll("[data-bo-action-subscription-override=\"true\"]"));
    Assert.NotNull(cut.Find("[data-bo-action-subscription-reconcile=\"true\"]"));
    Assert.Equal("cus_123", cut.Find("[data-bo-external-customer-id=\"true\"]").TextContent.Trim());

    cut.Find("[data-bo-tab-llm=\"true\"]").Click();
    Assert.NotNull(cut.Find("[data-bo-action-quota-override=\"true\"]"));
  }

  [Fact]
  public void Papel_Admin_ve_todas_as_acoes_e_modal_exige_motivo_obrigatorio_antes_de_enviar()
  {
    using var ctx = new BunitContext();
    var targetId = Guid.NewGuid();
    string? submittedReason = null;

    var (_, api) = SetupContext(ctx, "Admin", targetId);
    api.OnSuspendUser = (id, reason) =>
    {
      submittedReason = reason;
      return Result.Success(new AdminUserLifecycleModel(id, "fiel@liturg.app", "Suspended", DateTimeOffset.UtcNow, reason, 3));
    };

    var cut = ctx.Render<UserDetail>(p => p.Add(x => x.Id, targetId));

    Assert.NotNull(cut.Find("[data-bo-action-change-role=\"true\"]"));
    cut.Find("[data-bo-action-suspend=\"true\"]").Click();

    Assert.NotNull(cut.Find("[data-bo-reason-modal=\"true\"]"));

    // Tentativa com motivo vazio deve bloquear envio e exibir erro de validação.
    cut.Find("[data-bo-reason-confirm=\"true\"]").Click();
    Assert.Null(submittedReason);
    Assert.NotNull(cut.Find("[data-bo-reason-error=\"true\"]"));

    // Com motivo preenchido, dispara a chamada auditada e exibe confirmação.
    cut.Find("[data-bo-reason-input=\"true\"]").Input("Solicitação de bloqueio preventivo #987.");
    cut.Find("[data-bo-reason-confirm=\"true\"]").Click();

    Assert.Equal("Solicitação de bloqueio preventivo #987.", submittedReason);
    Assert.Contains("Conta suspensa com sucesso", cut.Find("[data-bo-success-banner=\"true\"]").TextContent, StringComparison.Ordinal);
  }

  [Fact]
  public void Papel_Support_consegue_reconciliar_assinatura_Stripe_com_motivo_obrigatorio()
  {
    using var ctx = new BunitContext();
    var targetId = Guid.NewGuid();
    string? submittedReason = null;

    var (_, api) = SetupContext(ctx, "Support", targetId);
    api.OnReconcileSubscription = (_, reason) =>
    {
      submittedReason = reason;
      return Result.Success(new AdminSubscriptionSummaryModel(
        Guid.NewGuid(),
        true,
        "liturg_anual",
        "Active",
        "Stripe",
        "sub_123",
        new DateTimeOffset(2027, 12, 10, 0, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero)));
    };

    var cut = ctx.Render<UserDetail>(p => p.Add(x => x.Id, targetId));
    cut.Find("[data-bo-tab-subscription=\"true\"]").Click();
    cut.Find("[data-bo-action-subscription-reconcile=\"true\"]").Click();

    Assert.NotNull(cut.Find("[data-bo-reason-modal=\"true\"]"));
    cut.Find("[data-bo-reason-input=\"true\"]").Input("Chamado #610 divergência de status Stripe.");
    cut.Find("[data-bo-reason-confirm=\"true\"]").Click();

    Assert.Equal("Chamado #610 divergência de status Stripe.", submittedReason);
    Assert.Contains("Assinatura reconciliada com a Stripe", cut.Find("[data-bo-success-banner=\"true\"]").TextContent, StringComparison.Ordinal);
  }

  private static (FakeBackofficeSessionStore Store, FakeBackofficeApiClient Api) SetupContext(
    BunitContext ctx,
    string actorRole,
    Guid targetId)
  {
    var store = new FakeBackofficeSessionStore();
    store.SignInAs(actorRole);

    var detail = new AdminUser360Model(
      new AdminUserAccountDetailModel(
        targetId,
        "fiel@liturg.app",
        "Maria Fiel",
        HasPassword: true,
        Status: "Active",
        Role: "User",
        CreatedAtUtc: new DateTimeOffset(2026, 1, 10, 12, 0, 0, TimeSpan.Zero),
        LastLoginAtUtc: new DateTimeOffset(2026, 12, 8, 18, 0, 0, TimeSpan.Zero),
        SuspendedAtUtc: null,
        SuspensionReason: null,
        LinkedProviders: ["Google"],
        ActiveRefreshTokenCount: 2,
        FavoritesCount: 5,
        RosaryCompletionsCount: 12,
        DevotionalActivitiesCount: 20),
      new AdminUserSubscriptionDetailModel(
        new AdminSubscriptionSummaryModel(
          Guid.NewGuid(),
          true,
          "liturg_monthly",
          "Active",
          "Stripe",
          "sub_123",
          new DateTimeOffset(2027, 1, 10, 0, 0, 0, TimeSpan.Zero),
          new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)),
        [new AdminWebhookEventModel("Stripe", "evt_1", "invoice.paid", new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero))],
        ExternalCustomerId: "cus_123"),
      new AdminUserAssistantQuotaModel(
        targetId,
        SessionCount: 4,
        DailyMessageCount: 6,
        MonthlyTokensUsed: 120_000,
        MonthlyEstimatedCostUsd: 0.42m,
        DefaultDailyMessageQuota: 30,
        DefaultMonthlyTokenQuota: 500_000,
        EffectiveDailyMessageQuota: 30,
        EffectiveMonthlyTokenQuota: 500_000,
        ActiveOverride: null));

    var api = new FakeBackofficeApiClient
    {
      OnGetUserDetail = _ => Result.Success(detail)
    };

    ctx.Services.AddSingleton<IBackofficeSessionStore>(store);
    ctx.Services.AddSingleton<IBackofficeApiClient>(api);
    ctx.Services.AddSingleton(FakeBackofficeSessionStore.CreateRefresher(store));
    ctx.Services.AddSingleton<BackofficeSessionService>();

    return (store, api);
  }
}
