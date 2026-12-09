using System.Collections.Concurrent;
using Liturg.Modules.Account.Domain;

namespace Liturg.Tests.Unit.Account;

/// <summary>
/// Repositório em memória para testes de Account.
/// </summary>
public sealed class FakeAccountRepository : IAccountRepository
{
  private readonly ConcurrentDictionary<string, AccountUser> _byEmail = new(StringComparer.Ordinal);
  private readonly ConcurrentDictionary<Guid, AccountUser> _byId = new();
  private readonly ConcurrentDictionary<string, Guid> _refresh = new(StringComparer.Ordinal);
  private readonly ConcurrentDictionary<string, (ExternalProvider Provider, string Subject, Guid UserId)> _externals = new();

  private readonly ConcurrentDictionary<Guid, FavoriteSnapshot> _favorites = new();
  private readonly ConcurrentDictionary<Guid, PreferenceSnapshot> _prefs = new();
  private readonly ConcurrentDictionary<string, RosaryProgressSnapshot> _progress = new(StringComparer.Ordinal);
  private readonly ConcurrentDictionary<Guid, RosaryCompletionLog> _completions = new();
  private readonly ConcurrentDictionary<Guid, DevotionalActivityLog> _activities = new();

  /// <inheritdoc />
  public Task<AccountUser?> FindByEmailAsync(string email, CancellationToken cancellationToken) =>
    Task.FromResult(_byEmail.TryGetValue(email, out var user) ? user : null);

  /// <inheritdoc />
  public Task<AccountUser?> FindByIdAsync(Guid userId, CancellationToken cancellationToken) =>
    Task.FromResult(_byId.TryGetValue(userId, out var user) ? user : null);

  /// <inheritdoc />
  public Task<AccountUser> CreateUserAsync(
    string email,
    string displayName,
    string? passwordHash,
    CancellationToken cancellationToken)
  {
    var nowUtc = DateTimeOffset.UtcNow;
    var user = new AccountUser(
      Guid.NewGuid(),
      email,
      displayName,
      passwordHash,
      CreatedAtUtc: nowUtc,
      LastLoginAtUtc: nowUtc);
    _byEmail[email] = user;
    _byId[user.Id] = user;
    _favorites[user.Id] = new FavoriteSnapshot(0, []);
    _prefs[user.Id] = new PreferenceSnapshot(0, "pergaminho", 1.0m);
    _completions[user.Id] = new RosaryCompletionLog(0, []);
    _activities[user.Id] = new DevotionalActivityLog(0, []);
    return Task.FromResult(user);
  }

