using Liturg.Client.Shared.Abstractions;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Estado em memória de conflito de sincronização.
/// </summary>
public sealed class AccountConflictState : IAccountConflictState
{
  /// <inheritdoc />
  public bool HasConflict { get; private set; }

  /// <inheritdoc />
  public string? DocumentTitle { get; private set; }

  /// <inheritdoc />
  public string? DeviceSummary { get; private set; }

  /// <inheritdoc />
  public string? AccountSummary { get; private set; }

  /// <inheritdoc />
  public event Action? Changed;

  /// <inheritdoc />
  public void SetFavoritesConflict(IReadOnlyList<string> device, IReadOnlyList<string> account)
  {
    HasConflict = true;
    DocumentTitle = "Favoritos";
    DeviceSummary = string.Join(", ", device);
    AccountSummary = string.Join(", ", account);
    Changed?.Invoke();
  }

  /// <inheritdoc />
  public void Clear()
  {
    HasConflict = false;
    DocumentTitle = null;
    DeviceSummary = null;
    AccountSummary = null;
    Changed?.Invoke();
  }
}