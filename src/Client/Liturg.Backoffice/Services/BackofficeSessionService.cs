using Liturg.Backoffice.Contracts;
using Liturg.SharedKernel;

namespace Liturg.Backoffice.Services;

/// <summary>
/// Orquestra o ciclo de vida da sessão administrativa no Backoffice (hidratação, login, logout e expiração automática).
/// </summary>
public sealed class BackofficeSessionService : IDisposable
{
  private readonly IBackofficeSessionStore _store;
  private readonly IBackofficeApiClient _api;
  private readonly BackofficeSessionRefresher _refresher;

  /// <summary>Indica se o operador está autenticado.</summary>
  public bool IsAuthenticated => _store.IsAuthenticated;

  /// <summary>Indica se a hidratação inicial da sessão foi concluída.</summary>
  public bool IsInitialized => _store.IsInitialized;

  /// <summary>Perfil do operador atualmente autenticado.</summary>
  public BackofficeOperatorModel? Operator => _store.Operator;

  /// <summary>Evento disparado sempre que o estado de autenticação mudar.</summary>
  public event Action? Changed;

  /// <summary>Evento disparado quando a sessão expira por revogação ou vencimento do refresh token.</summary>
  public event Action? SessionExpired;

  /// <summary>
  /// Inicializa o serviço de sessão administrativa.
  /// </summary>
  public BackofficeSessionService(
    IBackofficeSessionStore store,
    IBackofficeApiClient api,
    BackofficeSessionRefresher refresher)
  {
    ArgumentNullException.ThrowIfNull(store);
    ArgumentNullException.ThrowIfNull(api);
    ArgumentNullException.ThrowIfNull(refresher);

    _store = store;
    _api = api;
    _refresher = refresher;

    _store.Changed += OnStoreChanged;
    _refresher.SessionExpired += OnSessionExpired;
  }

  /// <summary>
  /// Hidrata a sessão a partir do navegador e revalida o operador junto à API quando há token salvo.
  /// </summary>
  public async Task InitializeAsync(CancellationToken ct = default)
  {
    await _store.InitializeAsync(ct);

    if (!_store.IsAuthenticated)
    {
      return;
    }

    var meResult = await _api.GetMeAsync(ct);
    if (meResult.IsSuccess)
    {
      await _store.UpdateOperatorAsync(meResult.Value, ct);
      return;
    }

    if (meResult.Error.ErrorType is ErrorType.Unauthorized or ErrorType.Forbidden)
    {
      await _store.ClearAsync(ct);
    }
  }

  /// <summary>
  /// Autentica o operador administrativo e persiste a sessão recebida.
  /// </summary>
  public async Task<Result<BackofficeOperatorModel>> SignInAsync(
    string email,
    string password,
    CancellationToken ct = default)
  {
    var result = await _api.LoginAsync(email.Trim(), password, ct);
    if (result.IsFailure)
    {
      return Result.Failure<BackofficeOperatorModel>(result.Error);
    }

    await _store.SaveAsync(result.Value, ct);
    return Result.Success(result.Value.Operator);
  }

  /// <summary>
  /// Encerra a sessão administrativa revogando o refresh token no servidor e limpando o armazenamento local.
  /// </summary>
  public async Task SignOutAsync(CancellationToken ct = default)
  {
    var refreshToken = _store.RefreshToken;
    if (!string.IsNullOrWhiteSpace(refreshToken))
    {
      _ = await _api.LogoutAsync(refreshToken, ct);
    }

    await _store.ClearAsync(ct);
  }

  private void OnStoreChanged() => Changed?.Invoke();

  private void OnSessionExpired() => SessionExpired?.Invoke();

  /// <inheritdoc />
  public void Dispose()
  {
    _store.Changed -= OnStoreChanged;
    _refresher.SessionExpired -= OnSessionExpired;
  }
}
