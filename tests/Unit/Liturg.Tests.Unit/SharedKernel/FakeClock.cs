using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.SharedKernel;

/// <summary>
/// Implementação de <see cref="IClock"/> com data fixa para testes.
/// </summary>
public sealed class FakeClock(DateOnly today) : IClock
{
  /// <inheritdoc />
  public DateOnly Today { get; } = today;
}