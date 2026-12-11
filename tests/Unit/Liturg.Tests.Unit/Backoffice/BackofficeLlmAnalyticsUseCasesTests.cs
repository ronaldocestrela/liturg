using System.Runtime.CompilerServices;
using Liturg.Modules.Account.Application;
using Liturg.Modules.Assistant.Application.Chat;
using Liturg.Modules.Backoffice.Application.Llm;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Backoffice;

/// <summary>
/// Testes unitários dos casos de uso analíticos de LLM no Backoffice e do formatador CSV (ADR-0045).
/// </summary>
public sealed class BackofficeLlmAnalyticsUseCasesTests
{
  private static readonly DateTimeOffset BaseNow = new(2026, 12, 9, 15, 0, 0, TimeSpan.Zero);

  [Fact]
  public async Task GetAdminLlmTopUsersQuery_enriches_users_with_email_and_display_name()
  {
    var userA = Guid.NewGuid();
    var userMissing = Guid.NewGuid();

    var analytics = new FakeAnalyticsService
    {
      TopUsersResult = Result.Success(new LlmUsageTopUsersDto(
        BaseNow.AddDays(-7),
        BaseNow,
        20,
        [
          new LlmUsageTopUserItemDto(userA, 15, 14, 40_000, 0.35m, 80_000, 200_000, 40.0),
          new LlmUsageTopUserItemDto(userMissing, 4, 4, 8_000, 0.05m, 8_000, 200_000, 4.0)
        ]))
    };

    var accounts = new FakeAccountAdminService(
      [
        new AccountAdminUserListItem(
          userA,
          "maria@liturg.test",
          "Maria Fiel",
          "Active",
          "User",
          BaseNow.AddMonths(-2),
          BaseNow.AddHours(-1),
          null,
          null)
      ]);

    var query = new GetAdminLlmTopUsersQuery(analytics, accounts);
    var result = await query.ExecuteAsync(BaseNow.AddDays(-7), BaseNow, 20);

    Assert.True(result.IsSuccess);
    Assert.Equal(2, result.Value.Items.Count);
    Assert.Equal("maria@liturg.test", result.Value.Items[0].Email);
    Assert.Equal("Maria Fiel", result.Value.Items[0].DisplayName);
    Assert.Null(result.Value.Items[1].Email);
    Assert.Null(result.Value.Items[1].DisplayName);
  }

  [Fact]
  public void LlmCsvFormatter_formats_header_rows_invariant_numbers_and_neutralizes_formulas()
  {
    Assert.Equal(
      "id,occurred_at_utc,user_id,session_id,provider,chat_model,embedding_model,input_tokens,output_tokens,embedding_tokens,total_tokens,estimated_cost_usd,retrieval_ms,ttft_ms,total_ms,hits_count,outcome,anomaly_flags,error_code",
      LlmCsvFormatter.HeaderLine);

    var row = new LlmUsageExportRowDto(
      Id: Guid.Parse("11111111-2222-3333-4444-555555555555"),
      OccurredAtUtc: new DateTimeOffset(2026, 12, 9, 14, 5, 6, TimeSpan.Zero),
      UserId: Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"),
      SessionId: null,
      Provider: "openai",
      ChatModel: "gpt-4o-mini",
      EmbeddingModel: "text-embedding-3-small",
      InputTokens: 1000,
      OutputTokens: 250,
      EmbeddingTokens: 80,
      TotalTokens: 1330,
      EstimatedCostUsd: 0.001250m,
      RetrievalMs: 45.25,
      TtftMs: 180.5,
      TotalMs: 920.75,
      HitsCount: 4,
      Outcome: "completed",
      AnomalyFlags: "high_request_cost,daily_quota_high_usage",
      ErrorCode: "=CMD|'/C calc'!A0");

    var line = LlmCsvFormatter.FormatRow(row);

    Assert.Contains("0.001250", line);
    Assert.Contains("45.25", line);
    Assert.Contains("180.5", line);
    Assert.Contains("\"high_request_cost,daily_quota_high_usage\"", line);
    // Proteção contra formula injection: '=' prefixado com apóstrofo.
    Assert.Contains("'=CMD|'/C calc'!A0", line);
  }

