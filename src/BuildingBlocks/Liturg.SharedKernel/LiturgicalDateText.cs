using System.Globalization;

namespace Liturg.SharedKernel;

/// <summary>
/// Rótulos de data litúrgica em português do Brasil.
/// </summary>
public static class LiturgicalDateText
{
  private static readonly CultureInfo BrazilianPortuguese = CultureInfo.GetCultureInfo("pt-BR");

  /// <summary>
  /// Formata a data como texto longo, sem zero à esquerda no dia (ex.: <c>1 de dezembro de 2026</c>).
  /// </summary>
  /// <param name="date">Data litúrgica.</param>
  public static string Format(DateOnly date)
  {
    var dateTime = date.ToDateTime(TimeOnly.MinValue);
    return dateTime.ToString("d 'de' MMMM 'de' yyyy", BrazilianPortuguese);
  }

  /// <summary>
  /// Nome do dia da semana com inicial maiúscula (ex.: <c>Terça-feira</c>).
  /// </summary>
  /// <param name="date">Data litúrgica.</param>
  public static string Weekday(DateOnly date)
  {
    var dateTime = date.ToDateTime(TimeOnly.MinValue);
    var raw = dateTime.ToString("dddd", BrazilianPortuguese);
    if (string.IsNullOrEmpty(raw))
    {
      return raw;
    }

    return char.ToUpper(raw[0], BrazilianPortuguese) + raw[1..];
  }
}