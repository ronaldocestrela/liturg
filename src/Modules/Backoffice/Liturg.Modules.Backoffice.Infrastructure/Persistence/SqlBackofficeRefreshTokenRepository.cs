using Liturg.Modules.Backoffice.Domain;
using Microsoft.EntityFrameworkCore;

namespace Liturg.Modules.Backoffice.Infrastructure.Persistence;

/// <summary>
/// Implementação SQL Server (EF Core) de <see cref="IBackofficeRefreshTokenRepository"/>.
/// </summary>
public sealed class SqlBackofficeRefreshTokenRepository(BackofficeDbContext db) : IBackofficeRefreshTokenRepository
{
  /// <inheritdoc />
  public async Task StoreAsync(
    Guid userId,
    string tokenHash,
    DateTimeOffset expiresAtUtc,
    CancellationToken cancellationToken)
  {
    db.BackofficeRefreshTokens.Add(
      new BackofficeRefreshTokenEntity
      {
        Id = Guid.NewGuid(),
        UserId = userId,
        TokenHash = tokenHash,
        ExpiresAtUtc = expiresAtUtc,
        Revoked = false
      });

    await db.SaveChangesAsync(cancellationToken);
  }

  /// <inheritdoc />
  public async Task<Guid?> FindUserIdByValidHashAsync(
    string tokenHash,
    DateTimeOffset nowUtc,
    CancellationToken cancellationToken)
  {
    var token = await db.BackofficeRefreshTokens
      .AsNoTracking()
      .FirstOrDefaultAsync(
        e => e.TokenHash == tokenHash && !e.Revoked && e.ExpiresAtUtc > nowUtc,
        cancellationToken);

    return token?.UserId;
  }

  /// <inheritdoc />
  public async Task<bool> RevokeByHashAsync(string tokenHash, CancellationToken cancellationToken)
  {
    var token = await db.BackofficeRefreshTokens
      .FirstOrDefaultAsync(e => e.TokenHash == tokenHash && !e.Revoked, cancellationToken);

    if (token is null)
    {
      return false;
    }

    token.Revoked = true;
    await db.SaveChangesAsync(cancellationToken);
    return true;
  }

  /// <inheritdoc />
  public async Task<int> RevokeAllForUserAsync(Guid userId, CancellationToken cancellationToken)
  {
    var activeTokens = await db.BackofficeRefreshTokens
      .Where(e => e.UserId == userId && !e.Revoked)
      .ToListAsync(cancellationToken);

    if (activeTokens.Count == 0)
    {
      return 0;
    }

    foreach (var token in activeTokens)
    {
      token.Revoked = true;
    }

    await db.SaveChangesAsync(cancellationToken);
    return activeTokens.Count;
  }
}
