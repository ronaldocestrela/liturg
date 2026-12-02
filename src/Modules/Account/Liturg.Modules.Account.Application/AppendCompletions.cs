using Liturg.Modules.Account.Domain;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Mescla conclusões no log append-only.
/// </summary>
public sealed class AppendCompletions(IAccountRepository repository)
{
  /// <summary>
  /// Acrescenta entradas novas se a versão coincidir.
  /// </summary>
  public async Task<SyncWriteResult<RosaryCompletionLog>> ExecuteAsync(
    Guid userId,
    long clientVersion,
    IReadOnlyList<RosaryCompletionEntry> proposed,
    CancellationToken cancellationToken)
  {
    var server = await repository.GetCompletionLogAsync(userId, cancellationToken);
    var clientLog = new RosaryCompletionLog(clientVersion, proposed);

    var validation = VersionedSync.ValidateWrite(server.Version, clientVersion);
    if (validation.IsFailure)
    {
      if (validation.Error.Code == AccountErrors.SyncConflict.Code)
      {
        return SyncWriteResult<RosaryCompletionLog>.Conflict(server, clientLog);
      }

      return SyncWriteResult<RosaryCompletionLog>.Failure(validation.Error);
    }

    var merged = server.Entries.ToList();
    var existingIds = merged.Select(e => e.Id).ToHashSet();
    foreach (var entry in proposed)
    {
      if (existingIds.Add(entry.Id))
      {
        merged.Add(entry);
      }
    }

    merged = merged.OrderBy(e => e.CompletedAtUtc).ToList();

    var saved = await repository.SaveCompletionLogAsync(
      userId,
      VersionedSync.NextVersion(server.Version),
      merged,
      cancellationToken);

    return SyncWriteResult<RosaryCompletionLog>.Success(saved);
  }
}