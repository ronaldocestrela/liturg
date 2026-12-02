using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Orquestra login, logout e restauração de sessão.
/// </summary>
public sealed class AccountSessionService(
  IAccountSessionStore store,
  AccountApiClient api,
  AccountSyncService sync)
{
  /// <summary>
  /// Evento após alteração de sessão.
  /// </summary>
  public event Action? Changed;

  /// <summary>
  /// Indica usuário autenticado.
  /// </summary>
  public bool IsAuthenticated => store.IsAuthenticated;

  /// <summary>
  /// E-mail da conta.
  /// </summary>
  public string? Email => store.Email;

  /// <summary>
  /// Nome exibido.
  /// </summary>
  public string? DisplayName => store.DisplayName;

  /// <summary>
  /// Restaura sessão e sincroniza.
  /// </summary>
  public async Task InitializeAsync()
  {
    await store.LoadAsync();
    if (store.IsAuthenticated)
    {
      await sync.TrySyncFavoritesAsync(CancellationToken.None);
    }

    Changed?.Invoke();
  }

  /// <summary>
  /// Cadastro.
  /// </summary>
  public async Task<bool> RegisterAsync(string email, string password, string displayName, CancellationToken ct)
  {
    var session = await api.RegisterAsync(email, password, displayName, ct);
    return await ApplySessionAsync(session, ct);
  }

  /// <summary>
  /// Entrada por senha.
  /// </summary>
  public async Task<bool> SignInAsync(string email, string password, CancellationToken ct) =>
    await ApplySessionAsync(await api.SignInAsync(email, password, ct), ct);

  /// <summary>
  /// Encerra sessão localmente.
  /// </summary>
  public async Task SignOutAsync()
  {
    await store.ClearAsync();
    Changed?.Invoke();
  }

  private async Task<bool> ApplySessionAsync(SessionJson? session, CancellationToken ct)
  {
    if (session is null)
    {
      return false;
    }

    await store.SaveSessionAsync(
      session.AccessToken,
      session.RefreshToken,
      session.Email,
      session.DisplayName);
    await sync.TrySyncFavoritesAsync(ct);
    Changed?.Invoke();
    return true;
  }
}