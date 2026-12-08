namespace Liturg.SharedKernel;

/// <summary>
/// Mapeia <see cref="ErrorType"/> e <see cref="Result"/> para códigos de status HTTP usados na Api.
/// </summary>
public static class ErrorHttpStatus
{
  /// <summary>
  /// Obtém o status HTTP para o tipo de erro informado.
  /// </summary>
  /// <param name="errorType">Classificação da falha.</param>
  /// <returns>Código HTTP (200 no sucesso é obtido via overloads de <see cref="Result"/>).</returns>
  public static int From(ErrorType errorType) =>
    errorType switch
    {
      ErrorType.Validation => 400,
      ErrorType.Unauthorized => 401,
      ErrorType.Forbidden => 403,
      ErrorType.NotFound => 404,
      ErrorType.Conflict => 422,
      ErrorType.ExternalFailure => 400,
      ErrorType.RateLimit => 429,
      _ => 400
    };

  /// <summary>
  /// Obtém o status HTTP para um <see cref="Result"/> sem valor.
  /// </summary>
  /// <param name="result">Resultado da operação.</param>
  public static int From(Result result) =>
    result.IsSuccess ? 200 : From(result.Error.ErrorType);

  /// <summary>
  /// Obtém o status HTTP para um <see cref="Result{T}"/>.
  /// </summary>
  /// <typeparam name="T">Tipo do valor em caso de sucesso.</typeparam>
  /// <param name="result">Resultado da operação.</param>
  public static int From<T>(Result<T> result) =>
    result.IsSuccess ? 200 : From(result.Error.ErrorType);
}