namespace Liturg.SharedKernel;

/// <summary>
/// Rótulos de data litúrgica em português do Brasil.
/// </summary>
public static class LiturgicalDateText
{
  private static readonly string[] MonthNames =
  [
    "janeiro",
    "fevereiro",
    "março",
    "abril",
    "maio",
    "junho",
    "julho",
    "agosto",
    "setembro",
    "outubro",
    "novembro",
    "dezembro"
  ];

  private static readonly string[] WeekdayNames =
  [
    "Domingo",
    "Segunda-feira",
    "Terça-feira",
    "Quarta-feira",
    "Quinta-feira",
    "Sexta-feira",
    "Sábado"
  ];

  /// <summary>
  /// Formata a data como texto longo, sem zero à esquerda no dia (ex.: <c>1 de dezembro de 2026</c>).
  /// </summary>
  /// <param name="date">Data litúrgica.</param>
  public static string Format(DateOnly date)
  {
    var monthName = MonthNames[date.Month - 1];
    return $"{date.Day} de {monthName} de {date.Year}";
  }

  /// <summary>
  /// Nome do dia da semana com inicial maiúscula (ex.: <c>Terça-feira</c>).
  /// </summary>
  /// <param name="date">Data litúrgica.</param>
  public static string Weekday(DateOnly date) =>
    WeekdayNames[(int)date.DayOfWeek];
}