namespace Liturg.Client.Shared.Abstractions;

/// <summary>
/// Persiste localmente os identificadores de conquistas devocionais cuja celebração já foi exibida ao usuário.
/// </summary>
public interface IAchievementCelebrationStore
{
  /// <summary>
  /// Conjunto de identificadores de conquistas já celebradas neste aparelho.
  /// </summary>
  IReadOnlySet<string> CelebratedIds { get; }

  /// <summary>
  /// Carrega do armazenamento local os identificadores já celebrados.
  /// </summary>
  Task LoadAsync();

  /// <summary>
  /// Registra novos identificadores como celebrados e persiste o estado local.
  /// </summary>
  /// <param name="achievementIds">Identificadores das conquistas recém-celebradas.</param>
  Task MarkCelebratedAsync(IEnumerable<string> achievementIds);
}
