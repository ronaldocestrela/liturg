using Liturg.Backoffice.Contracts;
using Liturg.Backoffice.Services;
using Liturg.SharedKernel;
using Microsoft.Extensions.Configuration;

namespace Liturg.Tests.Ui.Backoffice;

/// <summary>
/// Dublês de teste para serviços do Backoffice em testes <c>bUnit</c>.
/// </summary>
internal sealed class FakeBackofficeClock(DateTimeOffset? now = null) : IBackofficeClock
{
  public DateTimeOffset UtcNow { get; set; } = now ?? new DateTimeOffset(2026, 12, 9, 15, 0, 0, TimeSpan.Zero);
}

internal sealed class FakeBackofficeSessionStore : IBackofficeSessionStore
{
  public bool IsAuthenticated => !string.IsNullOrWhiteSpace(AccessToken) && Operator is not null;
  public bool IsInitialized { get; private set; } = true;
  public string? AccessToken { get; private set; }
  public string? RefreshToken { get; private set; }
  public BackofficeOperatorModel? Operator { get; private set; }
  public event Action? Changed;

  public void SignInAs(string role, Guid? userId = null, string email = "operador@liturg.app", string name = "Operador")
  {
    AccessToken = "jwt-test";
    RefreshToken = "refresh-test";
    Operator = new BackofficeOperatorModel(userId ?? Guid.NewGuid(), email, name, role);
    IsInitialized = true;
  }

  public Task InitializeAsync(CancellationToken ct = default)
  {
    IsInitialized = true;
    return Task.CompletedTask;
  }

  public Task SaveAsync(BackofficeSessionModel session, CancellationToken ct = default)
  {
    AccessToken = session.AccessToken;
    RefreshToken = session.RefreshToken;
    Operator = session.Operator;
    IsInitialized = true;
    Changed?.Invoke();
    return Task.CompletedTask;
  }

  public Task UpdateOperatorAsync(BackofficeOperatorModel operatorProfile, CancellationToken ct = default)
  {
    Operator = operatorProfile;
    Changed?.Invoke();
    return Task.CompletedTask;
  }

  public Task ClearAsync(CancellationToken ct = default)
  {
    AccessToken = null;
    RefreshToken = null;
    Operator = null;
    Changed?.Invoke();
    return Task.CompletedTask;
  }

  public static BackofficeSessionRefresher CreateRefresher(IBackofficeSessionStore store)
  {
    var config = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { ["Api:BaseUrl"] = "http://localhost:5001" })
      .Build();
    return new BackofficeSessionRefresher(store, config);
  }
}

internal sealed class FakeBackofficeFileDownloadService : IBackofficeFileDownloadService
{
  public List<BackofficeCsvExportFile> DownloadedFiles { get; } = [];

  public Task DownloadAsync(BackofficeCsvExportFile file, CancellationToken ct = default)
  {
    DownloadedFiles.Add(file);
    return Task.CompletedTask;
  }
}

internal sealed class FakeBackofficeApiClient : IBackofficeApiClient
{
  public Func<string, string, Result<BackofficeSessionModel>>? OnLogin { get; set; }
  public Func<Result<BackofficeOperatorModel>>? OnGetMe { get; set; }
  public Func<AdminUsersQueryFilter, Result<AdminUserListPageModel>>? OnListUsers { get; set; }
  public Func<Guid, Result<AdminUser360Model>>? OnGetUserDetail { get; set; }
  public Func<Guid, string, Result<AdminUserLifecycleModel>>? OnSuspendUser { get; set; }
  public Func<Guid, string, Result<AdminUserLifecycleModel>>? OnReactivateUser { get; set; }
  public Func<Guid, string, Result<AdminUserSessionsRevokedModel>>? OnRevokeSessions { get; set; }
  public Func<Guid, string, string, Result<AdminUserRoleChangedModel>>? OnChangeRole { get; set; }
  public Func<Guid, AdminSubscriptionOverrideRequest, Result<AdminSubscriptionSummaryModel>>? OnOverrideSubscription { get; set; }
  public Func<Guid, string, Result<AdminSubscriptionSummaryModel>>? OnReconcileSubscription { get; set; }
  public Func<Guid, AdminLlmQuotaOverrideRequest, Result<AdminUserAssistantQuotaModel>>? OnSetQuota { get; set; }
  public Func<AdminAuditLogsQueryFilter, Result<AdminAuditLogPageModel>>? OnListAuditLogs { get; set; }
  public Func<Result<AdminLlmOverviewModel>>? OnGetLlmOverview { get; set; }
  public Func<string, Result<AdminLlmTimeseriesModel>>? OnGetLlmTimeseries { get; set; }
  public Func<Result<AdminLlmByModelModel>>? OnGetLlmByModel { get; set; }
  public Func<Result<AdminLlmTopUsersModel>>? OnGetLlmTopUsers { get; set; }
  public Func<Result<AdminLlmAnomaliesPageModel>>? OnListLlmAnomalies { get; set; }
  public Func<Result<BackofficeCsvExportFile>>? OnExportCsv { get; set; }
  public Func<Result<AdminAudioMetricsModel>>? OnGetAudioMetrics { get; set; }
  public Func<AdminAudioRegenerateRequest, Result<AdminAudioTrackResultModel>>? OnRegenerateAudioTrack { get; set; }
  public Func<string?, Result<AdminAudioPrewarmReportModel>>? OnPrewarmLiturgyAudio { get; set; }