  /// <inheritdoc />
  public Task UpdateUserAsync(AccountUser user, CancellationToken cancellationToken)
  {
    _byId[user.Id] = user;
    _byEmail[user.Email] = user;
    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public Task UpdateLastLoginAsync(Guid userId, DateTimeOffset loginAtUtc, CancellationToken cancellationToken)
  {
    if (_byId.TryGetValue(userId, out var user))
    {
      var updated = user.RecordLogin(loginAtUtc);
      _byId[userId] = updated;
      _byEmail[updated.Email] = updated;
    }

    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public Task<AccountStatus?> GetAccountStatusAsync(Guid userId, CancellationToken cancellationToken) =>
    Task.FromResult(_byId.TryGetValue(userId, out var user) ? (AccountStatus?)user.Status : null);

  /// <inheritdoc />
  public Task<int> RevokeAllRefreshTokensAsync(Guid userId, CancellationToken cancellationToken)
  {
    var keysToRemove = _refresh
      .Where(kv => kv.Value == userId)
      .Select(kv => kv.Key)
      .ToList();

    var removed = 0;
    foreach (var key in keysToRemove)
    {
      if (_refresh.TryRemove(key, out _))
      {
        removed++;
      }
    }

    return Task.FromResult(removed);
  }

  /// <inheritdoc />
  public Task LinkExternalAsync(
    Guid userId,
    ExternalProvider provider,
    string providerSubject,
    CancellationToken cancellationToken)
  {
    _externals[$"{(int)provider}:{providerSubject}"] = (provider, providerSubject, userId);
    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public async Task<AccountUser?> FindByExternalAsync(
    ExternalProvider provider,
    string providerSubject,
    CancellationToken cancellationToken)
  {
    if (!_externals.TryGetValue($"{(int)provider}:{providerSubject}", out var link))
    {
      return null;
    }

    return await FindByIdAsync(link.UserId, cancellationToken);
  }

  /// <inheritdoc />
  public Task StoreRefreshTokenAsync(
    Guid userId,
    string tokenHash,
    DateTimeOffset expiresAt,
    CancellationToken cancellationToken)
  {
    _refresh[tokenHash] = userId;
    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public Task<bool> RevokeRefreshTokenAsync(string tokenHash, CancellationToken cancellationToken) =>
    Task.FromResult(_refresh.TryRemove(tokenHash, out _));

  /// <inheritdoc />
  public Task<Guid?> FindUserIdByRefreshHashAsync(
    string tokenHash,
    DateTimeOffset now,
    CancellationToken cancellationToken) =>
    Task.FromResult(_refresh.TryGetValue(tokenHash, out var id) ? (Guid?)id : null);

  /// <inheritdoc />
  public Task<FavoriteSnapshot> GetFavoritesAsync(Guid userId, CancellationToken cancellationToken) =>
    Task.FromResult(_favorites[userId]);

  /// <inheritdoc />
  public Task<FavoriteSnapshot> SaveFavoritesAsync(
    Guid userId,
    long newVersion,
    IReadOnlyList<string> prayerIds,
    CancellationToken cancellationToken)
  {
    var snap = new FavoriteSnapshot(newVersion, prayerIds);
    _favorites[userId] = snap;
    return Task.FromResult(snap);
  }

  /// <inheritdoc />
  public Task<PreferenceSnapshot> GetPreferencesAsync(Guid userId, CancellationToken cancellationToken) =>
    Task.FromResult(_prefs[userId]);

  /// <inheritdoc />
  public Task<PreferenceSnapshot> SavePreferencesAsync(
    Guid userId,
    long newVersion,
    string appearance,
    decimal readingScale,
    CancellationToken cancellationToken)
  {
    var snap = new PreferenceSnapshot(newVersion, appearance, readingScale);
    _prefs[userId] = snap;
    return Task.FromResult(snap);
  }

  /// <inheritdoc />
  public Task<RosaryProgressSnapshot> GetRosaryProgressAsync(
    Guid userId,
    string rosaryKind,
    string mysterySet,
    CancellationToken cancellationToken)
  {
    var key = $"{userId}:{rosaryKind}:{mysterySet}";
    if (!_progress.TryGetValue(key, out var snap))
    {
      snap = new RosaryProgressSnapshot(0, rosaryKind, mysterySet, 0, false);
      _progress[key] = snap;
    }

    return Task.FromResult(snap);
  }

  /// <inheritdoc />
  public Task<RosaryProgressSnapshot> SaveRosaryProgressAsync(
    Guid userId,
    long newVersion,
    string rosaryKind,
    string mysterySet,
    int stepIndex,
    bool isCompleted,
    CancellationToken cancellationToken)
  {
    var key = $"{userId}:{rosaryKind}:{mysterySet}";
    var snap = new RosaryProgressSnapshot(newVersion, rosaryKind, mysterySet, stepIndex, isCompleted);
    _progress[key] = snap;
    return Task.FromResult(snap);
  }

  /// <inheritdoc />
  public Task<RosaryCompletionLog> GetCompletionLogAsync(Guid userId, CancellationToken cancellationToken) =>
    Task.FromResult(_completions[userId]);

  /// <inheritdoc />
  public Task<RosaryCompletionLog> SaveCompletionLogAsync(
    Guid userId,
    long newVersion,
    IReadOnlyList<RosaryCompletionEntry> entries,
    CancellationToken cancellationToken)
  {
    var log = new RosaryCompletionLog(newVersion, entries);
    _completions[userId] = log;
    return Task.FromResult(log);
  }

  /// <inheritdoc />
  public Task<DevotionalActivityLog> GetActivityLogAsync(Guid userId, CancellationToken cancellationToken) =>
    Task.FromResult(_activities[userId]);

  /// <inheritdoc />
  public Task<DevotionalActivityLog> SaveActivityLogAsync(
    Guid userId,
    long newVersion,
    IReadOnlyList<DevotionalActivityEntry> entries,
    CancellationToken cancellationToken)
  {
    var log = new DevotionalActivityLog(newVersion, entries);
    _activities[userId] = log;
    return Task.FromResult(log);
  }

  /// <inheritdoc />
  public Task<AccountUserPageResult> QueryUsersAsync(
    AccountUserSearchFilter filter,
    CancellationToken cancellationToken)
  {
    IEnumerable<AccountUser> query = _byId.Values;

    if (!string.IsNullOrWhiteSpace(filter.Search))
    {
      var term = filter.Search.Trim();
      query = query.Where(u =>
        u.Email.Contains(term, StringComparison.OrdinalIgnoreCase)
        || u.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    if (filter.Status.HasValue)
    {
      query = query.Where(u => u.Status == filter.Status.Value);
    }

    if (filter.Role.HasValue)
    {
      query = query.Where(u => u.Role == filter.Role.Value);
    }

    if (filter.CreatedFromUtc.HasValue)
    {
      query = query.Where(u => u.CreatedAtUtc >= filter.CreatedFromUtc.Value);
    }

    if (filter.CreatedToUtc.HasValue)
    {
      query = query.Where(u => u.CreatedAtUtc <= filter.CreatedToUtc.Value);
    }

    if (filter.IncludeUserIds is not null)
    {
      var set = filter.IncludeUserIds.ToHashSet();
      query = query.Where(u => set.Contains(u.Id));
    }

    if (filter.ExcludeUserIds is { Count: > 0 })
    {
      var set = filter.ExcludeUserIds.ToHashSet();
      query = query.Where(u => !set.Contains(u.Id));
    }

    var ordered = query
      .OrderByDescending(u => u.CreatedAtUtc)
      .ThenBy(u => u.Email, StringComparer.Ordinal)
      .ToList();

    var page = ordered
      .Skip((filter.Page - 1) * filter.PageSize)
      .Take(filter.PageSize)
      .ToList();

    return Task.FromResult(new AccountUserPageResult(page, ordered.Count));
  }

  /// <inheritdoc />
  public Task<AccountOperationalSummary?> GetOperationalSummaryAsync(
    Guid userId,
    DateTimeOffset nowUtc,
    CancellationToken cancellationToken)
  {
    if (!_byId.TryGetValue(userId, out var user))
    {
      return Task.FromResult<AccountOperationalSummary?>(null);
    }

    var providers = _externals.Values
      .Where(e => e.UserId == userId)
      .Select(e => e.Provider)
      .Distinct()
      .ToList();

    var activeRefresh = _refresh.Values.Count(id => id == userId);
    var favCount = _favorites.TryGetValue(userId, out var fav) ? fav.PrayerIds.Count : 0;
    var compCount = _completions.TryGetValue(userId, out var comp) ? comp.Entries.Count : 0;
    var actCount = _activities.TryGetValue(userId, out var act) ? act.Entries.Count : 0;

    return Task.FromResult<AccountOperationalSummary?>(
      new AccountOperationalSummary(user, providers, activeRefresh, favCount, compCount, actCount));
  }

  /// <inheritdoc />
  public Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken) =>
    Task.FromResult(_byId.Values.Count(u => u.Role == AccountRole.Admin && u.Status == AccountStatus.Active));
}