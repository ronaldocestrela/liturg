using Liturg.Client.Shared.Abstractions;
using Liturg.SharedKernel;
using Microsoft.JSInterop;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Cliente Web (Blazor WASM) para aquisição de id token OIDC via JS interop (Google, Microsoft e Apple).
/// </summary>
public sealed class WebExternalAuthProviderClient(IJSRuntime js) : IExternalAuthProviderClient
{
  /// <inheritdoc />
  public async Task<Result<string>> AcquireIdTokenAsync(
    string provider,
    string clientId,
    CancellationToken cancellationToken)
  {
    if (string.IsNullOrWhiteSpace(clientId))
    {
      return Result.Failure<string>(new Error(
        "account.provider_unavailable",
        "Entrada social indisponível no momento.",
        ErrorType.ExternalFailure));
    }

    ExternalAuthJsResult? response;
    try
    {
      response = await js.InvokeAsync<ExternalAuthJsResult>(
        "liturgExternalAuth.acquireIdToken",
        cancellationToken,
        provider,
        clientId);
    }
    catch (JSException)
    {
      return Result.Failure<string>(new Error(
        "account.provider_unavailable",
        "Não foi possível iniciar a autenticação social neste navegador.",
        ErrorType.ExternalFailure));
    }
    catch (TaskCanceledException)
    {
      return Result.Failure<string>(new Error(
        "account.external_cancelled",
        "Entrada social cancelada.",
        ErrorType.Validation));
    }

    if (response is null)
    {
      return Result.Failure<string>(new Error(
        "account.provider_unavailable",
        "Entrada social indisponível no momento.",
        ErrorType.ExternalFailure));
    }

    if (response.Ok && !string.IsNullOrWhiteSpace(response.IdToken))
    {
      return Result.Success(response.IdToken);
    }

    return response.ErrorCode switch
    {
      "cancelled" => Result.Failure<string>(new Error(
        "account.external_cancelled",
        "Entrada social cancelada.",
        ErrorType.Validation)),
      "popup_blocked" => Result.Failure<string>(new Error(
        "account.popup_blocked",
        "O navegador bloqueou a janela de login. Permita popups para continuar.",
        ErrorType.Validation)),
      "offline" => Result.Failure<string>(new Error(
        "account.offline",
        "Sem conexão com o servidor no momento. Tente novamente quando estiver online.",
        ErrorType.ExternalFailure)),
      _ => Result.Failure<string>(new Error(
        "account.provider_unavailable",
        "Não foi possível concluir a entrada social no momento.",
        ErrorType.ExternalFailure))
    };
  }

  private sealed record ExternalAuthJsResult(bool Ok, string? IdToken, string? ErrorCode);
}
