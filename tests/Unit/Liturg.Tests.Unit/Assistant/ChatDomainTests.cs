using Liturg.Modules.Assistant.Domain.Chat;
using Liturg.Modules.Assistant.Domain.Knowledge;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Testes unitários das entidades, value objects e invariantes de domínio do chat conversacional do Assistente.
/// </summary>
public sealed class ChatDomainTests
{
  private static readonly DateTimeOffset FixedNow = new(2026, 12, 8, 15, 0, 0, TimeSpan.Zero);

  /// <summary>
  /// Garante que uma nova sessão usa título padrão sóbrio quando omitido e valida o identificador de usuário.
  /// </summary>
  [Fact]
  public void Create_session_uses_default_title_and_rejects_empty_user()
  {
    var invalid = ChatSession.Create(Guid.Empty, null, FixedNow);
    Assert.True(invalid.IsFailure);
    Assert.Equal(ChatErrors.InvalidUserId.Code, invalid.Error.Code);

    var userId = Guid.NewGuid();
    var valid = ChatSession.Create(userId, null, FixedNow);
    Assert.True(valid.IsSuccess);
    Assert.Equal(userId, valid.Value.UserId);
    Assert.Equal(ChatSession.DefaultTitle, valid.Value.Title);
    Assert.Equal(FixedNow, valid.Value.CreatedAtUtc);
    Assert.Equal(FixedNow, valid.Value.LastMessageAtUtc);
    Assert.True(valid.Value.BelongsTo(userId));
    Assert.False(valid.Value.BelongsTo(Guid.NewGuid()));
  }

  /// <summary>
  /// Garante que o registro de uma troca concluída adiciona pergunta e resposta, atualiza o título padrão e o timestamp.
  /// </summary>
  [Fact]
  public void RecordCompletedExchange_updates_title_messages_and_timestamp()
  {
    var userId = Guid.NewGuid();
    var session = ChatSession.Create(userId, null, FixedNow).Value;
    var citation = SourceCitation.FromSearchHit(
      new KnowledgeSearchHit(
        Guid.NewGuid(),
        KnowledgeSourceType.Catechism,
        "cic:1324",
        "CIC, n. 1324",
        "A Eucaristia é fonte e cume de toda a vida cristã.",
        1.0,
        KnowledgeMatchKind.ExactReference)).Value;

    var exchangeTime = FixedNow.AddMinutes(3);
    var result = session.RecordCompletedExchange(
      "O que o Catecismo ensina sobre a Eucaristia?",
      "A Eucaristia é fonte e cume de toda a vida cristã (cf. CIC, n. 1324).",
      [citation],
      tokensUsed: 240,
      nowUtc: exchangeTime);

    Assert.True(result.IsSuccess);
    Assert.Equal(2, session.Messages.Count);
    Assert.Equal(ChatMessageRole.User, session.Messages[0].Role);
    Assert.Equal(ChatMessageRole.Assistant, session.Messages[1].Role);
    Assert.Single(session.Messages[1].Citations);
    Assert.Equal(240, session.Messages[1].TokensUsed);
    Assert.Equal(exchangeTime, session.LastMessageAtUtc);
    Assert.Equal("O que o Catecismo ensina sobre a Eucaristia?", session.Title);
  }

  /// <summary>
  /// Garante que perguntas vazias ou acima do limite configurado falham com ErrorType.Validation.
  /// </summary>
  [Fact]
  public void SanitizeAndValidateQuestion_rejects_empty_and_overlong_questions()
  {
    var empty = AssistantPromptBuilder.SanitizeAndValidateQuestion("   \t\r\n ", 2000);
    Assert.True(empty.IsFailure);
    Assert.Equal(ErrorType.Validation, empty.Error.ErrorType);
    Assert.Equal(ChatErrors.EmptyQuestion.Code, empty.Error.Code);

    var tooLong = AssistantPromptBuilder.SanitizeAndValidateQuestion(new string('a', 201), 200);
    Assert.True(tooLong.IsFailure);
    Assert.Equal(ChatErrors.QuestionTooLong.Code, tooLong.Error.Code);

    var valid = AssistantPromptBuilder.SanitizeAndValidateQuestion("  O que diz\0\t Jo 6,51?  ", 200);
    Assert.True(valid.IsSuccess);
    Assert.Equal("O que diz Jo 6,51?", valid.Value);
  }

  /// <summary>
  /// Garante que SourceCitation limita o tamanho do excerpt sem corromper o texto.
  /// </summary>
  [Fact]
  public void SourceCitation_truncates_long_excerpt_cleanly()
  {
    var longContent = new string('x', 500);
    var hit = new KnowledgeSearchHit(
      Guid.NewGuid(),
      KnowledgeSourceType.Bible,
      "biblia:Jo:6:51-58",
      "Jo 6,51-58",
      longContent,
      0.88,
      KnowledgeMatchKind.SemanticVector);

    var citationResult = SourceCitation.FromSearchHit(hit, maxExcerptLength: 100);
    Assert.True(citationResult.IsSuccess);
    Assert.True(citationResult.Value.Excerpt.Length <= 100);
    Assert.EndsWith("...", citationResult.Value.Excerpt, StringComparison.Ordinal);
  }
}
