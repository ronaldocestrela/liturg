using Liturg.Client.Shared.Abstractions;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Models;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Detecta novas conquistas devocionais alcançadas localmente e gerencia a fila de exibição do modal de congratulação.
/// </summary>
public sealed class AchievementCelebrationService(
  IRosaryCompletionStore completions,
  IFavoritesStore favorites,
  IAchievementCelebrationStore celebratedStore,
  IClock clock,
  BibleChallengeAchievementsStateService? bibleAchievements = null)
{
  private readonly Queue<AccountAchievementModel> _queue = new();

  /// <summary>
  /// Conquista atualmente em exibição no modal, ou <see langword="null"/> quando não há celebração pendente.
  /// </summary>
  public AccountAchievementModel? Current => _queue.Count > 0 ? _queue.Peek() : null;

  /// <summary>
  /// Posição (base 1) da conquista atual dentro do lote em exibição, ou 0 quando a fila está vazia.
  /// </summary>
  public int CurrentIndex { get; private set; }

  /// <summary>
  /// Total de conquistas acumuladas no lote atual, ou 0 quando a fila está vazia.
  /// </summary>
  public int TotalInBatch { get; private set; }

  /// <summary>
  /// Notifica o layout quando o estado da fila de conquistas muda.
  /// </summary>
  public event Action? Changed;

  /// <summary>
  /// Captura os identificadores das conquistas atualmente desbloqueadas antes de uma ação local do usuário.
  /// </summary>
  /// <returns>Conjunto de identificadores já desbloqueados antes da mutação.</returns>
  public async Task<IReadOnlySet<string>> CaptureUnlockedSnapshotAsync()
  {
    await completions.LoadAsync();
    await favorites.LoadAsync();

    var evaluated = EvaluateCurrent();
    return evaluated
      .Where(a => a.IsUnlocked)
      .Select(a => a.Id)
      .ToHashSet(StringComparer.OrdinalIgnoreCase);
  }

  /// <summary>
  /// Reavalia as conquistas após uma ação local e enfileira as recém-alcançadas que ainda não foram celebradas.
  /// </summary>
  /// <param name="previouslyUnlockedIds">Snapshot de identificadores já desbloqueados antes da ação.</param>
  public async Task CheckForNewAchievementsAsync(IReadOnlySet<string> previouslyUnlockedIds)
  {
    await completions.LoadAsync();
    await favorites.LoadAsync();
    await celebratedStore.LoadAsync();

    var evaluated = EvaluateCurrent();
    var newlyUnlocked = evaluated
      .Where(a => a.IsUnlocked
        && !previouslyUnlockedIds.Contains(a.Id)
        && !celebratedStore.CelebratedIds.Contains(a.Id))
      .ToList();

    if (newlyUnlocked.Count == 0)
    {
      return;
    }

    await celebratedStore.MarkCelebratedAsync(newlyUnlocked.Select(a => a.Id));

    var wasEmpty = _queue.Count == 0;
    foreach (var achievement in newlyUnlocked)
    {
      _queue.Enqueue(achievement);
    }

    if (wasEmpty)
    {
      CurrentIndex = 1;
      TotalInBatch = newlyUnlocked.Count;
    }
    else
    {
      TotalInBatch += newlyUnlocked.Count;
    }

    Changed?.Invoke();
  }

  /// <summary>
  /// Dispensa a conquista atual e avança para a próxima da fila, se houver.
  /// </summary>
  public void DismissCurrent()
  {
    if (_queue.Count == 0)
    {
      return;
    }

    _queue.Dequeue();
    if (_queue.Count == 0)
    {
      CurrentIndex = 0;
      TotalInBatch = 0;
    }
    else
    {
      CurrentIndex++;
    }

    Changed?.Invoke();
  }

  /// <summary>
  /// Encerra imediatamente toda a fila de celebrações pendentes.
  /// </summary>
  public void ClearAll()
  {
    if (_queue.Count == 0 && CurrentIndex == 0 && TotalInBatch == 0)
    {
      return;
    }

    _queue.Clear();
    CurrentIndex = 0;
    TotalInBatch = 0;
    Changed?.Invoke();
  }

  private IReadOnlyList<AccountAchievementModel> EvaluateCurrent()
  {
    var favoritesMilestoneDate = favorites.MilestoneReachedDate
      ?? (favorites.PrayerIds.Count >= 3 ? clock.Today : null);

    return AccountAchievementsEvaluator.Evaluate(
      completions.Entries,
      favorites.PrayerIds.Count,
      favoritesMilestoneDate,
      bibleProgress: bibleAchievements?.Current);
  }
}
