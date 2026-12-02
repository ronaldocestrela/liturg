namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Conflito de sincronização pendente de decisão do usuário.
/// </summary>
public interface IAccountConflictState
{
  /// <summary>
  /// Indica conflito aberto.
  /// </summary>
  bool HasConflict { get; }

  /// <summary>
  /// Título do documento em conflito.
  /// </summary>
  string? DocumentTitle { get; }

  /// <summary>
  /// Resumo da cópia no aparelho.
  /// </summary>
  string? DeviceSummary { get; }

  /// <summary>
  /// Resumo da cópia na conta.
  /// </summary>
  string? AccountSummary { get; }

  /// <summary>
  /// Notifica alteração.
  /// </summary>
  event Action? Changed;

  /// <summary>
  /// Registra conflito de favoritos.
  /// </summary>
  void SetFavoritesConflict(IReadOnlyList<string> device, IReadOnlyList<string> account);

  /// <summary>
  /// Limpa estado.
  /// </summary>
  void Clear();
}