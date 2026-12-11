using System.Globalization;
using System.Text;
using Liturg.Modules.Assistant.Application.Chat;

namespace Liturg.Modules.Backoffice.Application.Llm;

/// <summary>
/// Item enriquecido do ranking de maiores consumidores de LLM no Backoffice (ADR-0045).
/// </summary>
/// <param name="UserId">Identificador do usuário.</param>
/// <param name="Email">E-mail da conta enriquecido via <c>IAccountAdminService</c>, quando encontrado.</param>
/// <param name="DisplayName">Nome de exibição da conta, quando encontrado.</param>
/// <param name="PeriodRequestCount">Total de requisições do usuário na janela consultada.</param>
/// <param name="PeriodMessageCount">Mensagens contabilizadas para cota na janela consultada.</param>
/// <param name="PeriodTotalTokens">Total de tokens consumidos na janela consultada.</param>
/// <param name="PeriodEstimatedCostUsd">Custo estimado em USD na janela consultada.</param>
/// <param name="CurrentMonthTokensUsed">Tokens contabilizados para cota no mês UTC vigente.</param>
/// <param name="EffectiveMonthlyTokenQuota">Cota mensal efetiva de tokens (considerando override ativo).</param>
/// <param name="MonthlyQuotaUsagePercent">Percentual de utilização da cota mensal efetiva.</param>
public sealed record AdminLlmTopUserItem(
  Guid UserId,
  string? Email,
  string? DisplayName,
  int PeriodRequestCount,
  int PeriodMessageCount,
  long PeriodTotalTokens,
  decimal PeriodEstimatedCostUsd,
  long CurrentMonthTokensUsed,
  long EffectiveMonthlyTokenQuota,
  double MonthlyQuotaUsagePercent);

/// <summary>
/// Resultado enriquecido do ranking de maiores consumidores de LLM.
/// </summary>
/// <param name="FromUtc">Início efetivo da janela em UTC.</param>
/// <param name="ToUtc">Fim efetivo da janela em UTC.</param>
/// <param name="Limit">Limite máximo solicitado.</param>
/// <param name="Items">Usuários ordenados por custo decrescente.</param>
public sealed record AdminLlmTopUsersResult(
  DateTimeOffset FromUtc,
  DateTimeOffset ToUtc,
  int Limit,
  IReadOnlyList<AdminLlmTopUserItem> Items);

/// <summary>
/// Plano validado para exportação em streaming CSV do ledger de consumo de LLM.
/// </summary>
/// <param name="FromUtc">Início efetivo da janela em UTC.</param>
/// <param name="ToUtc">Fim efetivo da janela em UTC.</param>
/// <param name="FileName">Nome de arquivo sugerido para o cabeçalho <c>Content-Disposition</c>.</param>
public sealed record AdminLlmCsvExportPlan(
  DateTimeOffset FromUtc,
  DateTimeOffset ToUtc,
  string FileName);

/// <summary>
/// Formatador RFC 4180 para exportação financeira do ledger de LLM com neutralização de formula injection (ADR-0045).
/// </summary>
public static class LlmCsvFormatter
{
  /// <summary>
  /// Linha de cabeçalho canônica do CSV de consumo de LLM.
  /// </summary>
  public const string HeaderLine =
    "id,occurred_at_utc,user_id,session_id,provider,chat_model,embedding_model,input_tokens,output_tokens,embedding_tokens,total_tokens,estimated_cost_usd,retrieval_ms,ttft_ms,total_ms,hits_count,outcome,anomaly_flags,error_code";

  /// <summary>
  /// Serializa uma linha de evento do ledger em formato CSV invariante (UTF-8, vírgula como separador).
  /// </summary>
  /// <param name="row">Linha do ledger sem conteúdo textual de conversas.</param>
  /// <returns>Linha CSV formatada sem quebra de linha ao final.</returns>
  public static string FormatRow(LlmUsageExportRowDto row)
  {
    ArgumentNullException.ThrowIfNull(row);

    var sb = new StringBuilder(256);
    sb.Append(row.Id.ToString("D"));
    sb.Append(',');
    sb.Append(row.OccurredAtUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
    sb.Append(',');
    sb.Append(row.UserId.ToString("D"));
    sb.Append(',');
    sb.Append(row.SessionId.HasValue ? row.SessionId.Value.ToString("D") : string.Empty);
    sb.Append(',');
    AppendSafeText(sb, row.Provider);
    sb.Append(',');
    AppendSafeText(sb, row.ChatModel);
    sb.Append(',');
    AppendSafeText(sb, row.EmbeddingModel);
    sb.Append(',');
    sb.Append(row.InputTokens.ToString(CultureInfo.InvariantCulture));
    sb.Append(',');
    sb.Append(row.OutputTokens.ToString(CultureInfo.InvariantCulture));
    sb.Append(',');
    sb.Append(row.EmbeddingTokens.ToString(CultureInfo.InvariantCulture));
    sb.Append(',');
    sb.Append(row.TotalTokens.ToString(CultureInfo.InvariantCulture));
    sb.Append(',');
    sb.Append(row.EstimatedCostUsd.ToString("F6", CultureInfo.InvariantCulture));
    sb.Append(',');
    sb.Append(row.RetrievalMs.ToString("G", CultureInfo.InvariantCulture));
    sb.Append(',');
    sb.Append(row.TtftMs.HasValue ? row.TtftMs.Value.ToString("G", CultureInfo.InvariantCulture) : string.Empty);
    sb.Append(',');
    sb.Append(row.TotalMs.ToString("G", CultureInfo.InvariantCulture));
    sb.Append(',');
    sb.Append(row.HitsCount.ToString(CultureInfo.InvariantCulture));
    sb.Append(',');
    AppendSafeText(sb, row.Outcome);
    sb.Append(',');
    AppendSafeText(sb, row.AnomalyFlags);
    sb.Append(',');
    AppendSafeText(sb, row.ErrorCode);

    return sb.ToString();
  }

  private static void AppendSafeText(StringBuilder sb, string? value)
  {
    if (string.IsNullOrEmpty(value))
    {
      return;
    }

    // Neutraliza formula injection em planilhas (Excel/Sheets/Calc) quando texto inicia com caractere de fórmula.
    var sanitized = value[0] is '=' or '+' or '-' or '@' or '\t' or '\r'
      ? "'" + value
      : value;

    var needsQuotes = sanitized.Contains(',')
      || sanitized.Contains('"')
      || sanitized.Contains('\n')
      || sanitized.Contains('\r');

    if (!needsQuotes)
    {
      sb.Append(sanitized);
      return;
    }

    sb.Append('"');
    foreach (var ch in sanitized)
    {
      if (ch == '"')
      {
        sb.Append("\"\"");
      }
      else
      {
        sb.Append(ch);
      }
    }
    sb.Append('"');
  }
}
