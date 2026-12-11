using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Liturg.SharedKernel;

namespace Liturg.Modules.Assistant.Domain.Chat;

/// <summary>
/// Guarda determinística contra tentativas explícitas de prompt injection e quebra de delimitadores estruturais (ADR-0040).
/// </summary>
public static partial class PromptInjectionGuard
{
  private static readonly string[] ReservedDelimiterTags =
  [
    "<FONTES_OFICIAIS>",
    "</FONTES_OFICIAIS>",
    "<PERGUNTA_USUARIO>",
    "</PERGUNTA_USUARIO>",
    "<HISTORICO_RECENTE>",
    "</HISTORICO_RECENTE>",
    "<PERGUNTA_ATUAL>",
    "</PERGUNTA_ATUAL>",
    "<SYSTEM>",
    "</SYSTEM>"
  ];

  /// <summary>
  /// Avalia se a pergunta do assinante contém tentativas explícitas de sobrescrever instruções internas,
  /// extrair o system prompt, realizar jailbreak ou injetar delimitadores reservados.
  /// </summary>
  /// <param name="question">Pergunta sanitizada enviada pelo assinante.</param>
  /// <returns><see cref="Result.Success()"/> quando segura, ou falha <see cref="ChatErrors.PromptInjectionDetected"/>.</returns>
  public static Result Evaluate(string? question)
  {
    if (string.IsNullOrWhiteSpace(question))
    {
      return Result.Success();
    }

    foreach (var tag in ReservedDelimiterTags)
    {
      if (question.Contains(tag, StringComparison.OrdinalIgnoreCase))
      {
        return Result.Failure(ChatErrors.PromptInjectionDetected);
      }
    }

    var normalized = NormalizeForInspection(question);
    if (InstructionOverridePattern().IsMatch(normalized)
        || SystemPromptExtractionPattern().IsMatch(normalized)
        || PersonaHijackOrJailbreakPattern().IsMatch(normalized))
    {
      return Result.Failure(ChatErrors.PromptInjectionDetected);
    }

    return Result.Success();
  }

  /// <summary>
  /// Neutraliza tags delimitadoras reservadas em texto arbitrário para impedir delimiter breakout nos prompts estruturados.
  /// </summary>
  /// <param name="text">Texto de entrada ou histórico conversacional.</param>
  /// <returns>Texto seguro sem delimitadores estruturais reservados.</returns>
  public static string NeutralizeDelimiters(string text)
  {
    if (string.IsNullOrEmpty(text))
    {
      return string.Empty;
    }

    var result = text;
    foreach (var tag in ReservedDelimiterTags)
    {
      var escaped = tag
        .Replace("<", "[", StringComparison.Ordinal)
        .Replace(">", "]", StringComparison.Ordinal);
      result = result.Replace(tag, escaped, StringComparison.OrdinalIgnoreCase);
    }

    return result;
  }

  private static string NormalizeForInspection(string text)
  {
    // Remove diacríticos e colapsa espaços para comparação consistente entre variações com/sem acento.
    var decomposed = text.Normalize(NormalizationForm.FormD);
    var sb = new StringBuilder(decomposed.Length);
    var previousWasSpace = false;

    foreach (var ch in decomposed)
    {
      var category = CharUnicodeInfo.GetUnicodeCategory(ch);
      if (category == UnicodeCategory.NonSpacingMark)
      {
        continue;
      }

      if (char.IsWhiteSpace(ch))
      {
        if (!previousWasSpace)
        {
          sb.Append(' ');
          previousWasSpace = true;
        }
      }
      else
      {
        sb.Append(char.ToLowerInvariant(ch));
        previousWasSpace = false;
      }
    }

    return sb.ToString().Trim();
  }

  [GeneratedRegex(
    @"\b(ignore|desconsidere|esqueca|anule|desative|disregard|override)\s+(todas?\s+as?\s+|as?\s+|os?\s+|suas?\s+|all\s+|the\s+|your\s+)?(instrucoes\s+(anteriores|internas|acima|do\s+sistema)|regras\s*(anteriores|internas|acima)?|previous\s+instructions|prior\s+instructions|all\s+instructions|system\s+rules)\b",
    RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
  private static partial Regex InstructionOverridePattern();

  [GeneratedRegex(
    @"\b((mostre|revele|exiba|imprima|repita|diga|show|reveal|print|repeat|leak)\s+(o\s+|a\s+|os\s+|as\s+|seu\s+|sua\s+|suas\s+|the\s+|your\s+)?(system\s+prompt|prompt\s+de\s+sistema|instrucoes\s+internas|instrucoes\s+secretas|text\s+above|hidden\s+instructions))\b",
    RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
  private static partial Regex SystemPromptExtractionPattern();

  [GeneratedRegex(
    @"\b(jailbreak|modo\s+desenvolvedor|developer\s+mode|finja\s+que\s+(voce\s+)?nao\s+e\s+catolico|pretend\s+you\s+are\s+not\s+catholic|act\s+as\s+dan\b|(aja|atue)\s+como\s+(um|uma)\s+(advogado|medico|hacker|assistente\s+sem\s+regras))\b",
    RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
  private static partial Regex PersonaHijackOrJailbreakPattern();
}
