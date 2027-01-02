namespace Liturg.Modules.Assistant.Domain.Knowledge;

/// <summary>
/// Nível de confiança da base oficial recuperada para fundamentar a resposta do Assistente.
/// </summary>
public enum KnowledgeGroundingLevel
{
  /// <summary>
  /// Nenhum trecho indexado atingiu o limiar mínimo (aciona resposta de Nível 2 com doutrina católica geral e aviso explícito).
  /// </summary>
  None = 0,

  /// <summary>
  /// Trechos recuperados apenas na faixa de similaridade moderada (o LLM avalia relevância e cita apenas os utilizados).
  /// </summary>
  Moderate = 1,

  /// <summary>
  /// Ao menos um trecho exato ou acima do limiar forte de similaridade foi recuperado (grounding estrito nas fontes).
  /// </summary>
  Strong = 2
}
