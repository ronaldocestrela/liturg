namespace Liturg.Modules.Assistant.Domain.Chat;

/// <summary>
/// Papel do autor de uma mensagem dentro de uma sessão conversacional do Assistente.
/// </summary>
public enum ChatMessageRole
{
  /// <summary>
  /// Mensagem enviada pelo assinante.
  /// </summary>
  User = 1,

  /// <summary>
  /// Resposta gerada pelo Assistente Bíblico e Catequético.
  /// </summary>
  Assistant = 2
}

/// <summary>
/// Extensões de conversão canônica para <see cref="ChatMessageRole"/>.
/// </summary>
public static class ChatMessageRoleExtensions
{
  /// <summary>
  /// Converte o papel da mensagem para o identificador textual persistido e exposto na API.
  /// </summary>
  /// <param name="role">Papel da mensagem.</param>
  /// <returns><c>"user"</c> ou <c>"assistant"</c>.</returns>
  public static string ToCanonicalCode(this ChatMessageRole role) =>
    role switch
    {
      ChatMessageRole.User => "user",
      ChatMessageRole.Assistant => "assistant",
      _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Papel de mensagem desconhecido.")
    };

  /// <summary>
  /// Converte um identificador textual persistido de volta para <see cref="ChatMessageRole"/>.
  /// </summary>
  /// <param name="code">Código textual (<c>user</c> ou <c>assistant</c>).</param>
  /// <returns>Valor correspondente de <see cref="ChatMessageRole"/>.</returns>
  public static ChatMessageRole ParseCanonicalCode(string code) =>
    code?.Trim().ToLowerInvariant() switch
    {
      "user" => ChatMessageRole.User,
      "assistant" => ChatMessageRole.Assistant,
      _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Código de papel de mensagem inválido.")
    };
}
