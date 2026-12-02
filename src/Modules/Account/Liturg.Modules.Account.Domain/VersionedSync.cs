using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Domain;

/// <summary>
/// Regra de escrita com controle de versão.
/// </summary>
public static class VersionedSync
{
  /// <summary>
  /// Verifica se a versão informada pelo cliente autoriza a gravação.
  /// </summary>
  /// <param name="serverVersion">Versão atual no servidor.</param>
  /// <param name="clientVersion">Versão enviada pelo cliente.</param>
  public static Result ValidateWrite(long serverVersion, long clientVersion)
  {
    if (clientVersion < serverVersion)
    {
      return Result.Failure(AccountErrors.SyncConflict);
    }

    if (clientVersion > serverVersion)
    {
      return Result.Failure(new Error(
        "account.version_ahead",
        "Versão do aparelho está à frente do servidor.",
        ErrorType.Validation));
    }

    return Result.Success();
  }

  /// <summary>
  /// Próxima versão após gravação aceita.
  /// </summary>
  public static long NextVersion(long serverVersion) => serverVersion + 1;
}