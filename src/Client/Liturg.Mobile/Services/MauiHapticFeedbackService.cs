using Liturg.Client.Shared.Abstractions;

namespace Liturg.Mobile.Services;

/// <summary>
/// Háptica via APIs do MAUI.
/// </summary>
public sealed class MauiHapticFeedbackService : IHapticFeedbackService
{
  /// <inheritdoc />
  public bool IsSupported => HapticFeedback.IsSupported;

  /// <inheritdoc />
  public void PerformClick() => HapticFeedback.Default.Perform(HapticFeedbackType.Click);
}