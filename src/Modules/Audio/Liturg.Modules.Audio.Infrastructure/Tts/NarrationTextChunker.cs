namespace Liturg.Modules.Audio.Infrastructure.Tts;

/// <summary>
/// Fatiador determinístico de textos normalizados para síntese TTS em múltiplas chamadas,
/// preservando fronteiras naturais de parágrafo, frase e pontuação para manter prosódia fluida.
/// </summary>
internal static class NarrationTextChunker
{
  private const int DefaultContextLength = 400;

  /// <summary>
  /// Divide <paramref name="text"/> em fatias de no máximo <paramref name="maxChunkCharacters"/> caracteres.
  /// Quando o texto já respeita o limite, retorna uma única fatia inalterada.
  /// </summary>
  /// <param name="text">Texto normalizado para narração.</param>
  /// <param name="maxChunkCharacters">Limite máximo de caracteres por fatia (<c>&gt;= 1</c>).</param>
  /// <returns>Lista ordenada de fatias não vazias respeitando o limite configurado.</returns>
  public static IReadOnlyList<string> Split(string text, int maxChunkCharacters)
  {
    ArgumentOutOfRangeException.ThrowIfLessThan(maxChunkCharacters, 1);

    if (string.IsNullOrWhiteSpace(text))
    {
      return [];
    }

    var trimmed = text.Trim();
    if (trimmed.Length <= maxChunkCharacters)
    {
      return [trimmed];
    }

    var chunks = new List<string>();
    var start = 0;
    var length = trimmed.Length;
    var minPreferredLength = Math.Max(1, maxChunkCharacters / 3);

    while (start < length)
    {
      while (start < length && char.IsWhiteSpace(trimmed[start]))
      {
        start++;
      }

      if (start >= length)
      {
        break;
      }

      var remaining = length - start;
      if (remaining <= maxChunkCharacters)
      {
        var tail = trimmed[start..].TrimEnd();
        if (tail.Length > 0)
        {
          chunks.Add(tail);
        }

        break;
      }

      var endLimit = start + maxChunkCharacters;
      var minIndex = start + minPreferredLength;
      var splitIndex = FindBestSplitIndex(trimmed, start, minIndex, endLimit);

      var slice = trimmed[start..splitIndex].Trim();
      if (slice.Length > 0)
      {
        chunks.Add(slice);
      }

      start = splitIndex;
    }

    return chunks;
  }

  /// <summary>
  /// Extrai o trecho final de uma fatia anterior para enviar em <c>previous_text</c> sem cortar palavras ao meio.
  /// </summary>
  public static string ExtractContextSuffix(string text, int maxLength = DefaultContextLength)
  {
    if (string.IsNullOrWhiteSpace(text) || maxLength <= 0)
    {
      return string.Empty;
    }

    var trimmed = text.Trim();
    if (trimmed.Length <= maxLength)
    {
      return trimmed;
    }

    var slice = trimmed[^maxLength..];
    var firstSpace = IndexOfFirstWhitespace(slice);
    if (firstSpace > 0 && firstSpace < slice.Length - 1)
    {
      return slice[(firstSpace + 1)..].TrimStart();
    }

    return slice;
  }

  /// <summary>
  /// Extrai o trecho inicial da próxima fatia para enviar em <c>next_text</c> sem cortar palavras ao meio.
  /// </summary>
  public static string ExtractContextPrefix(string text, int maxLength = DefaultContextLength)
  {
    if (string.IsNullOrWhiteSpace(text) || maxLength <= 0)
    {
      return string.Empty;
    }

    var trimmed = text.Trim();
    if (trimmed.Length <= maxLength)
    {
      return trimmed;
    }

    var slice = trimmed[..maxLength];
    var lastSpace = IndexOfLastWhitespace(slice);
    if (lastSpace > 0)
    {
      return slice[..lastSpace].TrimEnd();
    }

    return slice;
  }

  private static int FindBestSplitIndex(string text, int start, int minIndex, int endLimit)
  {
    // 1. Quebra de parágrafo (\n\n) dentro da janela preferencial.
    var paragraphBreak = text.LastIndexOf("\n\n", endLimit - 1, endLimit - minIndex, StringComparison.Ordinal);
    if (paragraphBreak >= minIndex)
    {
      return paragraphBreak + 2;
    }

    // 2. Quebra de linha simples (\n).
    var lineBreak = text.LastIndexOf('\n', endLimit - 1, endLimit - minIndex);
    if (lineBreak >= minIndex)
    {
      return lineBreak + 1;
    }

    // 3. Fim de frase (. ! ? ; :) seguido de eventual fechamento de aspas/parêntese e espaço.
    var sentenceEnd = FindLastSentenceBoundary(text, minIndex, endLimit);
    if (sentenceEnd > start)
    {
      return sentenceEnd;
    }

    // 4. Pausa de cláusula (vírgula ou travessão seguido de espaço).
    var clauseEnd = FindLastClauseBoundary(text, minIndex, endLimit);
    if (clauseEnd > start)
    {
      return clauseEnd;
    }

    // 5. Qualquer espaço em branco na janela completa [start + 1 .. endLimit].
    for (var i = endLimit; i > start; i--)
    {
      if (i < text.Length && char.IsWhiteSpace(text[i]))
      {
        return i;
      }

      if (char.IsWhiteSpace(text[i - 1]))
      {
        return i;
      }
    }

    // 6. Último recurso: corte rígido exatamente em endLimit (token sem espaços).
    return endLimit;
  }

  private static int FindLastSentenceBoundary(string text, int minIndex, int endLimit)
  {
    for (var i = endLimit - 1; i >= minIndex; i--)
    {
      var ch = text[i];
      if (ch is not ('.' or '!' or '?' or ';' or ':'))
      {
        continue;
      }

      var after = i + 1;
      while (after < endLimit && text[after] is '"' or '\'' or '»' or '”' or '’' or ')')
      {
        after++;
      }

      if (after >= text.Length || char.IsWhiteSpace(text[after]))
      {
        return after;
      }
    }

    return -1;
  }

  private static int FindLastClauseBoundary(string text, int minIndex, int endLimit)
  {
    for (var i = endLimit - 1; i >= minIndex; i--)
    {
      var ch = text[i];
      if (ch is not (',' or '—' or '–'))
      {
        continue;
      }

      var after = i + 1;
      if (after < text.Length && char.IsWhiteSpace(text[after]))
      {
        return after;
      }
    }

    return -1;
  }

  private static int IndexOfFirstWhitespace(string value)
  {
    for (var i = 0; i < value.Length; i++)
    {
      if (char.IsWhiteSpace(value[i]))
      {
        return i;
      }
    }

    return -1;
  }

  private static int IndexOfLastWhitespace(string value)
  {
    for (var i = value.Length - 1; i >= 0; i--)
    {
      if (char.IsWhiteSpace(value[i]))
      {
        return i;
      }
    }

    return -1;
  }
}
