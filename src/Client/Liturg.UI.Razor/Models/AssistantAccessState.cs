namespace Liturg.UI.Razor.Models;

/// <summary>
/// Estado de acesso à tela do Assistente Bíblico e Catequético.
/// </summary>
public enum AssistantAccessState
{
  /// <summary>
  /// Verificando sessão e status de assinatura no servidor.
  /// </summary>
  Loading,

  /// <summary>
  /// Usuário não autenticado; exibe apresentação e convite para entrar na conta.
  /// </summary>
  Unauthenticated,

  /// <summary>
  /// Usuário autenticado sem assinatura ativa; exibe paywall sóbrio com opção de assinar.
  /// </summary>
  Paywall,

  /// <summary>
  /// Assinante ativo liberado para conversar com o Assistente.
  /// </summary>
  Active,

  /// <summary>
  /// Dispositivo sem conectividade com o servidor; Assistente indisponível offline.
  /// </summary>
  Offline,

  /// <summary>
  /// Falha temporária ao verificar o status de assinatura no servidor; permite nova tentativa.
  /// </summary>
  Error
}
