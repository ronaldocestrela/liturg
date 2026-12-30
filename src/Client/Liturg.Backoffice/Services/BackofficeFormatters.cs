using System.Globalization;

namespace Liturg.Backoffice.Services;

/// <summary>
/// Formatadores determinísticos para valores financeiros (USD), tokens, latências, percentuais e datas no Backoffice.
/// </summary>
public static class BackofficeFormatters
{
  private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
  private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");

  /// <summary>
  /// Formata custo estimado em dólares americanos (4 casas decimais para micro-custos abaixo de 1 USD; 2 casas acima).
  /// </summary>
  public static string FormatUsd(decimal amount)
  {
    var abs = Math.Abs(amount);
    var format = abs is > 0m and < 1m ? "C4" : "C2";
    return amount.ToString(format, EnUs);
  }

  /// <summary>
  /// Formata contagens de tokens ou requisições com separador de milhar em Português do Brasil.
  /// </summary>
  public static string FormatInteger(long value) => value.ToString("N0", PtBr);

  /// <summary>
  /// Formata latência em milissegundos ou retorna traço quando indisponível.
  /// </summary>
  public static string FormatMilliseconds(double? ms) =>
    ms.HasValue ? $"{ms.Value.ToString("N0", PtBr)} ms" : "—";

  /// <summary>
  /// Formata proporção (0 a 1) como percentual legível (ex.: <c>12,5%</c>).
  /// </summary>
  public static string FormatRatePercent(double rate) =>
    (rate * 100d).ToString("N1", PtBr) + "%";

  /// <summary>
  /// Formata percentual já em escala 0–100 (ex.: <c>84,2%</c>).
  /// </summary>
  public static string FormatPercent(double percent) =>
    percent.ToString("N1", PtBr) + "%";

  /// <summary>
  /// Formata instante UTC para exibição padronizada (<c>dd/MM/yyyy HH:mm UTC</c>).
  /// </summary>
  public static string FormatUtc(DateTimeOffset? value) =>
    value.HasValue ? value.Value.ToUniversalTime().ToString("dd/MM/yyyy HH:mm 'UTC'", PtBr) : "—";

  /// <summary>
  /// Formata rótulo curto de bucket temporal para gráficos de série temporal.
  /// </summary>
  public static string FormatBucketLabel(DateTimeOffset bucketStartUtc, string granularity) =>
    string.Equals(granularity, "hour", StringComparison.OrdinalIgnoreCase)
      ? bucketStartUtc.ToUniversalTime().ToString("dd/MM HH:mm", PtBr)
      : bucketStartUtc.ToUniversalTime().ToString("dd/MM", PtBr);

  /// <summary>
  /// Traduz o código canônico de desfecho de LLM para rótulo legível em Português do Brasil.
  /// </summary>
  public static string FormatOutcomeLabel(string? outcome) =>
    outcome switch
    {
      "completed" => "Concluído",
      "abstention" => "Abstenção",
      "rejected_injection" => "Prompt injection",
      "rejected_quota" => "Cota excedida",
      "rejected_subscription" => "Sem assinatura",
      "provider_error" => "Erro do provedor",
      "cancelled" => "Cancelado",
      _ => string.IsNullOrWhiteSpace(outcome) ? "Desconhecido" : outcome
    };

  /// <summary>
  /// Formata volume em bytes para unidade legível (B, KB, MB ou GB) em Português do Brasil.
  /// </summary>
  public static string FormatBytes(long bytes)
  {
    if (bytes <= 0)
    {
      return "0 B";
    }

    const double kb = 1024d;
    const double mb = kb * 1024d;
    const double gb = mb * 1024d;

    return bytes switch
    {
      >= (long)gb => $"{(bytes / gb).ToString("N2", PtBr)} GB",
      >= (long)mb => $"{(bytes / mb).ToString("N1", PtBr)} MB",
      >= (long)kb => $"{(bytes / kb).ToString("N1", PtBr)} KB",
      _ => $"{bytes.ToString("N0", PtBr)} B"
    };
  }

  /// <summary>
  /// Traduz o papel da conta para rótulo legível em Português do Brasil.
  /// </summary>
  public static string FormatRoleLabel(string? role) =>
    role switch
    {
      "Admin" => "Administrador",
      "Support" => "Suporte",
      "Analyst" => "Analista",
      "User" => "Usuário",
      _ => string.IsNullOrWhiteSpace(role) ? "—" : role
    };
}
