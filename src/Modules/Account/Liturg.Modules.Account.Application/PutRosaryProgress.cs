using Liturg.Modules.Account.Domain;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Grava progresso de terço.
/// </summary>
public sealed class PutRosaryProgress(IAccountRepository repository)
{
  /// <summary>
  /// Aplica escrita versionada por tipo e conjunto.
  /// </summary>
  public async Task<SyncWriteResult<RosaryProgressSnapshot>> ExecuteAsync(
    Guid userId,
    long clientVersion,
    string rosaryKind,
    string mysterySet,
    int stepIndex,
    bool isCompleted,
    CancellationToken cancellationToken)
  {
    if (string.IsNullOrWhiteSpace(rosaryKind) || string.IsNullOrWhiteSpace(mysterySet))
    {
      return SyncWriteResult<RosaryProgressSnapshot>.Failure(new Liturg.SharedKernel.Error(
        "account.rosary_keys_invalid",
        "Tipo ou conjunto de terço inválido.",
        Liturg.SharedKernel.ErrorType.Validation));
    }

    if (stepIndex < 0)
    {
      return SyncWriteResult<RosaryProgressSnapshot>.Failure(new Liturg.SharedKernel.Error(
        "account.step_invalid",
        "Índice de passo inválido.",
        Liturg.SharedKernel.ErrorType.Validation));
    }

    var server = await repository.GetRosaryProgressAsync(
      userId,
      rosaryKind.Trim().ToUpperInvariant(),
      mysterySet.Trim().ToUpperInvariant(),
      cancellationToken);

    var clientSnapshot = new RosaryProgressSnapshot(
      clientVersion,
      server.RosaryKind,
      server.MysterySet,
      stepIndex,
      isCompleted);

    var validation = VersionedSync.ValidateWrite(server.Version, clientVersion);
    if (validation.IsFailure)
    {
      if (validation.Error.Code == AccountErrors.SyncConflict.Code)
      {
        return SyncWriteResult<RosaryProgressSnapshot>.Conflict(server, clientSnapshot);
      }

      return SyncWriteResult<RosaryProgressSnapshot>.Failure(validation.Error);
    }

    var saved = await repository.SaveRosaryProgressAsync(
      userId,
      VersionedSync.NextVersion(server.Version),
      server.RosaryKind,
      server.MysterySet,
      stepIndex,
      isCompleted,
      cancellationToken);

    return SyncWriteResult<RosaryProgressSnapshot>.Success(saved);
  }
}