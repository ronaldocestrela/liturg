namespace Liturg.Backoffice.Services;

/// <summary>
/// Presets de janela temporal disponíveis no seletor global do Backoffice.
/// </summary>
public enum BackofficeDateRangePreset
{
  /// <summary>Últimas 24 horas.</summary>
  Last24Hours,

  /// <summary>Últimos 7 dias.</summary>
  Last7Days,

  /// <summary>Últimos 30 dias (padrão).</summary>
  Last30Days,

  /// <summary>Últimos 90 dias.</summary>
  Last90Days,

  /// <summary>Intervalo personalizado informado pelo operador.</summary>
  Custom
}

/// <summary>
/// Estado global escopado do período de análise selecionado na barra superior do Backoffice.
/// </summary>
public sealed class BackofficeDateRangeState
{
  private readonly IBackofficeClock _clock;

  /// <summary>Preset atualmente ativo.</summary>
  public BackofficeDateRangePreset Preset { get; private set; } = BackofficeDateRangePreset.Last30Days;

  /// <summary>Início da janela em UTC.</summary>
  public DateTimeOffset FromUtc { get; private set; }

  /// <summary>Fim da janela em UTC.</summary>
  public DateTimeOffset ToUtc { get; private set; }

  /// <summary>Evento disparado quando o operador altera o período global.</summary>
  public event Action? Changed;

  /// <summary>
  /// Inicializa o seletor global de período com padrão dos últimos 30 dias.
  /// </summary>
  public BackofficeDateRangeState(IBackofficeClock clock)
  {
    ArgumentNullException.ThrowIfNull(clock);
    _clock = clock;
    ApplyPreset(BackofficeDateRangePreset.Last30Days, notify: false);
  }

  /// <summary>
  /// Aplica um preset predefinido (<c>24h</c>, <c>7d</c>, <c>30d</c> ou <c>90d</c>).
  /// </summary>
  public void SelectPreset(BackofficeDateRangePreset preset) => ApplyPreset(preset, notify: true);

  /// <summary>
  /// Aplica um intervalo personalizado em UTC (validando que início é anterior ao fim).
  /// </summary>
  public bool SetCustomRange(DateTimeOffset fromUtc, DateTimeOffset toUtc)
  {
    if (fromUtc >= toUtc)
    {
      return false;
    }

    Preset = BackofficeDateRangePreset.Custom;
    FromUtc = fromUtc.ToUniversalTime();
    ToUtc = toUtc.ToUniversalTime();
    Changed?.Invoke();
    return true;
  }

  /// <summary>
  /// Retorna a granularidade recomendada para séries temporais de acordo com a duração da janela.
  /// </summary>
  public string RecommendedGranularity =>
    (ToUtc - FromUtc).TotalDays <= 3d ? "hour" : "day";

  private void ApplyPreset(BackofficeDateRangePreset preset, bool notify)
  {
    var now = _clock.UtcNow;
    Preset = preset;
    ToUtc = now;
    FromUtc = preset switch
    {
      BackofficeDateRangePreset.Last24Hours => now.AddHours(-24),
      BackofficeDateRangePreset.Last7Days => now.AddDays(-7),
      BackofficeDateRangePreset.Last90Days => now.AddDays(-90),
      _ => now.AddDays(-30)
    };

    if (notify)
    {
      Changed?.Invoke();
    }
  }
}
