using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Microsoft.JSInterop;
using System.Text.Json;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Sessão de conta no localStorage.
/// </summary>
public sealed class WebAccountSessionStore(IJSRuntime js) : IAccountSessionStore
{
  private const string StorageKey = "liturg.account.session";

  /// <inheritdoc />
  public string? Email { get; private set; }

  /// <inheritdoc />
  public string? DisplayName { get; private set; }

  /// <inheritdoc />
  public string? AccessToken { get; private set; }

  /// <inheritdoc />
  public string? RefreshToken { get; private set; }

  /// <inheritdoc />
  public bool IsAuthenticated => !string.IsNullOrEmpty(AccessToken);

  /// <inheritdoc />
  public async Task LoadAsync()
  {
    try
    {
      var json = await js.InvokeAsync<string?>("liturgStorage.getItem", StorageKey);
      if (string.IsNullOrWhiteSpace(json))
      {
        return;
      }

      var dto = JsonSerializer.Deserialize<StoredSession>(json);
      if (dto is null || string.IsNullOrEmpty(dto.RefreshToken))
      {
        return;
      }

      Email = dto.Email;
      DisplayName = dto.DisplayName;
      AccessToken = dto.AccessToken;
      RefreshToken = dto.RefreshToken;
    }
    catch (InvalidOperationException)
    {
      // localStorage indisponível (prerender / renderização estática no servidor).
    }
    catch (Exception)
    {
      try
      {
        await ClearAsync();
      }
      catch (InvalidOperationException)
      {
        // Armazenamento indisponível; estado em memória já foi limpo em ClearAsync.
      }
    }
  }

  /// <inheritdoc />
  public async Task SaveSessionAsync(
    string accessToken,
    string refreshToken,
    string email,
    string displayName)
  {
    AccessToken = accessToken;
    RefreshToken = refreshToken;
    Email = email;
    DisplayName = displayName;
    var dto = new StoredSession(accessToken, refreshToken, email, displayName);
    await js.InvokeVoidAsync("liturgStorage.setItem", StorageKey, JsonSerializer.Serialize(dto));
  }

  /// <inheritdoc />
  public async Task ClearAsync()
  {
    AccessToken = null;
    RefreshToken = null;
    Email = null;
    DisplayName = null;
    await js.InvokeVoidAsync("liturgStorage.removeItem", StorageKey);
  }

  /// <inheritdoc />
  public async Task UpdateAccessAsync(string accessToken, string refreshToken)
  {
    AccessToken = accessToken;
    RefreshToken = refreshToken;
    if (Email is null || DisplayName is null)
    {
      return;
    }

    await SaveSessionAsync(accessToken, refreshToken, Email, DisplayName);
  }

  private sealed record StoredSession(
    string AccessToken,
    string RefreshToken,
    string Email,
    string DisplayName);
}