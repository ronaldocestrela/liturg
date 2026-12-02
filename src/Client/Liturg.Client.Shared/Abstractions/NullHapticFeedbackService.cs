namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Implementação vazia para hosts sem háptica (Web).
/// </summary>
public sealed class NullHapticFeedbackService : IHapticFeedbackService
{
  /// <inheritdoc />
  public bool IsSupported => false;

  /// <inheritdoc />
  public void PerformClick()
  {
  }
}