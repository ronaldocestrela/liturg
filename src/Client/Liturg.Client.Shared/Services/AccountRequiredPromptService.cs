using System.Globalization;
using Liturg.Client.Shared.Abstractions;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Models;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Coordena o modal de recurso exclusivo para usuários logados e a conclusão automática da ação pendente após autenticação.
/// </summary>
public sealed class AccountRequiredPromptService
{
  private readonly IPendingAccountActionStore _pendingStore;
  private readonly IDevotionalActivityStore _activities;
  private readonly IFavoritesStore _favorites;
  private readonly IRosaryCompletionStore _completions;
  private readonly AccountSyncService _accountSync;
  private readonly AchievementCelebrationService _achievementCelebration;
  private readonly ShareFeedbackService _shareFeedback;
  private readonly IClock _clock;
  private readonly Func<DateTimeOffset> _utcNow;

  private PendingAccountAction? _modalAction;
  private PendingAccountAction? _activePending;
  private bool _pendingLoaded;
  private bool _isExternalAuthInProgress;

  /// <summary>
  /// Inicializa o coordenador com as dependências do cliente compartilhado.
  /// </summary>
  public AccountRequiredPromptService(
    IPendingAccountActionStore pendingStore,
    IDevotionalActivityStore activities,
    IFavoritesStore favorites,
    IRosaryCompletionStore completions,
    AccountSyncService accountSync,
    AchievementCelebrationService achievementCelebration,
    ShareFeedbackService shareFeedback,
    IClock clock,
    Func<DateTimeOffset>? utcNow = null)
  {
    _pendingStore = pendingStore;
    _activities = activities;
    _favorites = favorites;
    _completions = completions;
    _accountSync = accountSync;
    _achievementCelebration = achievementCelebration;
    _shareFeedback = shareFeedback;
    _clock = clock;
    _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
  }

  /// <summary>
  /// Notifica mudanças no estado do modal ou da ação pendente.
  /// </summary>
  public event Action? Changed;

  /// <summary>
  /// Indica se o modal de conta exclusiva está aberto no momento.
  /// </summary>
  public bool IsOpen => _modalAction is not null;

  /// <summary>
  /// Ação pendente atualmente persistida aguardando autenticação, se houver e não expirada.
  /// </summary>
  public PendingAccountAction? ActivePendingAction
  {
    get
    {
      if (_activePending is null || _activePending.IsExpired(_utcNow()))
      {
        return null;
      }

      return _activePending;
    }
  }

  /// <summary>
  /// Constrói o modelo de apresentação atual para <c>AccountRequiredModal</c>.
  /// </summary>
  public AccountRequiredModalModel BuildModalModel() =>
    _modalAction is null
      ? new AccountRequiredModalModel(false, AccountRequiredActionKind.LiturgyCompletion)
      : new AccountRequiredModalModel(true, _modalAction.Kind, _modalAction.Title);

  /// <summary>
  /// Abre o modal informando que a ação exige conta autenticada.
  /// </summary>
  public void Open(PendingAccountAction action)
  {
    _modalAction = action;
    Changed?.Invoke();
  }

  /// <summary>
  /// Fecha o modal sem iniciar a transição para a tela de conta.
  /// </summary>
  public void Close()
  {
    if (_modalAction is null)
    {
      return;
    }

    _modalAction = null;
    Changed?.Invoke();
  }

  /// <summary>
  /// Persiste a ação que abriu o modal, fecha o modal e retorna a rota <c>/conta</c> no modo solicitado.
  /// </summary>
  public async Task<string> CommitPendingAndBuildRouteAsync(bool registerMode)
  {
    if (_modalAction is { } action)
    {
      _activePending = action;
      _pendingLoaded = true;
      await _pendingStore.SaveAsync(action);
    }

    _modalAction = null;
    Changed?.Invoke();
    return AccountTabNavigation.ToAuthRoute(registerMode);
  }

  /// <summary>
  /// Garante que qualquer ação pendente persistida foi carregada e descarta caso tenha expirado.
  /// </summary>
  public async Task EnsurePendingLoadedAsync()
  {
    if (!_pendingLoaded)
    {
      _activePending = await _pendingStore.LoadAsync();
      _pendingLoaded = true;
    }

    if (_activePending is not null && _activePending.IsExpired(_utcNow()))
    {
      await ClearPendingAsync();
    }
  }

  /// <summary>
  /// Retorna a mensagem discreta de banner para a tela <c>/conta</c>, ou <c>null</c> se não houver ação pendente válida.
  /// </summary>
  public string? GetActivePendingNotice() => ActivePendingAction?.BuildAccountNotice();

  /// <summary>
  /// Sinaliza se um fluxo de login social está em andamento para evitar descarte indevido durante o redirecionamento.
  /// </summary>
  public void SetExternalAuthInProgress(bool inProgress)
  {
    _isExternalAuthInProgress = inProgress;
  }

  /// <summary>
  /// Descarta a ação pendente caso o usuário navegue para fora de <c>/conta</c> sem autenticar.
  /// </summary>
  public async Task DiscardPendingIfNotOnAccountAsync(string? currentUri)
  {
    if (_isExternalAuthInProgress)
    {
      return;
    }

    await EnsurePendingLoadedAsync();
    if (_activePending is null)
    {
      return;
    }

    if (IsAccountRoute(currentUri))
    {
      return;
    }

    await ClearPendingAsync();
  }