  public Task<Result<BackofficeSessionModel>> LoginAsync(string email, string password, CancellationToken ct = default) =>
    Task.FromResult(OnLogin?.Invoke(email, password) ?? Result.Failure<BackofficeSessionModel>(new Error("Test.Unconfigured", "Login não configurado.", ErrorType.ExternalFailure)));

  public Task<Result> LogoutAsync(string refreshToken, CancellationToken ct = default) =>
    Task.FromResult(Result.Success());

  public Task<Result<BackofficeOperatorModel>> GetMeAsync(CancellationToken ct = default) =>
    Task.FromResult(OnGetMe?.Invoke() ?? Result.Failure<BackofficeOperatorModel>(new Error("Test.Unconfigured", "Me não configurado.", ErrorType.Unauthorized)));

  public Task<Result<AdminUserListPageModel>> ListUsersAsync(AdminUsersQueryFilter filter, CancellationToken ct = default) =>
    Task.FromResult(OnListUsers?.Invoke(filter) ?? Result.Success(new AdminUserListPageModel([], filter.Page, filter.PageSize, 0)));

  public Task<Result<AdminUser360Model>> GetUserDetailAsync(Guid userId, CancellationToken ct = default) =>
    Task.FromResult(OnGetUserDetail?.Invoke(userId) ?? Result.Failure<AdminUser360Model>(new Error("Test.NotFound", "Usuário não encontrado.", ErrorType.NotFound)));

  public Task<Result<AdminUserLifecycleModel>> SuspendUserAsync(Guid userId, string reason, CancellationToken ct = default) =>
    Task.FromResult(OnSuspendUser?.Invoke(userId, reason) ?? Result.Success(new AdminUserLifecycleModel(userId, "u@liturg.app", "Suspended", DateTimeOffset.UtcNow, reason, 2)));

  public Task<Result<AdminUserLifecycleModel>> ReactivateUserAsync(Guid userId, string reason, CancellationToken ct = default) =>
    Task.FromResult(OnReactivateUser?.Invoke(userId, reason) ?? Result.Success(new AdminUserLifecycleModel(userId, "u@liturg.app", "Active", null, null, 0)));

  public Task<Result<AdminUserSessionsRevokedModel>> RevokeUserSessionsAsync(Guid userId, string reason, CancellationToken ct = default) =>
    Task.FromResult(OnRevokeSessions?.Invoke(userId, reason) ?? Result.Success(new AdminUserSessionsRevokedModel(userId, 2, 0)));

  public Task<Result<AdminUserRoleChangedModel>> ChangeUserRoleAsync(Guid userId, string role, string reason, CancellationToken ct = default) =>
    Task.FromResult(OnChangeRole?.Invoke(userId, role, reason) ?? Result.Success(new AdminUserRoleChangedModel(userId, "u@liturg.app", "User", role)));

  public Task<Result<AdminSubscriptionSummaryModel>> OverrideUserSubscriptionAsync(Guid userId, AdminSubscriptionOverrideRequest request, CancellationToken ct = default) =>
    Task.FromResult(OnOverrideSubscription?.Invoke(userId, request) ?? Result.Success(new AdminSubscriptionSummaryModel(Guid.NewGuid(), true, request.PlanCode ?? "manual_courtesy", request.Status, "Manual", "manual-1", request.CurrentPeriodEndUtc ?? DateTimeOffset.UtcNow.AddDays(30), DateTimeOffset.UtcNow)));

  public Task<Result<AdminSubscriptionSummaryModel>> ReconcileUserSubscriptionAsync(Guid userId, string reason, CancellationToken ct = default) =>
    Task.FromResult(OnReconcileSubscription?.Invoke(userId, reason) ?? Result.Success(new AdminSubscriptionSummaryModel(Guid.NewGuid(), true, "liturg_mensal", "Active", "Stripe", "sub_123", DateTimeOffset.UtcNow.AddDays(30), DateTimeOffset.UtcNow)));

