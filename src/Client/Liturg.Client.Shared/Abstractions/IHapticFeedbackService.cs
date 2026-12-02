namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Háptica ao avançar contas do terço (somente quando o host suporta).
/// </summary>
public interface IHapticFeedbackService
{
  /// <summary>
  /// Indica se o host oferece feedback tátil.
  /// </summary>
  bool IsSupported { get; }

  /// <summary>
  /// Dispara um pulso curto de háptica.
  /// </summary>
  void PerformClick();
}