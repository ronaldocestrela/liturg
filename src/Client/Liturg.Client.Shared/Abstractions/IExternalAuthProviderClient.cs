using Liturg.SharedKernel;

namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Abstração de plataforma para obter o id token OIDC de um provedor social (Google, Microsoft ou Apple).
/// </summary>
public interface IExternalAuthProviderClient
{
  /// <summary>
  /// Inicia o fluxo de autenticação no provedor externo informado e retorna o id token obtido.
  /// </summary>
  /// <param name="provider">Identificador do provedor (<c>google</c>, <c>microsoft</c> ou <c>apple</c>).</param>
  /// <param name="clientId">Identificador público (Client ID) do aplicativo no provedor.</param>
  /// <param name="cancellationToken">Token de cancelamento da operação.</param>
  /// <returns>Um <see cref="Result{T}"/> com o id token ou erro previsível (cancelamento, popup bloqueado ou falha externa).</returns>
  Task<Result<string>> AcquireIdTokenAsync(string provider, string clientId, CancellationToken cancellationToken);
}
