using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace Liturg.Modules.Bible.Api;

/// <summary>
/// Constantes e utilitários de cache HTTP e validação condicional (<c>ETag</c> / <c>If-None-Match</c>) do módulo <c>Bible</c>.
/// </summary>
public static class BibleHttpCache
{
  /// <summary>
  /// Valor de <c>Cache-Control</c> aplicado às rotas de progresso pessoal do desafio.
  /// </summary>
  public const string NoStore = "no-store";

  /// <summary>
  /// Valor de <c>Cache-Control</c> aplicado à rota de texto imutável de capítulo bíblico (24 horas em cache privado).
  /// </summary>
  public const string ChapterCacheControl = "private, max-age=86400";

  /// <summary>
  /// Formata o <c>ContentHash</c> de um capítulo bíblico como um <c>ETag</c> HTTP forte entre aspas.
  /// </summary>
  /// <param name="contentHash">Hash SHA-256 determinístico do capítulo.</param>
  /// <returns>Valor formatado de <c>ETag</c> (ex.: <c>"a1b2..."</c>).</returns>
  public static string BuildETag(string contentHash)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(contentHash);
    var trimmed = contentHash.Trim().Trim('"');
    return $"\"{trimmed}\"";
  }

  /// <summary>
  /// Avalia se o header <c>If-None-Match</c> da requisição corresponde ao <c>ETag</c> atual do recurso
  /// (comparação fraca RFC 9110, suportando <c>*</c>, tags fortes e tags fracas <c>W/"..."</c>).
  /// </summary>
  /// <param name="ifNoneMatchHeader">Valores do header <c>If-None-Match</c> recebidos na requisição.</param>
  /// <param name="currentETag">Valor atual do <c>ETag</c> do capítulo (ex.: <c>"hash"</c>).</param>
  /// <returns><c>true</c> quando o cliente já possui a representação atual e deve receber <c>304 Not Modified</c>.</returns>
  public static bool MatchesIfNoneMatch(StringValues ifNoneMatchHeader, string currentETag)
  {
    if (StringValues.IsNullOrEmpty(ifNoneMatchHeader) || string.IsNullOrWhiteSpace(currentETag))
    {
      return false;
    }

    if (!EntityTagHeaderValue.TryParse(currentETag, out var current))
    {
      return false;
    }

    if (!EntityTagHeaderValue.TryParseList(ifNoneMatchHeader, out var candidates) || candidates.Count == 0)
    {
      return false;
    }

    foreach (var candidate in candidates)
    {
      if (candidate.Equals(EntityTagHeaderValue.Any) || candidate.Compare(current, useStrongComparison: false))
      {
        return true;
      }
    }

    return false;
  }
}
