namespace Liturg.UI.Razor.Models;

/// <summary>
/// Destino principal da navegação inferior ou lateral.
/// </summary>
public enum NavigationDestination
{
  /// <summary>
  /// Tela de liturgia diária.
  /// </summary>
  Liturgia,

  /// <summary>
  /// Hub e player de terços.
  /// </summary>
  Tercos,

  /// <summary>
  /// Lista e detalhe de orações.
  /// </summary>
  Oracoes,

  /// <summary>
  /// Assistente Bíblico e Catequético com RAG.
  /// </summary>
  Assistente,

  /// <summary>
  /// Acesso, perfil e sincronização da conta.
  /// </summary>
  Conta
}