using Bunit;
using Liturg.Backoffice.Components.Pages;
using Liturg.Backoffice.Contracts;
using Liturg.Backoffice.Services;
using Liturg.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Ui.Backoffice;

/// <summary>
/// Testes de interface (<c>bUnit</c>) da página operacional de Áudio TTS (<c>/audio</c>) no Backoffice (Fase 5).
/// </summary>
public sealed class BackofficeAudioDashboardTests
{
  [Fact]
  public void Analyst_visualiza_KPIs_em_modo_somente_leitura_sem_botoes_de_mutacao()
  {
    using var ctx = new BunitContext();
    var store = new FakeBackofficeSessionStore();
    store.SignInAs(BackofficePermissions.RoleAnalyst);

    var api = new FakeBackofficeApiClient
    {
      OnGetAudioMetrics = () => Result.Success(BuildSampleMetrics())
    };

    RegisterBackofficeServices(ctx, store, api);

    var cut = ctx.Render<AudioTtsDashboard>();

    Assert.Equal("19", cut.Find("[data-bo-audio-cached=\"true\"]").TextContent.Trim());
    Assert.Equal("42.500", cut.Find("[data-bo-audio-chars=\"true\"]").TextContent.Trim());
    Assert.Equal("$9.35", cut.Find("[data-bo-audio-cost=\"true\"]").TextContent.Trim());
    Assert.Equal("87,5%", cut.Find("[data-bo-audio-hitrate=\"true\"]").TextContent.Trim());
    Assert.NotNull(cut.Find("[data-bo-audio-readonly=\"true\"]"));
    Assert.Empty(cut.FindAll("[data-bo-audio-actions=\"true\"]"));
  }

  [Fact]
  public void Support_pode_disparar_prewarm_e_regeracao_de_faixa_com_feedback_visual()
  {
    using var ctx = new BunitContext();
    var store = new FakeBackofficeSessionStore();
    store.SignInAs(BackofficePermissions.RoleSupport);

    string? prewarmedDate = null;
    AdminAudioRegenerateRequest? regeneratedRequest = null;

    var api = new FakeBackofficeApiClient
    {
      OnGetAudioMetrics = () => Result.Success(BuildSampleMetrics()),
      OnPrewarmLiturgyAudio = date =>
      {
        prewarmedDate = date;
        return Result.Success(new AdminAudioPrewarmReportModel(date ?? "2026-12-30", 3, 2, 1, 0, []));
      },
      OnRegenerateAudioTrack = req =>
      {
        regeneratedRequest = req;
        return Result.Success(new AdminAudioTrackResultModel(
          Guid.NewGuid(),
          req.ResourceKey,
          "Gospel",
          "Evangelho (Lc 2,36-40)",
          "https://media.liturg.test/gospel.mp3",
          DateTimeOffset.UtcNow.AddMinutes(15),
          95,
          640_000,
          "audio/mpeg",
          false));
      }
    };

    RegisterBackofficeServices(ctx, store, api);

    var cut = ctx.Render<AudioTtsDashboard>();

    Assert.NotNull(cut.Find("[data-bo-audio-actions=\"true\"]"));

    // 1. Dispara pré-geração para a data preenchida
    cut.Find("[data-bo-prewarm-date=\"true\"]").Change("2026-12-31");
    cut.Find("[data-bo-prewarm-submit=\"true\"]").Click();

    Assert.Equal("2026-12-31", prewarmedDate);
    Assert.Contains("Pré-geração concluída para 2026-12-31", cut.Find("[data-bo-audio-success=\"true\"]").TextContent, StringComparison.Ordinal);

    // 2. Dispara re-geração de uma faixa específica
    cut.Find("[data-bo-regen-key=\"true\"]").Change("liturgy:2026-12-30:gospel");
    cut.Find("[data-bo-regen-submit=\"true\"]").Click();

    Assert.NotNull(regeneratedRequest);
    Assert.Equal("liturgy:2026-12-30:gospel", regeneratedRequest!.ResourceKey);
    Assert.Contains("re-gerada com sucesso", cut.Find("[data-bo-audio-success=\"true\"]").TextContent, StringComparison.Ordinal);
  }

  private static void RegisterBackofficeServices(
    BunitContext ctx,
    FakeBackofficeSessionStore store,
    FakeBackofficeApiClient api)
  {
    var refresher = FakeBackofficeSessionStore.CreateRefresher(store);
    var session = new BackofficeSessionService(store, api, refresher);

    ctx.Services.AddSingleton<IBackofficeSessionStore>(store);
    ctx.Services.AddSingleton<IBackofficeApiClient>(api);
    ctx.Services.AddSingleton(refresher);
    ctx.Services.AddSingleton(session);
  }

  private static AdminAudioMetricsModel BuildSampleMetrics() =>
    new(
      MonthStartUtc: new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
      MonthEndUtc: new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero),
      LiturgyReadyTracks: 12,
      BibleReadyTracks: 7,
      FreeSampleReadyTracks: 1,
      FailedTracks: 0,
      TotalCachedBytes: 12_582_912,
      MonthlySynthesizedCharacters: 42_500,
      MonthlyCharacterBudget: 500_000,
      MonthlyBudgetUsagePercent: 8.5d,
      MonthlyEstimatedCostUsd: 9.35m,
      MonthlyTotalRequests: 160,
      MonthlyCacheHits: 140,
      MonthlyCacheMisses: 20,
      CacheHitRatePercent: 87.5d,
      TodayDateKey: "2026-12-30",
      TodayLiturgyReadyTracks: 3,
      TodayLiturgySections: ["first-reading", "gospel", "psalm"],
      TodayPrewarmStatus: "Pronto",
      LastDailyPrewarmAtUtc: new DateTimeOffset(2026, 12, 30, 6, 0, 0, TimeSpan.Zero),
      RecentTracks:
      [
        new AdminAudioTrackItemModel(
          Guid.NewGuid(),
          "LiturgySection",
          "liturgy:2026-12-30:gospel",
          "Ready",
          1150,
          520_000,
          82,
          null,
          new DateTimeOffset(2026, 12, 30, 6, 0, 0, TimeSpan.Zero),
          new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero))
      ]);
}
