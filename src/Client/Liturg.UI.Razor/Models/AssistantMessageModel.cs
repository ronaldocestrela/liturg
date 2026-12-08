namespace Liturg.UI.Razor.Models;

/// <summary>
/// Mensagem individual renderizada na conversa com o Assistente.
/// </summary>
/// <param name="Id">Identificador único da mensagem (ou temporário durante streaming).</param>
/// <param name="IsUser">Indica se a mensagem foi enviada pelo usuário (<c>true</c>) ou pelo Assistente (<c>false</c>).</param>
/// <param name="Content">Conteúdo textual da mensagem.</param>
/// <param name="Citations">Citações verificadas vinculadas à resposta do Assistente.</param>
/// <param name="IsStreaming">Indica que a resposta ainda está recebendo tokens via SSE.</param>
/// <param name="CreatedAtText">Horário ou rótulo discreto formatado para exibição.</param>
public sealed record AssistantMessageModel(
  Guid Id,
  bool IsUser,
  string Content,
  IReadOnlyList<AssistantCitationModel> Citations,
  bool IsStreaming = false,
  string? CreatedAtText = null);
