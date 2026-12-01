namespace Liturg.SharedKernel;

/// <summary>
/// Classificação semântica de falhas previsíveis retornadas por <see cref="Result"/> e <see cref="Result{T}"/>.
/// </summary>
public enum ErrorType
{
  /// <summary>
  /// Entrada ou regra de validação violada.
  /// </summary>
  Validation,

  /// <summary>
  /// Recurso solicitado não existe.
  /// </summary>
  NotFound,

  /// <summary>
  /// Estado atual impede a operação (conflito).
  /// </summary>
  Conflict,

  /// <summary>
  /// Integração externa falhou ou resposta inválida sem recuperação no fluxo.
  /// </summary>
  ExternalFailure,

  /// <summary>
  /// Limite de taxa de requisições excedido.
  /// </summary>
  RateLimit
}