using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Application;

/// <summary>
/// Resultado de escrita sincronizada com suporte a conflito tipado.
/// </summary>
/// <typeparam name="T">Tipo do documento.</typeparam>
public sealed class SyncWriteResult<T>
{
  /// <summary>
  /// Gravação aceita.
  /// </summary>
  public bool IsSuccess { get; init; }

  /// <summary>
  /// Conflito de versão.
  /// </summary>
  public bool IsConflict { get; init; }

  /// <summary>
  /// Falha de validação ou regra.
  /// </summary>
  public bool IsFailure => !IsSuccess && !IsConflict;

  /// <summary>
  /// Payload após sucesso.
  /// </summary>
  public T? Value { get; init; }

  /// <summary>
  /// Erro em falha não conflituosa.
  /// </summary>
  public Error Error { get; init; }

  /// <summary>
  /// Documento no servidor em conflito.
  /// </summary>
  public T? ServerCopy { get; init; }

  /// <summary>
  /// Documento do cliente em conflito.
  /// </summary>
  public T? ClientCopy { get; init; }

  /// <summary>
  /// Cria sucesso.
  /// </summary>
  public static SyncWriteResult<T> Success(T value) =>
    new() { IsSuccess = true, Value = value };

  /// <summary>
  /// Cria conflito.
  /// </summary>
  public static SyncWriteResult<T> Conflict(T server, T client) =>
    new()
    {
      IsConflict = true,
      ServerCopy = server,
      ClientCopy = client,
      Error = Domain.AccountErrors.SyncConflict
    };

  /// <summary>
  /// Cria falha.
  /// </summary>
  public static SyncWriteResult<T> Failure(Error error) =>
    new() { Error = error };
}