  public Task<Result<AdminUserAssistantQuotaModel>> SetUserLlmQuotaAsync(Guid userId, AdminLlmQuotaOverrideRequest request, CancellationToken ct = default) =>
    Task.FromResult(OnSetQuota?.Invoke(userId, request) ?? Result.Success(new AdminUserAssistantQuotaModel(userId, 2, 1, 1000, 0.01m, 30, 500_000, request.DailyMessageQuota ?? 30, request.MonthlyTokenQuota ?? 500_000, null)));

  public Task<Result<AdminAuditLogPageModel>> ListAuditLogsAsync(AdminAuditLogsQueryFilter filter, CancellationToken ct = default) =>
    Task.FromResult(OnListAuditLogs?.Invoke(filter) ?? Result.Success(new AdminAuditLogPageModel([], filter.Page, filter.PageSize, 0)));

  public Task<Result<AdminLlmOverviewModel>> GetLlmOverviewAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken ct = default) =>
    Task.FromResult(OnGetLlmOverview?.Invoke() ?? Result.Success(new AdminLlmOverviewModel(
      fromUtc ?? DateTimeOffset.UtcNow.AddDays(-30),
      toUtc ?? DateTimeOffset.UtcNow,
      0, 0m, 0, 0, 0, 0, new Dictionary<string, int>(), 0, 0, 0, 0, 0, 0, 0, null, null)));

  public Task<Result<AdminLlmTimeseriesModel>> GetLlmTimeseriesAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, string granularity, CancellationToken ct = default) =>
    Task.FromResult(OnGetLlmTimeseries?.Invoke(granularity) ?? Result.Success(new AdminLlmTimeseriesModel(
      fromUtc ?? DateTimeOffset.UtcNow.AddDays(-30),
      toUtc ?? DateTimeOffset.UtcNow,
      granularity,
      [])));

  public Task<Result<AdminLlmByModelModel>> GetLlmByModelAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken ct = default) =>
    Task.FromResult(OnGetLlmByModel?.Invoke() ?? Result.Success(new AdminLlmByModelModel(
      fromUtc ?? DateTimeOffset.UtcNow.AddDays(-30),
      toUtc ?? DateTimeOffset.UtcNow,
      [])));

  public Task<Result<AdminLlmTopUsersModel>> GetLlmTopUsersAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, int limit = 20, CancellationToken ct = default) =>
    Task.FromResult(OnGetLlmTopUsers?.Invoke() ?? Result.Success(new AdminLlmTopUsersModel(
      fromUtc ?? DateTimeOffset.UtcNow.AddDays(-30),
      toUtc ?? DateTimeOffset.UtcNow,
      limit,
      [])));

  public Task<Result<AdminLlmAnomaliesPageModel>> ListLlmAnomaliesAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, string? outcome = null, string? anomalyFlag = null, Guid? userId = null, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
    Task.FromResult(OnListLlmAnomalies?.Invoke() ?? Result.Success(new AdminLlmAnomaliesPageModel(
      fromUtc ?? DateTimeOffset.UtcNow.AddDays(-30),
      toUtc ?? DateTimeOffset.UtcNow,
      [],
      page,
      pageSize,
      0)));

  public Task<Result<BackofficeCsvExportFile>> ExportLlmCsvAsync(DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CancellationToken ct = default) =>
    Task.FromResult(OnExportCsv?.Invoke() ?? Result.Success(new BackofficeCsvExportFile("export.csv", "text/csv; charset=utf-8", "Id\n"u8.ToArray())));

  public Task<Result<AdminAudioMetricsModel>> GetAudioMetricsAsync(CancellationToken ct = default) =>
    Task.FromResult(OnGetAudioMetrics?.Invoke() ?? Result.Success(new AdminAudioMetricsModel(
      DateTimeOffset.UtcNow.AddDays(-15),
      DateTimeOffset.UtcNow.AddDays(15),
      0, 0, 0, 0, 0, 0, 500_000, 0d, 0m, 0, 0, 0, 0d, "2026-12-30", 0, [], "Pendente", null, [])));

  public Task<Result<AdminAudioTrackResultModel>> RegenerateAudioTrackAsync(
    AdminAudioRegenerateRequest request,
    CancellationToken ct = default) =>
    Task.FromResult(OnRegenerateAudioTrack?.Invoke(request) ?? Result.Success(new AdminAudioTrackResultModel(
      Guid.NewGuid(), request.ResourceKey, "Gospel", "Evangelho", "https://media.liturg.test/a.mp3",
      DateTimeOffset.UtcNow.AddMinutes(15), 90, 512_000, "audio/mpeg", false)));

  public Task<Result<AdminAudioPrewarmReportModel>> PrewarmLiturgyAudioAsync(
    string? date,
    CancellationToken ct = default) =>
    Task.FromResult(OnPrewarmLiturgyAudio?.Invoke(date) ?? Result.Success(new AdminAudioPrewarmReportModel(
      date ?? "2026-12-30", 3, 2, 1, 0, [])));
}
