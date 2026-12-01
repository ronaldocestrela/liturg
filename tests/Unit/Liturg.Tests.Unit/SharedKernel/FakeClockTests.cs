using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.SharedKernel;

/// <summary>
/// Relógio falso para testes determinísticos.
/// </summary>
public sealed class FakeClockTests
{
  [Fact]
  public void Today_returns_injected_date()
  {
    var expected = new DateOnly(2026, 6, 15);
    IClock clock = new FakeClock(expected);

    Assert.Equal(expected, clock.Today);
  }
}