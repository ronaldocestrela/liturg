using Liturg.Modules.Assistant.Domain.Knowledge;

namespace Liturg.Modules.Assistant.Domain.Chat;

/// <summary>
/// Vincula citações verificáveis (<see cref="SourceCitation"/>) estritamente aos trechos recuperados na requisição (ADR-0032).
/// </summary>
public static class SourceCitationExtractor
{
  /// <summary>
  /// Extrai e valida as citações da resposta gerada contra os trechos efetivamente recuperados pela busca híbrida.
  /// Referências não presentes nos trechos recuperados são descartadas para impedir citações alucinadas.
  /// </summary>
  /// <param name="assistantResponse">Texto final produzido pelo modelo.</param>
  /// <param name="retrievedHits">Trechos oficiais efetivamente recuperados na requisição.</param>
  /// <param name="requireExplicitReferenceMatch">
  /// Quando <c>true</c> (usado na faixa de confiança moderada), inclui apenas trechos efetivamente referenciados na resposta,
  /// retornando lista vazia caso nenhum deles tenha sido citado.
  /// </param>
  /// <returns>Lista ordenada e deduplicada de <see cref="SourceCitation"/> verificadas.</returns>
  public static IReadOnlyList<SourceCitation> ExtractVerifiedCitations(
    string assistantResponse,
    IReadOnlyList<KnowledgeSearchHit> retrievedHits,
    bool requireExplicitReferenceMatch = false)
  {
    if (retrievedHits is null || retrievedHits.Count == 0)
    {
      return [];
    }

    var distinctHits = retrievedHits
      .GroupBy(h => h.ChunkId)
      .Select(g => g.OrderByDescending(x => x.RelevanceScore).First())
      .ToList();

    var parsedInAnswer = CanonicalReferenceParser.Parse(assistantResponse ?? string.Empty);
    var citedHits = new List<KnowledgeSearchHit>();

    foreach (var hit in distinctHits)
    {
      if (IsHitReferencedInAnswer(hit, assistantResponse ?? string.Empty, parsedInAnswer))
      {
        citedHits.Add(hit);
      }
    }

    // No modo estrito (confiança moderada), só exibe fontes efetivamente citadas na resposta.
    // No modo padrão (confiança forte), se nenhuma referência explícita casou no texto, preserva os trechos recuperados.
    var selected = citedHits.Count > 0
      ? citedHits
      : (requireExplicitReferenceMatch ? [] : distinctHits);

    var citations = new List<SourceCitation>(selected.Count);
    foreach (var hit in selected
      .OrderByDescending(h => h.MatchKind == KnowledgeMatchKind.ExactReference)
      .ThenByDescending(h => h.RelevanceScore)
      .ThenBy(h => h.CanonicalReference, StringComparer.OrdinalIgnoreCase))
    {
      var citationResult = SourceCitation.FromSearchHit(hit);
      if (citationResult.IsSuccess)
      {
        citations.Add(citationResult.Value);
      }
    }

    return citations;
  }

  private static bool IsHitReferencedInAnswer(
    KnowledgeSearchHit hit,
    string answer,
    ParsedCanonicalReferences parsedInAnswer)
  {
    if (string.IsNullOrWhiteSpace(answer))
    {
      return false;
    }

    if (answer.Contains(hit.CanonicalReference, StringComparison.OrdinalIgnoreCase))
    {
      return true;
    }

    if (hit.SourceType == KnowledgeSourceType.Catechism)
    {
      var hitRefs = CanonicalReferenceParser.Parse(hit.CanonicalReference).CatechismReferences;
      foreach (var hitCic in hitRefs)
      {
        if (parsedInAnswer.CatechismReferences.Any(a =>
          a.StartParagraph <= hitCic.EndParagraph && a.EndParagraph >= hitCic.StartParagraph))
        {
          return true;
        }
      }
    }
    else if (hit.SourceType == KnowledgeSourceType.Bible)
    {
      var hitRefs = CanonicalReferenceParser.Parse(hit.CanonicalReference).BibleReferences;
      foreach (var hitBible in hitRefs)
      {
        if (parsedInAnswer.BibleReferences.Any(a =>
          string.Equals(a.BookAbbreviation, hitBible.BookAbbreviation, StringComparison.OrdinalIgnoreCase)
          && a.Chapter == hitBible.Chapter))
        {
          return true;
        }
      }
    }

    return false;
  }
}
