using Liturg.SharedKernel;

namespace Liturg.Modules.Liturgy.Domain;

/// <summary>
/// Rótulo e cor aproximados do tempo litúrgico para o catálogo offline (não é o calendário oficial CNBB).
/// </summary>
/// <param name="Label">Nome do tempo (ex.: Tempo do Advento).</param>
/// <param name="Color">Cor associada ao selo.</param>
public sealed record ApproximateLiturgicalSeason(string Label, LiturgicalColor Color)
{
  /// <summary>
  /// Detecta tempo e cor aproximados a partir da data civil, replicando o protótipo Android.
  /// </summary>
  /// <param name="date">Data litúrgica.</param>
  public static ApproximateLiturgicalSeason Detect(DateOnly date)
  {
    var month = date.Month;
    var day = date.Day;

    if ((month == 12 && day is >= 1 and <= 24) || (month == 11 && day >= 29))
    {
      return new ApproximateLiturgicalSeason("Tempo do Advento", LiturgicalColor.Roxo);
    }

    if ((month == 12 && day >= 25) || (month == 1 && day <= 12))
    {
      return new ApproximateLiturgicalSeason("Tempo do Natal", LiturgicalColor.Branco);
    }

    if (month == 3 || (month == 4 && day <= 10))
    {
      return new ApproximateLiturgicalSeason("Tempo da Quaresma", LiturgicalColor.Roxo);
    }

    if ((month == 4 && day > 10) || (month == 5 && day <= 24))
    {
      return new ApproximateLiturgicalSeason("Tempo Pascal", LiturgicalColor.Branco);
    }

    return new ApproximateLiturgicalSeason("Tempo Comum", LiturgicalColor.Verde);
  }
}