  /// <summary>
  /// Consome e executa de forma idempotente a ação pendente após autenticação bem-sucedida, retornando o caminho de origem.
  /// </summary>
  public async Task<string?> CompletePendingAfterAuthAsync(CancellationToken ct)
  {
    await EnsurePendingLoadedAsync();
    var action = _activePending;
    await ClearPendingAsync();

    if (action is null || action.IsExpired(_utcNow()))
    {
      return null;
    }

    await ExecuteActionAsync(action, ct);
    _shareFeedback.Show(action.BuildConfirmationToast());
    return PendingAccountAction.SanitizeReturnPath(action.ReturnPath);
  }

  private async Task ExecuteActionAsync(PendingAccountAction action, CancellationToken ct)
  {
    switch (action.Kind)
    {
      case AccountRequiredActionKind.LiturgyCompletion:
        await ExecuteLiturgyCompletionAsync(action, ct);
        break;

      case AccountRequiredActionKind.PrayerCompletion:
        await ExecutePrayerCompletionAsync(action, ct);
        break;

      case AccountRequiredActionKind.PrayerFavorite:
        await ExecutePrayerFavoriteAsync(action, ct);
        break;

      case AccountRequiredActionKind.RosaryCompletion:
        await ExecuteRosaryCompletionAsync(action, ct);
        break;
    }
  }

  private async Task ExecuteLiturgyCompletionAsync(PendingAccountAction action, CancellationToken ct)
  {
    await _activities.LoadAsync();
    var date = ParseDateOrFallback(action.DateIso, _clock.Today);
    if (_activities.HasLiturgyCompleted(date))
    {
      return;
    }

    var title = string.IsNullOrWhiteSpace(action.Title) ? "Liturgia do Dia" : action.Title;
    await _activities.AddAsync(new LocalDevotionalActivity(
      Guid.NewGuid(),
      IDevotionalActivityStore.LiturgyKind,
      date,
      null,
      title,
      _utcNow()));

    await TrySyncSafelyAsync(() => _accountSync.TrySyncActivitiesAsync(ct));
  }

  private async Task ExecutePrayerCompletionAsync(PendingAccountAction action, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(action.PrayerId))
    {
      return;
    }

    await _activities.LoadAsync();
    var date = ParseDateOrFallback(action.DateIso, _clock.Today);
    if (_activities.HasPrayerCompletedOn(action.PrayerId, date))
    {
      return;
    }

    var title = string.IsNullOrWhiteSpace(action.Title) ? action.PrayerId : action.Title;
    await _activities.AddAsync(new LocalDevotionalActivity(
      Guid.NewGuid(),
      IDevotionalActivityStore.PrayerKind,
      date,
      action.PrayerId,
      title,
      _utcNow()));

    await TrySyncSafelyAsync(() => _accountSync.TrySyncActivitiesAsync(ct));
  }

  private async Task ExecutePrayerFavoriteAsync(PendingAccountAction action, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(action.PrayerId))
    {
      return;
    }

    await _favorites.LoadAsync();
    if (_favorites.IsFavorite(action.PrayerId))
    {
      return;
    }

    var beforeUnlocked = await _achievementCelebration.CaptureUnlockedSnapshotAsync();
    await _favorites.ToggleAsync(action.PrayerId);
    await _achievementCelebration.CheckForNewAchievementsAsync(beforeUnlocked);
    await TrySyncSafelyAsync(() => _accountSync.TrySyncFavoritesAsync(ct));
  }

  private async Task ExecuteRosaryCompletionAsync(PendingAccountAction action, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(action.RosaryKindToken) || string.IsNullOrWhiteSpace(action.MysterySetToken))
    {
      return;
    }

    await _completions.LoadAsync();
    var beforeUnlocked = await _achievementCelebration.CaptureUnlockedSnapshotAsync();
    await _completions.AddAsync(new LocalRosaryCompletion(
      Guid.NewGuid(),
      action.RosaryKindToken,
      action.MysterySetToken,
      _utcNow()));
    await _achievementCelebration.CheckForNewAchievementsAsync(beforeUnlocked);
    await TrySyncSafelyAsync(() => _accountSync.TrySyncCompletionsAsync(ct));
  }

  private async Task ClearPendingAsync()
  {
    var hadPending = _activePending is not null;
    _activePending = null;
    _pendingLoaded = true;
    await _pendingStore.ClearAsync();
    if (hadPending)
    {
      Changed?.Invoke();
    }
  }

  private static async Task TrySyncSafelyAsync(Func<Task> syncAction)
  {
    try
    {
      await syncAction();
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
      // Em modo offline, o registro permanece salvo localmente até a próxima sincronização.
    }
  }

  private static DateOnly ParseDateOrFallback(string? iso, DateOnly fallback) =>
    !string.IsNullOrWhiteSpace(iso)
    && DateOnly.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
      ? parsed
      : fallback;

  private static bool IsAccountRoute(string? uri)
  {
    if (string.IsNullOrWhiteSpace(uri))
    {
      return false;
    }

    string path;
    if (Uri.TryCreate(uri, UriKind.Absolute, out var absolute))
    {
      path = absolute.AbsolutePath;
    }
    else
    {
      var queryIdx = uri.IndexOfAny(['?', '#']);
      path = queryIdx >= 0 ? uri[..queryIdx] : uri;
      if (!path.StartsWith('/'))
      {
        path = "/" + path;
      }
    }

    return path.Equals("/conta", StringComparison.OrdinalIgnoreCase)
      || path.StartsWith("/conta/", StringComparison.OrdinalIgnoreCase);
  }
}
