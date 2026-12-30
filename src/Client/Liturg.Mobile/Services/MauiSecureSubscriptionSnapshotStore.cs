using System.Text.Json;
using Liturg.Client.Shared.Abstractions;

namespace Liturg.Mobile.Services;

/// <summary>
/// Persiste o último snapshot verificado da assinatura em <see cref="SecureStorage"/> (Android Keystore / iOS Keychain)
/// para controlar com segurança a janela de tolerância offline de 7 dias no Mobile (ADR-0057).
/// </summary>
public sealed class MauiSecureSubscriptionSnapshotStore : IOfflineSubscriptionSnapshotStore
{
  private const string StorageKey = "liturg.offline_subscription_snapshot.v1";
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  /// <inheritdoc />
  public async Task<OfflineSubscriptionSnapshot?> GetAsync(CancellationToken ct = default)
  {
    try
    {
      var raw = await SecureStorage.Default.GetAsync(StorageKey);
      if (string.IsNullOrWhiteSpace(raw))
      {
        return null;
      }

      return JsonSerializer.Deserialize<OfflineSubscriptionSnapshot>(raw, JsonOptions);
    }
    catch
    {
      return null;
    }
  }

  /// <inheritdoc />
  public async Task SaveAsync(OfflineSubscriptionSnapshot snapshot, CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(snapshot);
    try
    {
      var json = JsonSerializer.Serialize(snapshot, JsonOptions);
      await SecureStorage.Default.SetAsync(StorageKey, json);
    }
    catch
    {
      // Melhor esforço caso o Keystore/Keychain do dispositivo esteja temporariamente indisponível.
    }
  }

  /// <inheritdoc />
  public Task ClearAsync(CancellationToken ct = default)
  {
    try
    {
      SecureStorage.Default.Remove(StorageKey);
    }
    catch
    {
      // Melhor esforço.
    }

    return Task.CompletedTask;
  }
}
