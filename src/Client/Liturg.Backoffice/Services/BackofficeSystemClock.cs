namespace Liturg.Backoffice.Services;

/// <summary>
/// Abstração de relógio UTC para cálculos de janela temporal e testes determinísticos no Backoffice.
/// </summary>
public interface IBackofficeClock
{
  /// <summary>
  /// Instante atual em UTC.
  /// </summary>
  DateTimeOffset UtcNow { get; }
}

/// <summary>
/// Implementação padrão de <see cref="IBackofficeClock"/> baseada no relógio do sistema em UTC.
/// </summary>
public sealed class BackofficeSystemClock : IBackofficeClock
{
  /// <inheritdoc />
  public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
