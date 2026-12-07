using Liturg.Modules.Account.Domain;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Mescla novas atividades devocionais no log append-only versionado do usuário.
/// </summary>
public sealed class AppendDevotionalActivities(IAccountRepository repository)
{
  /// <summary>
  /// Valida e acrescenta entradas novas se a versão informada coincidir com a do servidor.
  /// </summary>
  /// <param name="userId">Identificador do usuário autenticado.</param>
  /// <param name="clientVersion">Versão conhecida pelo cliente.</param>
  /// <param name="proposed">Entradas propostas para mescla append-only.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Resultado versionado com o log atualizado, erro de validação ou conflito (422).</returns>
  public async Task<SyncWriteResult<DevotionalActivityLog>> ExecuteAsync(
    Guid userId,
    long clientVersion,
    IReadOnlyList<DevotionalActivityEntry> proposed,
    CancellationToken cancellationToken)
  {
    var normalizedProposed = new List<DevotionalActivityEntry>(proposed.Count);
    foreach (var entry in proposed)
    {
      var entryValidation = DevotionalActivityRules.Validate(entry);
      if (entryValidation.IsFailure)
      {
        return SyncWriteResult<DevotionalActivityLog>.Failure(entryValidation.Error);
      }

      normalizedProposed.Add(entry with
      {
        ActivityKind = entry.ActivityKind.Trim().ToUpperInvariant(),
        ReferenceId = string.IsNullOrWhiteSpace(entry.ReferenceId) ? null : entry.ReferenceId.Trim(),
        Title = entry.Title.Trim()
      });
    }

    var server = await repository.GetActivityLogAsync(userId, cancellationToken);
    var clientLog = new DevotionalActivityLog(clientVersion, normalizedProposed);

    var validation = VersionedSync.ValidateWrite(server.Version, clientVersion);
    if (validation.IsFailure)
    {
      if (validation.Error.Code == AccountErrors.SyncConflict.Code)
      {
        return SyncWriteResult<DevotionalActivityLog>.Conflict(server, clientLog);
      }

      return SyncWriteResult<DevotionalActivityLog>.Failure(validation.Error);
    }

    var merged = server.Entries.ToList();
    var existingIds = merged.Select(e => e.Id).ToHashSet();
    foreach (var entry in normalizedProposed)
    {
      if (existingIds.Add(entry.Id))
      {
        merged.Add(entry);
      }
    }

    merged = merged.OrderBy(e => e.CompletedAtUtc).ToList();

    var saved = await repository.SaveActivityLogAsync(
      userId,
      VersionedSync.NextVersion(server.Version),
      merged,
      cancellationToken);

    return SyncWriteResult<DevotionalActivityLog>.Success(saved);
  }
}
