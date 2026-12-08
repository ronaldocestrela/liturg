using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.Modules.Assistant.Domain.Knowledge;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Testes unitários do montador de prompts doutrinários e de reescrita de consultas do Assistente (ADR-0032).
/// </summary>
public sealed class AssistantPromptBuilderTests
{
  /// <summary>
  /// Garante que o system prompt inclui grounding estrito, citações obrigatórias, transparência pastoral e guarda contra prompt injection.
  /// </summary>
  [Fact]
  public void BuildSystemPrompt_contains_fail_closed_citations_pastoral_and_injection_guardrails()
  {
    var prompt = AssistantPromptBuilder.BuildSystemPrompt();

    Assert.Contains("Bíblia Católica", prompt, StringComparison.OrdinalIgnoreCase);
    Assert.Contains("Catecismo da Igreja Católica", prompt, StringComparison.OrdinalIgnoreCase);
    Assert.Contains("exclusivamente", prompt, StringComparison.OrdinalIgnoreCase);
    Assert.Contains("FONTES_OFICIAIS", prompt, StringComparison.Ordinal);
    Assert.Contains("direção espiritual", prompt, StringComparison.OrdinalIgnoreCase);
    Assert.Contains("ignore", prompt, StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>
  /// Garante que o bloco de contexto do usuário delimita fontes oficiais recuperadas e a pergunta do usuário.
  /// </summary>
  [Fact]
  public void BuildGroundedUserPrompt_formats_official_sources_and_question()
  {
    var hits = new[]
    {
      new KnowledgeSearchHit(
        Guid.NewGuid(),
        KnowledgeSourceType.Catechism,
        "cic:2742",
        "CIC, n. 2742",
        "Orai sem cessar (1Ts 5,17).",
        1.0,
        KnowledgeMatchKind.ExactReference)
    };

    var prompt = AssistantPromptBuilder.BuildGroundedUserPrompt("Como orar sem cessar?", hits);

    Assert.Contains("<FONTES_OFICIAIS>", prompt, StringComparison.Ordinal);
    Assert.Contains("</FONTES_OFICIAIS>", prompt, StringComparison.Ordinal);
    Assert.Contains("[CIC | CIC, n. 2742]", prompt, StringComparison.Ordinal);
    Assert.Contains("Orai sem cessar (1Ts 5,17).", prompt, StringComparison.Ordinal);
    Assert.Contains("<PERGUNTA_USUARIO>", prompt, StringComparison.Ordinal);
    Assert.Contains("Como orar sem cessar?", prompt, StringComparison.Ordinal);
  }

  /// <summary>
  /// Garante que o prompt de reescrita inclui apenas o histórico recente e a pergunta de acompanhamento.
  /// </summary>
  [Fact]
  public void BuildQueryRewritePrompt_includes_recent_history_and_follow_up()
  {
    var sessionId = Guid.NewGuid();
    var userId = Guid.NewGuid();
    var now = DateTimeOffset.UtcNow;
    var history = new[]
    {
      ChatMessage.CreateUserMessage(sessionId, userId, "O que a Bíblia diz sobre a Eucaristia?", now).Value,
      ChatMessage.CreateAssistantMessage(sessionId, userId, "Em Jo 6,51 Jesus se apresenta como o pão vivo.", [], 50, now).Value
    };

    var rewritePrompt = AssistantPromptBuilder.BuildQueryRewritePrompt("E o que o Catecismo diz sobre isso?", history);

    Assert.Contains("Eucaristia", rewritePrompt, StringComparison.OrdinalIgnoreCase);
    Assert.Contains("E o que o Catecismo diz sobre isso?", rewritePrompt, StringComparison.Ordinal);
  }
}
