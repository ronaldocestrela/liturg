using Liturg.SharedKernel;

namespace Liturg.Modules.Liturgy.Application;

/// <summary>
/// Porta de consulta à API pública Liturgia Diária.
/// </summary>
public interface ILiveLiturgyGateway
{
  /// <summary>
  /// Obtém o conteúdo ao vivo para a data informada.
  /// </summary>
  /// <param name="date">Data litúrgica.</param>
  /// <param name="cancellationToken">Token de cancelamento do chamador.</param>
  Task<Result<LiveLiturgyPayload>> FetchAsync(DateOnly date, CancellationToken cancellationToken);
}