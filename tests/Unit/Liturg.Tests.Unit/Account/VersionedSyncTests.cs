using Liturg.Modules.Account.Domain;

namespace Liturg.Tests.Unit.Account;

/// <summary>
/// Regras de versão na sincronização.
/// </summary>
public sealed class VersionedSyncTests
{
  /// <summary>
  /// Versão igual permite gravação.
  /// </summary>
  [Fact]
  public void ValidateWrite_aceita_versao_igual()
  {
    var result = VersionedSync.ValidateWrite(serverVersion: 2, clientVersion: 2);
    Assert.True(result.IsSuccess);
    Assert.Equal(3, VersionedSync.NextVersion(2));
  }

  /// <summary>
  /// Servidor mais novo gera conflito.
  /// </summary>
  [Fact]
  public void ValidateWrite_rejeita_servidor_mais_novo()
  {
    var result = VersionedSync.ValidateWrite(serverVersion: 3, clientVersion: 2);
    Assert.True(result.IsFailure);
    Assert.Equal(AccountErrors.SyncConflict.Code, result.Error.Code);
  }
}