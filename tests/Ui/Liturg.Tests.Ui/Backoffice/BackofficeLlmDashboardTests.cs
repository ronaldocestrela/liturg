using Bunit;
using Liturg.Backoffice.Components.Pages;
using Liturg.Backoffice.Contracts;
using Liturg.Backoffice.Services;
using Liturg.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Ui.Backoffice;

/// <summary>
/// Testes de interface (<c>bUnit</c>) do Dashboard de consumo, custos e anomalias de LLM (<c>/llm</c>).
/// </summary>
public sealed class BackofficeLlmDashboardTests
{
  [Fact]
  public void Renderiza_KPIs_formatados_serie_temporal_tabelas_e_exporta_csv()
  {
    using var ctx = new BunitContext();
    var clock = new FakeBackofficeClock();
    var download = new FakeBackofficeFileDownloadService();
    var userId = Guid.NewGuid();

    var api = new FakeBackofficeApiClient
    {
      OnGetLlmOverview = () => Result.Success(new AdminLlmOverviewModel(
        clock.UtcNow.AddDays(-30),
        clock.UtcNow,
        TotalRequests: 1420,
        TotalEstimatedCostUsd: 18.75m,
        InputTokens: 900_000,
        OutputTokens: 300_000,
        EmbeddingTokens: 45_000,
        TotalTokens: 1_245_000,
        RequestsByOutcome: new Dictionary<string, int> { ["completed"] = 1400, ["rejected_injection"] = 12 },
        AbstentionCount: 70,
        AbstentionRate: 0.05,
        PromptInjectionBlockedCount: 12,
        ProviderErrorCount: 8,
        AnomalyEventCount: 20,
        AvgRetrievalMs: 95,
        P95RetrievalMs: 210,
        AvgTtftMs: 410,
        P95TtftMs: 890)),
      OnGetLlmTimeseries = g => Result.Success(new AdminLlmTimeseriesModel(
        clock.UtcNow.AddDays(-30),
        clock.UtcNow,
        g,
        [new AdminLlmTimeseriesBucketModel(clock.UtcNow.AddDays(-1), 120, 118, 2, 110_000, 1.45m)])),
      OnGetLlmByModel = () => Result.Success(new AdminLlmByModelModel(
        clock.UtcNow.AddDays(-30),
        clock.UtcNow,
        [new AdminLlmByModelItemModel("OpenAI", "gpt-4o-mini", "text-embedding-3-small", 1420, 1400, 8, 900_000, 300_000, 45_000, 1_245_000, 18.75m, 1150)])),
      OnGetLlmTopUsers = () => Result.Success(new AdminLlmTopUsersModel(
        clock.UtcNow.AddDays(-30),
        clock.UtcNow,
        20,
        [new AdminLlmTopUserItemModel(userId, "fiel@liturg.app", "Fiel Assinante", 90, 85, 420_000, 4.20m, 420_000, 500_000, 84.0)])),
      OnListLlmAnomalies = () => Result.Success(new AdminLlmAnomaliesPageModel(
        clock.UtcNow.AddDays(-30),
        clock.UtcNow,
        [new AdminLlmAnomalyItemModel(Guid.NewGuid(), clock.UtcNow.AddHours(-2), userId, null, "OpenAI", "gpt-4o-mini", 0, 0m, 50, null, 55, "rejected_injection", "prompt_injection", "GUARDRAIL_01")],
        1, 20, 1)),
      OnExportCsv = () => Result.Success(new BackofficeCsvExportFile("llm-2026.csv", "text/csv; charset=utf-8", "Id,Cost\n1,18.75\n"u8.ToArray()))
    };

    ctx.Services.AddSingleton<IBackofficeClock>(clock);
    ctx.Services.AddSingleton<IBackofficeApiClient>(api);
    ctx.Services.AddSingleton<BackofficeDateRangeState>();
    ctx.Services.AddSingleton<IBackofficeFileDownloadService>(download);

    var cut = ctx.Render<LlmDashboard>();

    Assert.Equal("$18.75", cut.Find("[data-bo-kpi-cost=\"true\"]").TextContent.Trim());
    Assert.Equal("1.245.000", cut.Find("[data-bo-kpi-tokens=\"true\"]").TextContent.Trim());
    Assert.Equal("12", cut.Find("[data-bo-kpi-guardrails=\"true\"]").TextContent.Trim());
    Assert.Equal("890 ms", cut.Find("[data-bo-kpi-ttft=\"true\"]").TextContent.Trim());
    Assert.NotNull(cut.Find("[data-bo-timeseries-chart=\"true\"] svg"));
    Assert.Contains("gpt-4o-mini", cut.Find("[data-bo-by-model-table=\"true\"]").TextContent, StringComparison.Ordinal);
    Assert.Contains("fiel@liturg.app", cut.Find("[data-bo-top-users-table=\"true\"]").TextContent, StringComparison.Ordinal);
    Assert.Contains("Prompt injection", cut.Find("[data-bo-anomalies-table=\"true\"]").TextContent, StringComparison.Ordinal);

    cut.Find("[data-bo-export-csv=\"true\"]").Click();
    Assert.Single(download.DownloadedFiles);
    Assert.Equal("llm-2026.csv", download.DownloadedFiles[0].FileName);
  }

  [Fact]
  public void Exibe_banner_de_ProblemDetails_quando_overview_falha()
  {
    using var ctx = new BunitContext();
    var clock = new FakeBackofficeClock();
    var api = new FakeBackofficeApiClient
    {
      OnGetLlmOverview = () => Result.Failure<AdminLlmOverviewModel>(
        new Error("Backoffice.Llm.WindowExceeded", "A janela máxima permitida é de 366 dias.", ErrorType.Validation))
    };

    ctx.Services.AddSingleton<IBackofficeClock>(clock);
    ctx.Services.AddSingleton<IBackofficeApiClient>(api);
    ctx.Services.AddSingleton<BackofficeDateRangeState>();
    ctx.Services.AddSingleton<IBackofficeFileDownloadService>(new FakeBackofficeFileDownloadService());

    var cut = ctx.Render<LlmDashboard>();

    var banner = cut.Find("[data-bo-problem-banner=\"true\"]");
    Assert.Contains("A janela máxima permitida é de 366 dias.", banner.TextContent, StringComparison.Ordinal);
  }
}
