namespace Liturg.UI.Razor.Models;

/// <summary>
/// Resumo de sessão exibido na gaveta de histórico de conversas do Assistente.
/// </summary>
/// <param name="Id">Identificador único da sessão.</param>
/// <param name="Title">Título da conversa.</param>
/// <param name="LastActivityText">Descrição legível da última interação.</param>
/// <param name="MessageCount">Total de mensagens registradas na conversa.</param>
/// <param name="IsSelected">Indica se a sessão está aberta no momento.</param>
public sealed record AssistantSessionItemModel(
  Guid Id,
  string Title,
  string LastActivityText,
  int MessageCount,
  bool IsSelected = false);