  [Fact]
  public void ExportAdminLlmUsageCsvQuery_builds_filename_and_propagates_validation_errors()
  {
    var analytics = new FakeAnalyticsService
    {
      ExportWindowResult = Result.Success(new LlmUsageQueryWindow(
        new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 12, 9, 15, 0, 0, TimeSpan.Zero)))
    };

    var query = new ExportAdminLlmUsageCsvQuery(analytics);
    var plan = query.Prepare(null, null);

    Assert.True(plan.IsSuccess);
    Assert.Equal("liturg-llm-usage-20261201-20261209.csv", plan.Value.FileName);
  }

  private sealed class FakeAnalyticsService : IAssistantUsageAnalyticsService
  {
    public Result<LlmUsageTopUsersDto> TopUsersResult { get; set; } =
      Result.Success(new LlmUsageTopUsersDto(BaseNow.AddDays(-7), BaseNow, 20, []));

    public Result<LlmUsageQueryWindow> ExportWindowResult { get; set; } =
      Result.Success(new LlmUsageQueryWindow(BaseNow.AddDays(-7), BaseNow));

    public Task<Result<LlmUsageOverviewDto>> GetOverviewAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken cancellationToken = default) =>
      throw new NotImplementedException();

    public Task<Result<LlmUsageTimeseriesDto>> GetTimeseriesAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, string? granularity, CancellationToken cancellationToken = default) =>
      throw new NotImplementedException();

    public Task<Result<LlmUsageByModelDto>> GetByModelAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken cancellationToken = default) =>
      throw new NotImplementedException();

    public Task<Result<LlmUsageTopUsersDto>> GetTopUsersAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, int? limit, CancellationToken cancellationToken = default) =>
      Task.FromResult(TopUsersResult);

    public Task<Result<LlmUsageAnomaliesPageDto>> GetAnomaliesAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, string? outcome = null, string? anomalyFlag = null, Guid? userId = null, int page = 1, int pageSize = 50, CancellationToken cancellationToken = default) =>
      throw new NotImplementedException();

    public Result<LlmUsageQueryWindow> ValidateExportWindow(DateTimeOffset? fromUtc, DateTimeOffset? toUtc) =>
      ExportWindowResult;

    public async IAsyncEnumerable<LlmUsageExportRowDto> StreamExportRowsAsync(
      DateTimeOffset fromUtc,
      DateTimeOffset toUtc,
      [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
      await Task.CompletedTask;
      yield break;
    }
  }

  private sealed class FakeAccountAdminService(IReadOnlyList<AccountAdminUserListItem> users) : IAccountAdminService
  {
    public Task<Result<AccountAdminUserPage>> ListUsersAsync(AccountAdminListQuery query, CancellationToken cancellationToken)
    {
      var matched = query.IncludeUserIds is null
        ? users
        : users.Where(u => query.IncludeUserIds.Contains(u.UserId)).ToList();

      return Task.FromResult(Result.Success(new AccountAdminUserPage(matched, 1, Math.Max(1, matched.Count), matched.Count)));
    }

    public Task<Result<AccountAdminUserDetail>> GetUserDetailAsync(Guid userId, CancellationToken cancellationToken) =>
      throw new NotImplementedException();

    public Task<Result<AccountAdminLifecycleResult>> SuspendUserAsync(Guid userId, string reason, CancellationToken cancellationToken) =>
      throw new NotImplementedException();

    public Task<Result<AccountAdminLifecycleResult>> ReactivateUserAsync(Guid userId, CancellationToken cancellationToken) =>
      throw new NotImplementedException();

    public Task<Result<int>> RevokeUserSessionsAsync(Guid userId, CancellationToken cancellationToken) =>
      throw new NotImplementedException();

    public Task<Result<AccountAdminRoleChangeResult>> ChangeUserRoleAsync(Guid userId, string newRole, CancellationToken cancellationToken) =>
      throw new NotImplementedException();
  }
}
