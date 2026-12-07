namespace Liturg.UI.Razor.Models;

/// <summary>
/// Abas de navegação disponíveis na tela dedicada de Conta.
/// </summary>
public enum AccountTabKind
{
  /// <summary>
  /// Aba de informações de usuário, acesso e sincronização.
  /// </summary>
  Perfil,

  /// <summary>
  /// Aba de orações favoritas do usuário.
  /// </summary>
  Favoritos,

  /// <summary>
  /// Aba de conquistas e marcos devocionais.
  /// </summary>
  Conquistas,

  /// <summary>
  /// Aba de calendário com o registro cronológico de atividades devocionais.
  /// </summary>
  Calendario
}
