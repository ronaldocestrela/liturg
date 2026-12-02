using Liturg.SharedKernel;

namespace Liturg.Modules.Account.Domain;

/// <summary>
/// Valida id token de provedor social.
/// </summary>
public interface IExternalIdentityVerifier
{
  /// <summary>
  /// Verifica token e devolve e-mail atestado e subject do provedor.
  /// </summary>
  Task<Result<ExternalIdentityClaims>> VerifyAsync(
    ExternalProvider provider,
    string idToken,
    CancellationToken cancellationToken);
}

/// <summary>
/// Claims extraídas do provedor externo.
/// </summary>
/// <param name="Email">E-mail atestado.</param>
/// <param name="DisplayName">Nome sugerido pelo provedor.</param>
/// <param name="Subject">Identificador estável no provedor.</param>
public sealed record ExternalIdentityClaims(string Email, string DisplayName, string Subject);