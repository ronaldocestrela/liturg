using Liturg.SharedKernel;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Relógio do sistema para a UI no navegador.
/// </summary>
public sealed class SystemClock : IClock
{
  /// <inheritdoc />
  public DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
}