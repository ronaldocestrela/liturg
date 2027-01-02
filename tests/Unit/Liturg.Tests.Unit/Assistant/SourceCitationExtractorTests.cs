using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.Modules.Assistant.Domain.Knowledge;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Testes unitários do extrator/validador de citações verificáveis (ADR-0032).
/// </summary>
public sealed class SourceCitationExtractorTests
{
  /// <summary>
  /// Garante que apenas trechos efetivamente recuperados são retornados como SourceCitation, ignorando citações inventadas pelo modelo.
  /// </summary>
  [Fact]
  public void ExtractVerifiedCitations_prioritizes_cited_retrieved_hits_and_ignores_hallucinated_references()
  {
    var hit1 = new KnowledgeSearchHit(
      Guid.NewGuid(),
      KnowledgeSourceType.Catechism,
      "cic:1324",
      "CIC, n. 1324",
      "A Eucaristia é fonte e cume de toda a vida cristã.",
      0.95,
      KnowledgeMatchKind.ExactReference);

    var hit2 = new KnowledgeSearchHit(
      Guid.NewGuid(),
      KnowledgeSourceType.Bible,
      "biblia:Jo:6:51-58",
      "Jo 6,51-58",
      "Eu sou o pão vivo descido do céu.",
      0.86,
      KnowledgeMatchKind.SemanticVector);

    // O modelo citou CIC 1324 (recuperado) e inventou CIC 9999 (não recuperado).
    var answer = "A Eucaristia é fonte e cume da vida cristã (cf. CIC, n. 1324; CIC, n. 9999).";

    var citations = SourceCitationExtractor.ExtractVerifiedCitations(answer, [hit1, hit2]);

    Assert.Single(citations);
    Assert.Equal(hit1.ChunkId, citations[0].ChunkId);
    Assert.Equal("CIC, n. 1324", citations[0].CanonicalReference);
  }

  /// <summary>
  /// Quando o modelo responde fundamentado nos trechos mas sem repetir a sigla exata, preserva os hits recuperados ordenados por relevância.
  /// </summary>
  [Fact]
  public void ExtractVerifiedCitations_falls_back_to_retrieved_hits_when_none_explicitly_matched()
  {
    var hitLow = new KnowledgeSearchHit(
      Guid.NewGuid(),
      KnowledgeSourceType.Bible,
      "biblia:Mt:16:18-19",
      "Mt 16,18-19",
      "Tu és Pedro, e sobre esta pedra edificarei a minha Igreja.",
      0.81,
      KnowledgeMatchKind.SemanticVector);

    var hitHigh = new KnowledgeSearchHit(
      Guid.NewGuid(),
      KnowledgeSourceType.Catechism,
      "cic:881",
      "CIC, n. 881",
      "O Senhor fez de Simão, a quem deu o nome de Pedro, a pedra da sua Igreja.",
      0.94,
      KnowledgeMatchKind.SemanticVector);

    var citations = SourceCitationExtractor.ExtractVerifiedCitations(
      "Cristo instituiu Pedro como fundamento visível da Igreja.",
      [hitLow, hitHigh]);

    Assert.Equal(2, citations.Count);
    Assert.Equal("CIC, n. 881", citations[0].CanonicalReference);
    Assert.Equal("Mt 16,18-19", citations[1].CanonicalReference);
  }

  /// <summary>
  /// No modo estrito (confiança moderada), retorna vazio quando nenhum trecho candidato foi efetivamente citado na resposta.
  /// </summary>
  [Fact]
  public void ExtractVerifiedCitations_returns_empty_when_explicit_match_is_required_and_none_cited()
  {
    var candidate = new KnowledgeSearchHit(
      Guid.NewGuid(),
      KnowledgeSourceType.Catechism,
      "cic:2353",
      "CIC, n. 2353",
      "A fornicação é a união carnal fora do matrimônio.",
      0.56,
      KnowledgeMatchKind.SemanticVector);

    var uncited = SourceCitationExtractor.ExtractVerifiedCitations(
      "A Igreja ensina a virtude da castidade como caminho de amor autêntico.",
      [candidate],
      requireExplicitReferenceMatch: true);

    Assert.Empty(uncited);

    var cited = SourceCitationExtractor.ExtractVerifiedCitations(
      "O Catecismo trata desse ponto (cf. CIC, n. 2353).",
      [candidate],
      requireExplicitReferenceMatch: true);

    Assert.Single(cited);
    Assert.Equal("CIC, n. 2353", cited[0].CanonicalReference);
  }
}
