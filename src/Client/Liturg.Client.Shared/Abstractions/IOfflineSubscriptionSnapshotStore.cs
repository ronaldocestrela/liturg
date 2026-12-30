namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Instantâneo da última verificação online da assinatura do usuário, armazenado de forma segura
/// (Keystore/Keychain no Mobile) para controlar a janela de tolerância offline de 7 dias (ADR-0057).
/// </summary>
/// <param name="HasActiveSubscription">Indica se a assinatura estava ativa na última verificação online.</param>
/// <param name="LastVerifiedAtUtc">Data e hora UTC da última confirmação online bem-sucedida.</param>
/// <param name="SubscriptionExpiresAtUtc">Data e hora UTC prevista de término do período pago atual, quando informada.</param>
public sealed record OfflineSubscriptionSnapshot(
  bool HasActiveSubscription,
  DateTimeOffset LastVerifiedAtUtc,
  DateTimeOffset? SubscriptionExpiresAtUtc);

/// <summary>
/// Repositório seguro para persistir o último snapshot verificado da assinatura no dispositivo (ADR-0057).
/// </summary>
public interface IOfflineSubscriptionSnapshotStore
{
  /// <summary>
  /// Lê o snapshot armazenado localmente, ou <c>null</c> se ainda não houver verificação registrada.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  Task<OfflineSubscriptionSnapshot?> GetAsync(CancellationToken ct = default);

  /// <summary>
  /// Persiste ou atualiza o snapshot verificado da assinatura no armazenamento seguro do dispositivo.
  /// </summary>
  /// <param name="snapshot">Snapshot atualizado a partir da resposta online do servidor.</param>
  /// <param name="ct">Token de cancelamento.</param>
  Task SaveAsync(OfflineSubscriptionSnapshot snapshot, CancellationToken ct = default);

  /// <summary>
  /// Remove o snapshot armazenado (ex.: ao sair da conta ou revogar a assinatura).
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  Task ClearAsync(CancellationToken ct = default);
}

/// <summary>
/// Implementação sem efeitos colaterais de <see cref="IOfflineSubscriptionSnapshotStore"/> para Web/PWA e SSR.
/// </summary>
public sealed class NullOfflineSubscriptionSnapshotStore : IOfflineSubscriptionSnapshotStore
{
  /// <inheritdoc />
  public Task<OfflineSubscriptionSnapshot?> GetAsync(CancellationToken ct = default) =>
    Task.FromResult<OfflineSubscriptionSnapshot?>(null);

  /// <inheritdoc />
  public Task SaveAsync(OfflineSubscriptionSnapshot snapshot, CancellationToken ct = default) =>
    Task.CompletedTask;

  /// <inheritdoc />
  public Task ClearAsync(CancellationToken ct = default) =>
    Task.CompletedTask;
}
