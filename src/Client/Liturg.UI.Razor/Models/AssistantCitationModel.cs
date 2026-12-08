namespace Liturg.UI.Razor.Models;

/// <summary>
/// Citação verificável da Bíblia Católica ou do Catecismo da Igreja Católica exibida abaixo de uma resposta.
/// </summary>
/// <param name="ChunkId">Identificador do trecho recuperado.</param>
/// <param name="SourceType">Código da fonte (<c>CIC</c> ou <c>Biblia</c>).</param>
/// <param name="CanonicalReference">Referência canônica (ex.: <c>CIC, n. 1324</c>, <c>Jo 6,51-58</c>).</param>
/// <param name="Excerpt">Trecho integral recuperado para leitura imediata.</param>
/// <param name="RelevanceScore">Pontuação de relevância normalizada entre 0 e 1.</param>
public sealed record AssistantCitationModel(
  Guid ChunkId,
  string SourceType,
  string CanonicalReference,
  string Excerpt,
  double RelevanceScore)
{
  /// <summary>
  /// Rótulo legível da fonte para exibição no cartão expandido.
  /// </summary>
  public string SourceDisplayLabel =>
    string.Equals(SourceType, "CIC", StringComparison.OrdinalIgnoreCase)
      ? "Catecismo da Igreja Católica"
      : "Bíblia Católica";
}
