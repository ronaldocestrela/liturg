using System.Text.Json;
using Liturg.Modules.Account.Domain;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Account.Infrastructure.Persistence;

/// <summary>
/// Repositório EF do módulo Account.
/// </summary>
public sealed class SqlAccountRepository(
  AccountDbContext dbContext,
  TimeProvider? timeProvider = null) : IAccountRepository
{
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
  private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

  /// <inheritdoc />
  public async Task<AccountUser?> FindByEmailAsync(string email, CancellationToken cancellationToken)
  {
    var entity = await dbContext.Users.AsNoTracking()
      .FirstOrDefaultAsync(u => u.Email == email, cancellationToken);
    return entity is null ? null : MapUser(entity);
  }

  /// <inheritdoc />
  public async Task<AccountUser?> FindByIdAsync(Guid userId, CancellationToken cancellationToken)
  {
    var entity = await dbContext.Users.AsNoTracking()
      .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
    return entity is null ? null : MapUser(entity);
  }

  /// <inheritdoc />
  public async Task<AccountUser> CreateUserAsync(
    string email,
    string displayName,
    string? passwordHash,
    CancellationToken cancellationToken)
  {
    var id = Guid.NewGuid();
    var nowUtc = _timeProvider.GetUtcNow();
    var entity = new UserEntity
    {
      Id = id,
      Email = email,
      DisplayName = displayName,
      PasswordHash = passwordHash,
      CreatedAtUtc = nowUtc,
      LastLoginAtUtc = nowUtc,
      Status = nameof(AccountStatus.Active),
      Role = nameof(AccountRole.User)
    };

    dbContext.Users.Add(entity);
    await EnsureSyncDocumentsAsync(id, cancellationToken);
    await dbContext.SaveChangesAsync(cancellationToken);
    return MapUser(entity);
  }

  /// <inheritdoc />
  public async Task UpdateUserAsync(AccountUser user, CancellationToken cancellationToken)
  {
    var entity = await dbContext.Users.FirstAsync(u => u.Id == user.Id, cancellationToken);
    entity.DisplayName = user.DisplayName;
    entity.PasswordHash = user.PasswordHash;
    entity.LastLoginAtUtc = user.LastLoginAtUtc;
    entity.Status = user.Status.ToString();
    entity.SuspendedAtUtc = user.SuspendedAtUtc;
    entity.SuspensionReason = user.SuspensionReason;
    entity.Role = user.Role.ToString();
    await dbContext.SaveChangesAsync(cancellationToken);
  }

  /// <inheritdoc />
  public async Task UpdateLastLoginAsync(Guid userId, DateTimeOffset loginAtUtc, CancellationToken cancellationToken)
  {
    await dbContext.Users
      .Where(u => u.Id == userId)
      .ExecuteUpdateAsync(
        setters => setters.SetProperty(u => u.LastLoginAtUtc, loginAtUtc),
        cancellationToken);
  }

  /// <inheritdoc />
  public async Task<AccountStatus?> GetAccountStatusAsync(Guid userId, CancellationToken cancellationToken)
  {
    var rawStatus = await dbContext.Users
      .AsNoTracking()
      .Where(u => u.Id == userId)
      .Select(u => u.Status)
      .FirstOrDefaultAsync(cancellationToken);

    return rawStatus is null ? null : ParseStatus(rawStatus);
  }

  /// <inheritdoc />
  public async Task<int> RevokeAllRefreshTokensAsync(Guid userId, CancellationToken cancellationToken) =>
    await dbContext.RefreshTokens
      .Where(t => t.UserId == userId)
      .ExecuteDeleteAsync(cancellationToken);

  /// <inheritdoc />
  public async Task LinkExternalAsync(
    Guid userId,
    ExternalProvider provider,
    string providerSubject,
    CancellationToken cancellationToken)
  {
    var exists = await dbContext.ExternalLogins
      .AnyAsync(
        e => e.Provider == (int)provider && e.ProviderSubject == providerSubject,
        cancellationToken);
    if (exists)
    {
      return;
    }

    dbContext.ExternalLogins.Add(new ExternalLoginEntity
    {
      UserId = userId,
      Provider = (int)provider,
      ProviderSubject = providerSubject
    });
    await dbContext.SaveChangesAsync(cancellationToken);
  }

  /// <inheritdoc />
  public async Task<AccountUser?> FindByExternalAsync(
    ExternalProvider provider,
    string providerSubject,
    CancellationToken cancellationToken)
  {
    var login = await dbContext.ExternalLogins.AsNoTracking()
      .FirstOrDefaultAsync(
        e => e.Provider == (int)provider && e.ProviderSubject == providerSubject,
        cancellationToken);
    if (login is null)
    {
      return null;
    }

    return await FindByIdAsync(login.UserId, cancellationToken);
  }

  /// <inheritdoc />
  public async Task StoreRefreshTokenAsync(
    Guid userId,
    string tokenHash,
    DateTimeOffset expiresAt,
    CancellationToken cancellationToken)
  {
    dbContext.RefreshTokens.Add(new RefreshTokenEntity
    {
      Id = Guid.NewGuid(),
      UserId = userId,
      TokenHash = tokenHash,
      ExpiresAt = expiresAt
    });
    await dbContext.SaveChangesAsync(cancellationToken);
  }

  /// <inheritdoc />
  public async Task<bool> RevokeRefreshTokenAsync(string tokenHash, CancellationToken cancellationToken)
  {
    var entity = await dbContext.RefreshTokens
      .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);
    if (entity is null)
    {
      return false;
    }

    dbContext.RefreshTokens.Remove(entity);
    await dbContext.SaveChangesAsync(cancellationToken);
    return true;
  }

  /// <inheritdoc />
  public async Task<Guid?> FindUserIdByRefreshHashAsync(
    string tokenHash,
    DateTimeOffset now,
    CancellationToken cancellationToken)
  {
    var entity = await dbContext.RefreshTokens.AsNoTracking()
      .FirstOrDefaultAsync(t => t.TokenHash == tokenHash && t.ExpiresAt > now, cancellationToken);
    return entity?.UserId;
  }

  /// <inheritdoc />
  public async Task<FavoriteSnapshot> GetFavoritesAsync(Guid userId, CancellationToken cancellationToken)
  {
    var doc = await dbContext.FavoriteDocuments.AsNoTracking()
      .FirstOrDefaultAsync(f => f.UserId == userId, cancellationToken);
    if (doc is null)
    {
      await EnsureSyncDocumentsAsync(userId, cancellationToken);
      doc = await dbContext.FavoriteDocuments.AsNoTracking()
        .FirstAsync(f => f.UserId == userId, cancellationToken);
    }

    var ids = JsonSerializer.Deserialize<List<string>>(doc.PrayerIdsJson, JsonOptions) ?? [];
    return new FavoriteSnapshot(doc.Version, ids);
  }

  /// <inheritdoc />
  public async Task<FavoriteSnapshot> SaveFavoritesAsync(
    Guid userId,
    long newVersion,
    IReadOnlyList<string> prayerIds,
    CancellationToken cancellationToken)
  {
    var doc = await dbContext.FavoriteDocuments.FirstAsync(f => f.UserId == userId, cancellationToken);
    doc.Version = newVersion;
    doc.PrayerIdsJson = JsonSerializer.Serialize(prayerIds, JsonOptions);
    await dbContext.SaveChangesAsync(cancellationToken);
    return new FavoriteSnapshot(newVersion, prayerIds);
  }

  /// <inheritdoc />
  public async Task<PreferenceSnapshot> GetPreferencesAsync(Guid userId, CancellationToken cancellationToken)
  {
    var doc = await dbContext.PreferenceDocuments.AsNoTracking()
      .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
    if (doc is null)
    {
      await EnsureSyncDocumentsAsync(userId, cancellationToken);
      doc = await dbContext.PreferenceDocuments.AsNoTracking()
        .FirstAsync(p => p.UserId == userId, cancellationToken);
    }

    return new PreferenceSnapshot(doc.Version, doc.Appearance, doc.ReadingScale);
  }

  /// <inheritdoc />
  public async Task<PreferenceSnapshot> SavePreferencesAsync(
    Guid userId,
    long newVersion,
    string appearance,
    decimal readingScale,
    CancellationToken cancellationToken)
  {
    var doc = await dbContext.PreferenceDocuments.FirstAsync(p => p.UserId == userId, cancellationToken);
    doc.Version = newVersion;
    doc.Appearance = appearance;
    doc.ReadingScale = readingScale;
    await dbContext.SaveChangesAsync(cancellationToken);
    return new PreferenceSnapshot(newVersion, appearance, readingScale);
  }

  /// <inheritdoc />
  public async Task<RosaryProgressSnapshot> GetRosaryProgressAsync(
    Guid userId,
    string rosaryKind,
    string mysterySet,
    CancellationToken cancellationToken)
  {
    var row = await dbContext.RosaryProgress.AsNoTracking()
      .FirstOrDefaultAsync(
        p => p.UserId == userId && p.RosaryKind == rosaryKind && p.MysterySet == mysterySet,
        cancellationToken);
    if (row is null)
    {
      row = new RosaryProgressEntity
      {
        UserId = userId,
        RosaryKind = rosaryKind,
        MysterySet = mysterySet,
        Version = 0,
        StepIndex = 0,
        IsCompleted = false
      };
      dbContext.RosaryProgress.Add(row);
      await dbContext.SaveChangesAsync(cancellationToken);
    }

    return new RosaryProgressSnapshot(
      row.Version,
      row.RosaryKind,
      row.MysterySet,
      row.StepIndex,
      row.IsCompleted);
  }

  /// <inheritdoc />
  public async Task<RosaryProgressSnapshot> SaveRosaryProgressAsync(
    Guid userId,
    long newVersion,
    string rosaryKind,
    string mysterySet,
    int stepIndex,
    bool isCompleted,
    CancellationToken cancellationToken)
  {
    var row = await dbContext.RosaryProgress
      .FirstAsync(
        p => p.UserId == userId && p.RosaryKind == rosaryKind && p.MysterySet == mysterySet,
        cancellationToken);
    row.Version = newVersion;
    row.StepIndex = stepIndex;
    row.IsCompleted = isCompleted;
    await dbContext.SaveChangesAsync(cancellationToken);
    return new RosaryProgressSnapshot(newVersion, rosaryKind, mysterySet, stepIndex, isCompleted);
  }

  /// <inheritdoc />
  public async Task<RosaryCompletionLog> GetCompletionLogAsync(Guid userId, CancellationToken cancellationToken)
  {
    var doc = await dbContext.CompletionLogs.AsNoTracking()
      .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);
    if (doc is null)
    {
      await EnsureSyncDocumentsAsync(userId, cancellationToken);
      doc = await dbContext.CompletionLogs.AsNoTracking()
        .FirstAsync(c => c.UserId == userId, cancellationToken);
    }

    var entries = JsonSerializer.Deserialize<List<RosaryCompletionEntry>>(doc.EntriesJson, JsonOptions) ?? [];
    return new RosaryCompletionLog(doc.Version, entries);
  }

  /// <inheritdoc />
  public async Task<RosaryCompletionLog> SaveCompletionLogAsync(
    Guid userId,
    long newVersion,
    IReadOnlyList<RosaryCompletionEntry> entries,
    CancellationToken cancellationToken)
  {
    var doc = await dbContext.CompletionLogs.FirstAsync(c => c.UserId == userId, cancellationToken);
    doc.Version = newVersion;
    doc.EntriesJson = JsonSerializer.Serialize(entries, JsonOptions);
    await dbContext.SaveChangesAsync(cancellationToken);
    return new RosaryCompletionLog(newVersion, entries);
  }

  /// <inheritdoc />
  public async Task<DevotionalActivityLog> GetActivityLogAsync(Guid userId, CancellationToken cancellationToken)
  {
    var doc = await dbContext.DevotionalActivityLogs.AsNoTracking()
      .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);
    if (doc is null)
    {
      await EnsureSyncDocumentsAsync(userId, cancellationToken);
      doc = await dbContext.DevotionalActivityLogs.AsNoTracking()
        .FirstAsync(c => c.UserId == userId, cancellationToken);
    }

    var entries = JsonSerializer.Deserialize<List<DevotionalActivityEntry>>(doc.EntriesJson, JsonOptions) ?? [];
    return new DevotionalActivityLog(doc.Version, entries);
  }

  /// <inheritdoc />
  public async Task<DevotionalActivityLog> SaveActivityLogAsync(
    Guid userId,
    long newVersion,
    IReadOnlyList<DevotionalActivityEntry> entries,
    CancellationToken cancellationToken)
  {
    var doc = await dbContext.DevotionalActivityLogs.FirstAsync(c => c.UserId == userId, cancellationToken);
    doc.Version = newVersion;
    doc.EntriesJson = JsonSerializer.Serialize(entries, JsonOptions);
    await dbContext.SaveChangesAsync(cancellationToken);
    return new DevotionalActivityLog(newVersion, entries);
  }

  private async Task EnsureSyncDocumentsAsync(Guid userId, CancellationToken cancellationToken)
  {
    var hasFavorites = await dbContext.FavoriteDocuments.AnyAsync(f => f.UserId == userId, cancellationToken);
    if (!hasFavorites)
    {
      dbContext.FavoriteDocuments.Add(new FavoriteDocumentEntity
      {
        UserId = userId,
        Version = 0,
        PrayerIdsJson = "[]"
      });
    }

    var hasPrefs = await dbContext.PreferenceDocuments.AnyAsync(p => p.UserId == userId, cancellationToken);
    if (!hasPrefs)
    {
      dbContext.PreferenceDocuments.Add(new PreferenceDocumentEntity
      {
        UserId = userId,
        Version = 0,
        Appearance = "pergaminho",
        ReadingScale = 1.0m
      });
    }

    var hasCompletions = await dbContext.CompletionLogs.AnyAsync(c => c.UserId == userId, cancellationToken);
    if (!hasCompletions)
    {
      dbContext.CompletionLogs.Add(new CompletionLogEntity
      {
        UserId = userId,
        Version = 0,
        EntriesJson = "[]"
      });
    }

    var hasActivities = await dbContext.DevotionalActivityLogs.AnyAsync(c => c.UserId == userId, cancellationToken);
    if (!hasActivities)
    {
      dbContext.DevotionalActivityLogs.Add(new DevotionalActivityLogEntity
      {
        UserId = userId,
        Version = 0,
        EntriesJson = "[]"
      });
    }

    await dbContext.SaveChangesAsync(cancellationToken);
  }

  /// <inheritdoc />
  public async Task<AccountUserPageResult> QueryUsersAsync(
    AccountUserSearchFilter filter,
    CancellationToken cancellationToken)
  {
    var query = dbContext.Users.AsNoTracking().AsQueryable();

    if (!string.IsNullOrWhiteSpace(filter.Search))
    {
      var term = filter.Search.Trim();
      query = query.Where(u => u.Email.Contains(term) || u.DisplayName.Contains(term));
    }

    if (filter.Status.HasValue)
    {
      var statusName = filter.Status.Value.ToString();
      query = query.Where(u => u.Status == statusName);
    }

    if (filter.Role.HasValue)
    {
      var roleName = filter.Role.Value.ToString();
      query = query.Where(u => u.Role == roleName);
    }

    if (filter.CreatedFromUtc.HasValue)
    {
      var from = filter.CreatedFromUtc.Value;
      query = query.Where(u => u.CreatedAtUtc >= from);
    }

    if (filter.CreatedToUtc.HasValue)
    {
      var to = filter.CreatedToUtc.Value;
      query = query.Where(u => u.CreatedAtUtc <= to);
    }

    if (filter.IncludeUserIds is not null)
    {
      if (filter.IncludeUserIds.Count == 0)
      {
        return new AccountUserPageResult([], 0);
      }

      var included = filter.IncludeUserIds;
      query = query.Where(u => included.Contains(u.Id));
    }

    if (filter.ExcludeUserIds is { Count: > 0 } excluded)
    {
      query = query.Where(u => !excluded.Contains(u.Id));
    }

    var totalCount = await query.CountAsync(cancellationToken);
    if (totalCount == 0)
    {
      return new AccountUserPageResult([], 0);
    }

    var skip = (filter.Page - 1) * filter.PageSize;
    var entities = await query
      .OrderByDescending(u => u.CreatedAtUtc)
      .ThenBy(u => u.Email)
      .Skip(skip)
      .Take(filter.PageSize)
      .ToListAsync(cancellationToken);

    return new AccountUserPageResult(entities.Select(MapUser).ToList(), totalCount);
  }

  /// <inheritdoc />
  public async Task<AccountOperationalSummary?> GetOperationalSummaryAsync(
    Guid userId,
    DateTimeOffset nowUtc,
    CancellationToken cancellationToken)
  {
    var entity = await dbContext.Users
      .AsNoTracking()
      .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

    if (entity is null)
    {
      return null;
    }

    var linkedProviderCodes = await dbContext.ExternalLogins
      .AsNoTracking()
      .Where(e => e.UserId == userId)
      .Select(e => e.Provider)
      .Distinct()
      .ToListAsync(cancellationToken);

    var linkedProviders = linkedProviderCodes
      .Where(code => Enum.IsDefined(typeof(ExternalProvider), code))
      .Select(code => (ExternalProvider)code)
      .ToList();

    var activeRefreshTokens = await dbContext.RefreshTokens
      .AsNoTracking()
      .CountAsync(t => t.UserId == userId && t.ExpiresAt > nowUtc, cancellationToken);

    var favoritesJson = await dbContext.FavoriteDocuments
      .AsNoTracking()
      .Where(f => f.UserId == userId)
      .Select(f => f.PrayerIdsJson)
      .FirstOrDefaultAsync(cancellationToken);

    var completionsJson = await dbContext.CompletionLogs
      .AsNoTracking()
      .Where(c => c.UserId == userId)
      .Select(c => c.EntriesJson)
      .FirstOrDefaultAsync(cancellationToken);

    var activitiesJson = await dbContext.DevotionalActivityLogs
      .AsNoTracking()
      .Where(a => a.UserId == userId)
      .Select(a => a.EntriesJson)
      .FirstOrDefaultAsync(cancellationToken);

    return new AccountOperationalSummary(
      MapUser(entity),
      linkedProviders,
      activeRefreshTokens,
      CountJsonArrayElements(favoritesJson),
      CountJsonArrayElements(completionsJson),
      CountJsonArrayElements(activitiesJson));
  }

  /// <inheritdoc />
  public Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken)
  {
    var adminRole = nameof(AccountRole.Admin);
    var activeStatus = nameof(AccountStatus.Active);
    return dbContext.Users
      .AsNoTracking()
      .CountAsync(u => u.Role == adminRole && u.Status == activeStatus, cancellationToken);
  }

  private static int CountJsonArrayElements(string? json)
  {
    if (string.IsNullOrWhiteSpace(json) || string.Equals(json, "[]", StringComparison.Ordinal))
    {
      return 0;
    }

    try
    {
      using var doc = JsonDocument.Parse(json);
      return doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.GetArrayLength() : 0;
    }
    catch (JsonException)
    {
      return 0;
    }
  }

  private static AccountUser MapUser(UserEntity entity) =>
    new(
      entity.Id,
      entity.Email,
      entity.DisplayName,
      entity.PasswordHash,
      entity.CreatedAtUtc,
      entity.LastLoginAtUtc,
      ParseStatus(entity.Status),
      entity.SuspendedAtUtc,
      entity.SuspensionReason,
      ParseRole(entity.Role));

  private static AccountStatus ParseStatus(string? value) =>
    Enum.TryParse<AccountStatus>(value, ignoreCase: true, out var parsed)
      ? parsed
      : AccountStatus.Active;

  private static AccountRole ParseRole(string? value) =>
    Enum.TryParse<AccountRole>(value, ignoreCase: true, out var parsed)
      ? parsed
      : AccountRole.User;
}