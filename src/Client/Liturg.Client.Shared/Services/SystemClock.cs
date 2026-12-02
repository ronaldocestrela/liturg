using Liturg.SharedKernel;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Relógio do sistema para a UI no navegador.
/// </summary>
public sealed class SystemClock : IClock
{
  /// <inheritdoc />
  public DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
}