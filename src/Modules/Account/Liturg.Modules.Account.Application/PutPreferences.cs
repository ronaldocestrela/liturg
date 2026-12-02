using Liturg.Modules.Account.Domain;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Grava preferências sincronizadas.
/// </summary>
public sealed class PutPreferences(IAccountRepository repository)
{
  /// <summary>
  /// Aplica escrita versionada.
  /// </summary>
  public async Task<SyncWriteResult<PreferenceSnapshot>> ExecuteAsync(
    Guid userId,
    long clientVersion,
    string appearance,
    decimal readingScale,
    CancellationToken cancellationToken)
  {
    var appearanceResult = AccountInputRules.ValidateAppearance(appearance);
    if (appearanceResult.IsFailure)
    {
      return SyncWriteResult<PreferenceSnapshot>.Failure(appearanceResult.Error);
    }

    var scaleResult = AccountInputRules.ValidateReadingScale(readingScale);
    if (scaleResult.IsFailure)
    {
      return SyncWriteResult<PreferenceSnapshot>.Failure(scaleResult.Error);
    }

    var server = await repository.GetPreferencesAsync(userId, cancellationToken);
    var clientSnapshot = new PreferenceSnapshot(clientVersion, appearanceResult.Value, scaleResult.Value);

    var validation = VersionedSync.ValidateWrite(server.Version, clientVersion);
    if (validation.IsFailure)
    {
      if (validation.Error.Code == AccountErrors.SyncConflict.Code)
      {
        return SyncWriteResult<PreferenceSnapshot>.Conflict(server, clientSnapshot);
      }

      return SyncWriteResult<PreferenceSnapshot>.Failure(validation.Error);
    }

    var saved = await repository.SavePreferencesAsync(
      userId,
      VersionedSync.NextVersion(server.Version),
      appearanceResult.Value,
      scaleResult.Value,
      cancellationToken);

    return SyncWriteResult<PreferenceSnapshot>.Success(saved);
  }
}