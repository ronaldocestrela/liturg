using System.Data;
using System.Security.Cryptography;
using System.Text;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Contracts;
using Liturg.SharedKernel;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace Liturg.Modules.Audio.Infrastructure.Persistence;

/// <summary>
/// Lock distribuído single-flight baseado em <c>sp_getapplock</c> do SQL Server (ADR-0056).
/// </summary>
public sealed class SqlAudioGenerationLock(IConfiguration configuration) : IAudioGenerationLock
{
  private readonly string? _connectionString = configuration.GetConnectionString("Liturg");

  /// <inheritdoc />
  public async Task<Result<IAsyncDisposable>> TryAcquireAsync(
    string lockKey,
    TimeSpan timeout,
    CancellationToken cancellationToken = default)
  {
    if (string.IsNullOrWhiteSpace(lockKey))
    {
      return Result.Failure<IAsyncDisposable>(AudioErrors.InvalidResourceKey);
    }

    if (string.IsNullOrWhiteSpace(_connectionString))
    {
      return Result.Failure<IAsyncDisposable>(AudioErrors.LockFailure("Connection string 'Liturg' não configurada."));
    }

    var resourceName = BuildAppLockResourceName(lockKey);
    var timeoutMs = (int)Math.Clamp(timeout.TotalMilliseconds, 0, int.MaxValue);

    var connection = new SqlConnection(_connectionString);
    try
    {
      await connection.OpenAsync(cancellationToken);

      await using var command = connection.CreateCommand();
      command.CommandType = CommandType.StoredProcedure;
      command.CommandText = "sys.sp_getapplock";

      command.Parameters.Add(new SqlParameter("@Resource", SqlDbType.NVarChar, 255) { Value = resourceName });
      command.Parameters.Add(new SqlParameter("@LockMode", SqlDbType.VarChar, 32) { Value = "Exclusive" });
      command.Parameters.Add(new SqlParameter("@LockOwner", SqlDbType.VarChar, 32) { Value = "Session" });
      command.Parameters.Add(new SqlParameter("@LockTimeout", SqlDbType.Int) { Value = timeoutMs });

      var returnParam = new SqlParameter("@ReturnValue", SqlDbType.Int)
      {
        Direction = ParameterDirection.ReturnValue
      };
      command.Parameters.Add(returnParam);

      await command.ExecuteNonQueryAsync(cancellationToken);
      var returnCode = returnParam.Value is int code ? code : -999;

      // sp_getapplock retorna >= 0 quando o lock foi concedido (0 = imediato, 1 = após espera).
      // -1 indica timeout; valores menores indicam cancelamento/deadlock/erro de validação.
      if (returnCode >= 0)
      {
        return Result.Success<IAsyncDisposable>(new SqlAppLockLease(connection, resourceName));
      }

      await connection.DisposeAsync();
      return returnCode == -1
        ? Result.Failure<IAsyncDisposable>(AudioErrors.LockTimeout)
        : Result.Failure<IAsyncDisposable>(AudioErrors.LockFailure($"sp_getapplock retornou código {returnCode}."));
    }
    catch (Exception ex) when (ex is SqlException or InvalidOperationException)
    {
      await connection.DisposeAsync();
      return Result.Failure<IAsyncDisposable>(AudioErrors.LockFailure(ex.Message));
    }
  }

  private static string BuildAppLockResourceName(string lockKey)
  {
    // Limite do sp_getapplock é 255 caracteres; hash SHA-256 garante chave determinística e compacta.
    var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(lockKey.Trim()))).ToLowerInvariant();
    return $"liturg:audio:{hash}";
  }

  private sealed class SqlAppLockLease(SqlConnection connection, string resourceName) : IAsyncDisposable
  {
    private int _disposed;

    public async ValueTask DisposeAsync()
    {
      if (Interlocked.Exchange(ref _disposed, 1) != 0)
      {
        return;
      }

      try
      {
        if (connection.State == ConnectionState.Open)
        {
          await using var release = connection.CreateCommand();
          release.CommandType = CommandType.StoredProcedure;
          release.CommandText = "sys.sp_releaseapplock";
          release.Parameters.Add(new SqlParameter("@Resource", SqlDbType.NVarChar, 255) { Value = resourceName });
          release.Parameters.Add(new SqlParameter("@LockOwner", SqlDbType.VarChar, 32) { Value = "Session" });
          await release.ExecuteNonQueryAsync();
        }
      }
      catch (SqlException)
      {
        // O encerramento da conexão libera automaticamente qualquer session applock remanescente.
      }
      finally
      {
        await connection.DisposeAsync();
      }
    }
  }
}
