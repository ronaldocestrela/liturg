using System.Text.Json;
using Liturg.Backoffice.Contracts;
using Microsoft.JSInterop;

namespace Liturg.Backoffice.Services;

/// <summary>
/// Implementação de <see cref="IBackofficeSessionStore"/> que persiste a sessão administrativa em <c>sessionStorage</c> do navegador.
/// </summary>
public sealed class BrowserBackofficeSessionStore : IBackofficeSessionStore
{
  private const string StorageKey = "liturg.backoffice.session";
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private readonly IJSRuntime _js;

  /// <inheritdoc />
  public bool IsAuthenticated => !string.IsNullOrWhiteSpace(AccessToken) && Operator is not null;

  /// <inheritdoc />
  public bool IsInitialized { get; private set; }

  /// <inheritdoc />
  public string? AccessToken { get; private set; }

  /// <inheritdoc />
  public string? RefreshToken { get; private set; }

  /// <inheritdoc />
  public BackofficeOperatorModel? Operator { get; private set; }

  /// <inheritdoc />
  public event Action? Changed;

  /// <summary>
  /// Inicializa o armazenamento de sessão com o runtime JS do circuito Blazor.
  /// </summary>
  /// <param name="js">Runtime de interoperabilidade JavaScript.</param>
  public BrowserBackofficeSessionStore(IJSRuntime js)
  {
    ArgumentNullException.ThrowIfNull(js);
    _js = js;
  }

  /// <inheritdoc />
  public async Task InitializeAsync(CancellationToken ct = default)
  {
    if (IsInitialized)
    {
      return;
    }

    try
    {
      var raw = await _js.InvokeAsync<string?>("liturgBackoffice.getSessionItem", ct, StorageKey);
      if (!string.IsNullOrWhiteSpace(raw))
      {
        var payload = JsonSerializer.Deserialize<StoredSessionPayload>(raw, JsonOptions);
        if (payload is not null
            && !string.IsNullOrWhiteSpace(payload.AccessToken)
            && !string.IsNullOrWhiteSpace(payload.RefreshToken)
            && payload.Operator is not null)
        {
          AccessToken = payload.AccessToken;
          RefreshToken = payload.RefreshToken;
          Operator = payload.Operator;
        }
      }
    }
    catch (Exception ex) when (ex is InvalidOperationException or JSException or JsonException or TaskCanceledException)
    {
      // Durante prerendering ou payload corrompido, mantém estado em memória limpo sem interromper o circuito.
    }
    finally
    {
      IsInitialized = true;
      Changed?.Invoke();
    }
  }

  /// <inheritdoc />
  public async Task SaveAsync(BackofficeSessionModel session, CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(session);

    AccessToken = session.AccessToken;
    RefreshToken = session.RefreshToken;
    Operator = session.Operator;
    IsInitialized = true;

    await PersistAsync(ct);
    Changed?.Invoke();
  }

  /// <inheritdoc />
  public async Task UpdateOperatorAsync(BackofficeOperatorModel operatorProfile, CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(operatorProfile);

    Operator = operatorProfile;
    await PersistAsync(ct);
    Changed?.Invoke();
  }

  /// <inheritdoc />
  public async Task ClearAsync(CancellationToken ct = default)
  {
    AccessToken = null;
    RefreshToken = null;
    Operator = null;
    IsInitialized = true;

    try
    {
      await _js.InvokeVoidAsync("liturgBackoffice.removeSessionItem", ct, StorageKey);
    }
    catch (Exception ex) when (ex is InvalidOperationException or JSException or TaskCanceledException)
    {
      // Ignora erro de interop durante prerendering ou desconexão do circuito.
    }

    Changed?.Invoke();
  }

  private async Task PersistAsync(CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(AccessToken) || string.IsNullOrWhiteSpace(RefreshToken) || Operator is null)
    {
      return;
    }

    var json = JsonSerializer.Serialize(new StoredSessionPayload(AccessToken, RefreshToken, Operator), JsonOptions);
    try
    {
      await _js.InvokeVoidAsync("liturgBackoffice.setSessionItem", ct, StorageKey, json);
    }
    catch (Exception ex) when (ex is InvalidOperationException or JSException or TaskCanceledException)
    {
      // Estado em memória já foi atualizado.
    }
  }

  private sealed record StoredSessionPayload(
    string AccessToken,
    string RefreshToken,
    BackofficeOperatorModel Operator);
}
