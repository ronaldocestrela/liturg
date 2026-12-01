namespace Liturg.SharedKernel;

/// <summary>
/// Resultado de operação sem valor de retorno.
/// </summary>
public readonly record struct Result
{
  private readonly bool _isSuccess;
  private readonly Error _error;

  /// <summary>
  /// Indica sucesso da operação.
  /// </summary>
  public bool IsSuccess => _isSuccess;

  /// <summary>
  /// Indica falha da operação.
  /// </summary>
  public bool IsFailure => !_isSuccess;

  /// <summary>
  /// Erro da operação. Disponível apenas quando <see cref="IsFailure"/> é verdadeiro.
  /// </summary>
  /// <exception cref="InvalidOperationException">Quando a operação foi bem-sucedida.</exception>
  public Error Error
  {
    get
    {
      if (IsSuccess)
      {
        throw new InvalidOperationException("Não é possível acessar Error em um resultado de sucesso.");
      }

      return _error;
    }
  }

  private Result(bool isSuccess, Error error)
  {
    _isSuccess = isSuccess;
    _error = error;
  }

  /// <summary>
  /// Cria um resultado de sucesso sem payload.
  /// </summary>
  public static Result Success() => new(true, default);

  /// <summary>
  /// Cria um resultado de falha com o erro informado.
  /// </summary>
  /// <param name="error">Detalhe da falha.</param>
  public static Result Failure(Error error) => new(false, error);

  /// <summary>
  /// Cria um resultado de sucesso com valor.
  /// </summary>
  /// <typeparam name="T">Tipo do valor retornado.</typeparam>
  /// <param name="value">Valor da operação.</param>
  public static Result<T> Success<T>(T value) => Result<T>.Success(value);

  /// <summary>
  /// Cria um resultado de falha tipado.
  /// </summary>
  /// <typeparam name="T">Tipo do valor que seria retornado em caso de sucesso.</typeparam>
  /// <param name="error">Detalhe da falha.</param>
  public static Result<T> Failure<T>(Error error) => Result<T>.Failure(error);
}

/// <summary>
/// Resultado de operação com valor de retorno.
/// </summary>
/// <typeparam name="T">Tipo do valor em caso de sucesso.</typeparam>
public readonly record struct Result<T>
{
  private readonly bool _isSuccess;
  private readonly T _value;
  private readonly Error _error;

  /// <summary>
  /// Indica sucesso da operação.
  /// </summary>
  public bool IsSuccess => _isSuccess;

  /// <summary>
  /// Indica falha da operação.
  /// </summary>
  public bool IsFailure => !_isSuccess;

  /// <summary>
  /// Valor retornado. Disponível apenas quando <see cref="IsSuccess"/> é verdadeiro.
  /// </summary>
  /// <exception cref="InvalidOperationException">Quando a operação falhou.</exception>
  public T Value
  {
    get
    {
      if (IsFailure)
      {
        throw new InvalidOperationException("Não é possível acessar Value em um resultado de falha.");
      }

      return _value;
    }
  }

  /// <summary>
  /// Erro da operação. Disponível apenas quando <see cref="IsFailure"/> é verdadeiro.
  /// </summary>
  /// <exception cref="InvalidOperationException">Quando a operação foi bem-sucedida.</exception>
  public Error Error
  {
    get
    {
      if (IsSuccess)
      {
        throw new InvalidOperationException("Não é possível acessar Error em um resultado de sucesso.");
      }

      return _error;
    }
  }

  private Result(bool isSuccess, T value, Error error)
  {
    _isSuccess = isSuccess;
    _value = value;
    _error = error;
  }

  internal static Result<T> Success(T value) => new(true, value, default);

  internal static Result<T> Failure(Error error) => new(false, default!, error);
}