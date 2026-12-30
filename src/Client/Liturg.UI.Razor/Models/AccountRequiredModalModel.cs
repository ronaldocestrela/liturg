namespace Liturg.UI.Razor.Models;

/// <summary>
/// Ação devocional que exige conta autenticada no aplicativo.
/// </summary>
public enum AccountRequiredActionKind
{
  /// <summary>
  /// Marcar a leitura da Liturgia do Dia como concluída.
  /// </summary>
  LiturgyCompletion,

  /// <summary>
  /// Marcar uma oração como rezada.
  /// </summary>
  PrayerCompletion,

  /// <summary>
  /// Salvar uma oração na lista de favoritos.
  /// </summary>
  PrayerFavorite,

  /// <summary>
  /// Registrar a conclusão de um terço no histórico.
  /// </summary>
  RosaryCompletion
}

/// <summary>
/// Estado de apresentação do modal que informa que a ação é exclusiva para usuários logados.
/// </summary>
/// <param name="IsOpen">Indica se o modal está aberto.</param>
/// <param name="ActionKind">Ação que motivou a exibição do modal.</param>
/// <param name="ItemTitle">Título opcional do item relacionado (oração, liturgia ou terço).</param>
public sealed record AccountRequiredModalModel(
  bool IsOpen,
  AccountRequiredActionKind ActionKind,
  string? ItemTitle = null);
