using System.Globalization;
using System.Text;

namespace Liturg.SharedKernel.Bible;

/// <summary>
/// Segmento de texto bíblico já classificado entre conteúdo normal e número de versículo.
/// </summary>
/// <param name="Text">Conteúdo textual do segmento.</param>
/// <param name="IsVerseNumber">Indica se o segmento representa um número de versículo.</param>
public readonly record struct ScriptureTextSegment(string Text, bool IsVerseNumber);

/// <summary>
/// Identifica e remove números de versículos embutidos em leituras litúrgicas e bíblicas de forma segura,
/// compartilhada entre a renderização em estilo bíblico na UI e a normalização de áudio TTS.
/// </summary>
public static class ScriptureVerseParser
{
  private const int MaxBibleVerseNumber = 176;

  /// <summary>
  /// Segmenta o texto em trechos comuns e números de versículo.
  /// </summary>
  /// <param name="text">Texto bíblico ou litúrgico de entrada.</param>
  /// <returns>Lista ordenada de segmentos classificados.</returns>
  public static IReadOnlyList<ScriptureTextSegment> Parse(string? text)
  {
    if (string.IsNullOrEmpty(text))
    {
      return [];
    }

    var segments = new List<ScriptureTextSegment>();
    var textStart = 0;
    var index = 0;

    while (index < text.Length)
    {
      if (char.IsAsciiDigit(text[index])
          && TryReadVerseNumber(text, index, out var verseEnd, out var nextTextIndex))
      {
        if (index > textStart)
        {
          segments.Add(new ScriptureTextSegment(text[textStart..index], false));
        }

        segments.Add(new ScriptureTextSegment(text[index..verseEnd], true));
        textStart = nextTextIndex;
        index = nextTextIndex;
        continue;
      }

      index++;
    }

    if (textStart < text.Length)
    {
      segments.Add(new ScriptureTextSegment(text[textStart..], false));
    }

    return segments;
  }

  /// <summary>
  /// Remove números de versículos embutidos no texto, preservando pontuação e espaçamento natural para leitura ou síntese de áudio.
  /// </summary>
  /// <param name="text">Texto bíblico ou litúrgico de entrada.</param>
  /// <returns>Texto sem os números de versículos embutidos.</returns>
  public static string StripVerseNumbers(string? text)
  {
    if (string.IsNullOrEmpty(text))
    {
      return string.Empty;
    }

    var segments = Parse(text);
    if (segments.Count == 0)
    {
      return string.Empty;
    }

    if (segments.Count == 1 && !segments[0].IsVerseNumber)
    {
      return segments[0].Text;
    }

    var builder = new StringBuilder(text.Length);
    foreach (var segment in segments)
    {
      if (segment.IsVerseNumber || string.IsNullOrEmpty(segment.Text))
      {
        continue;
      }

      if (builder.Length > 0 && NeedsSpaceBetween(builder[^1], segment.Text[0]))
      {
        builder.Append(' ');
      }

      builder.Append(segment.Text);
    }

    return builder.ToString();
  }

  private static bool NeedsSpaceBetween(char previous, char next)
  {
    if (char.IsWhiteSpace(previous) || char.IsWhiteSpace(next))
    {
      return false;
    }

    return previous is '.' or ',' or ':' or ';' or '!' or '?' or '»' or '”' or '’'
      && (char.IsLetter(next) || IsOpeningPunctuation(next));
  }

  private static bool TryReadVerseNumber(string text, int start, out int verseEnd, out int nextTextIndex)
  {
    verseEnd = start;
    nextTextIndex = start;

    if (text[start] == '0' || !IsValidLeftBoundary(text, start))
    {
      return false;
    }

    var digitEnd = start;
    while (digitEnd < text.Length && char.IsAsciiDigit(text[digitEnd]))
    {
      digitEnd++;
    }

    var digitLength = digitEnd - start;
    if (digitLength is < 1 or > 3)
    {
      return false;
    }

    if (!int.TryParse(text.AsSpan(start, digitLength), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
        || number is < 1 or > MaxBibleVerseNumber)
    {
      return false;
    }

    if (digitEnd < text.Length && IsDisallowedImmediateSuffix(text, digitEnd))
    {
      return false;
    }

    verseEnd = digitEnd;

    // Suporta subversículos (ex.: 14aAssim, 14b «Não) sem capturar a inicial de palavras minúsculas (ex.: 1aconteceu).
    if (digitEnd < text.Length
        && text[digitEnd] is 'a' or 'b' or 'c'
        && digitEnd + 1 < text.Length
        && IsValidSubVerseFollowChar(text[digitEnd + 1]))
    {
      verseEnd = digitEnd + 1;
    }

    if (verseEnd >= text.Length)
    {
      return false;
    }

    var nextChar = text[verseEnd];
    if (char.IsLetter(nextChar) || IsOpeningPunctuation(nextChar))
    {
      nextTextIndex = verseEnd;
      return true;
    }

    if (nextChar == ' ' && verseEnd + 1 < text.Length)
    {
      var afterSpace = text[verseEnd + 1];
      if (char.IsLetter(afterSpace) || IsOpeningPunctuation(afterSpace))
      {
        nextTextIndex = verseEnd + 1;
        return true;
      }
    }

    return false;
  }

  private static bool IsValidLeftBoundary(string text, int start)
  {
    if (start == 0)
    {
      return true;
    }

    var previous = text[start - 1];
    if (char.IsWhiteSpace(previous))
    {
      return true;
    }

    if (previous is '.' or ',' or ':' or ';' or '!' or '?' or '—' or '–' or '«' or '»' or '"' or '\'' or '“' or '”' or '‘' or '’')
    {
      // Evita interpretar partes de números/referências como 144.000 ou Is 11,1-10.
      if (previous is '.' or ',' or ':' && start >= 2 && char.IsAsciiDigit(text[start - 2]))
      {
        return false;
      }

      return true;
    }

    return false;
  }

  private static bool IsDisallowedImmediateSuffix(string text, int digitEnd)
  {
    var ch = text[digitEnd];

    // Ordinais (1ª, 2º, 1°)
    if (ch is 'ª' or 'º' or '°')
    {
      return true;
    }

    // Horários (ex.: 15h)
    if (ch is 'h' or 'H' && (digitEnd + 1 == text.Length || !char.IsLetter(text[digitEnd + 1])))
    {
      return true;
    }

    // Números compostos, referências bíblicas ou intervalos (ex.: 144.000, 11,1, 37-44, 10:30)
    if (ch is '.' or ',' or '-' or '/' or ':' && digitEnd + 1 < text.Length && char.IsAsciiDigit(text[digitEnd + 1]))
    {
      return true;
    }

    return false;
  }

  private static bool IsValidSubVerseFollowChar(char ch) =>
    char.IsWhiteSpace(ch) || char.IsUpper(ch) || IsOpeningPunctuation(ch);

  private static bool IsOpeningPunctuation(char ch) =>
    ch is '«' or '“' or '"' or '\'' or '‘' or '—' or '–';
}
