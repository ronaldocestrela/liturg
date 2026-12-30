using Liturg.Client.Shared.Abstractions;
using Liturg.SharedKernel;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Mantém o estado reativo do resumo acumulado de conquistas do Desafio da Bíblia no cliente
/// e coordena o registro idempotente de dias concluídos no Calendário Devocional e no modal celebrativo.
/// </summary>
public sealed class BibleChallengeAchievementsStateService : IDisposable
{
  private readonly AccountSessionService _accountSession;
  private readonly IBibleChallengeApiClient _api;
  private readonly IDevotionalActivityStore _activities;
  private readonly AccountSyncService _accountSync;
  private Task<Result<BibleChallengeAchievementsSnapshot>>? _inFlightRefresh;

  /// <summary>
  /// Evento disparado quando o resumo de conquistas do Desafio da Bíblia é atualizado.
  /// </summary>
  public event Action? Changed;

  /// <summary>
  /// Inicializa o serviço de estado de conquistas do Desafio da Bíblia.
  /// </summary>
  /// <param name="accountSession">Serviço de sessão autenticada.</param>
  /// <param name="api">Cliente HTTP do módulo Bible.</param>
  /// <param name="activities">Armazenamento local do log de atividades devocionais.</param>
  /// <param name="accountSync">Serviço de sincronização da conta.</param>
  public BibleChallengeAchievementsStateService(
    AccountSessionService accountSession,
    IBibleChallengeApiClient api,
    IDevotionalActivityStore activities,
    AccountSyncService accountSync)
  {
    _accountSession = accountSession ?? throw new ArgumentNullException(nameof(accountSession));
    _api = api ?? throw new ArgumentNullException(nameof(api));
    _activities = activities ?? throw new ArgumentNullException(nameof(activities));
    _accountSync = accountSync ?? throw new ArgumentNullException(nameof(accountSync));
    _accountSession.Changed += OnAccountSessionChanged;
  }

  /// <summary>
  /// Resumo acumulado atual das métricas do Desafio da Bíblia para avaliação de conquistas.
  /// </summary>
  public BibleChallengeAchievementsSnapshot Current { get; private set; } = BibleChallengeAchievementsSnapshot.Empty;

  /// <summary>
  /// Indica se o resumo já foi carregado ao menos uma vez na sessão atual.
  /// </summary>
  public bool IsLoaded { get; private set; }

  /// <summary>
  /// Atualiza o resumo de conquistas consultando <c>GET /api/v1/biblia/desafio</c> quando o usuário está autenticado.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resultado da atualização.</returns>
  public async Task<Result<BibleChallengeAchievementsSnapshot>> RefreshAsync(CancellationToken ct = default)
  {
    if (!_accountSession.IsAuthenticated)
    {
      Clear();
      return Result.Success(BibleChallengeAchievementsSnapshot.Empty);
    }

    var inFlight = _inFlightRefresh;
    if (inFlight is not null)
    {
      return await inFlight;
    }

    var task = FetchInternalAsync(ct);
    _inFlightRefresh = task;
    try
    {
      return await task;
    }
    finally
    {
      if (ReferenceEquals(_inFlightRefresh, task))
      {
        _inFlightRefresh = null;
      }
    }
  }

  /// <summary>
  /// Atualiza o snapshot local diretamente a partir de uma resposta já obtida pela tela do Desafio da Bíblia.
  /// </summary>
  /// <param name="snapshot">Novo resumo acumulado de conquistas.</param>
  public void UpdateSnapshot(BibleChallengeAchievementsSnapshot snapshot)
  {
    ArgumentNullException.ThrowIfNull(snapshot);
    Current = snapshot;
    IsLoaded = true;
    Changed?.Invoke();
  }

  /// <summary>
  /// Registra um dia concluído do Desafio da Bíblia no Calendário Devocional de forma idempotente,
  /// sincroniza com a conta, atualiza o resumo de conquistas e dispara novas celebrações quando aplicável.
  /// </summary>
  /// <param name="cycleId">Identificador do ciclo ativo.</param>
  /// <param name="dayNumber">Número sequencial do dia concluído.</param>
  /// <param name="completedOnDate">Data civil local da conclusão.</param>
  /// <param name="chapters">Capítulos do dia para composição do título no calendário.</param>
  /// <param name="completedAtUtc">Instante UTC da conclusão.</param>
  /// <param name="celebrationService">Serviço de celebração de conquistas opcional.</param>
  /// <param name="updatedSnapshot">Resumo acumulado já conhecido; quando <c>null</c>, consulta a API.</param>
  /// <param name="ct">Token de cancelamento.</param>
  public async Task RecordDayCompletedAsync(
    Guid cycleId,
    int dayNumber,
    DateOnly completedOnDate,
    IReadOnlyList<BibleDayChapterLabel>? chapters,
    DateTimeOffset completedAtUtc,
    AchievementCelebrationService? celebrationService = null,
    BibleChallengeAchievementsSnapshot? updatedSnapshot = null,
    CancellationToken ct = default)
  {
    IReadOnlySet<string>? beforeUnlocked = null;
    if (celebrationService is not null)
    {
      beforeUnlocked = await celebrationService.CaptureUnlockedSnapshotAsync();
    }

    await _activities.LoadAsync();
    var entry = BibleDevotionalActivityFactory.CreateEntry(
      cycleId,
      dayNumber,
      completedOnDate,
      chapters,
      completedAtUtc);
    await _activities.AddAsync(entry);

    try
    {
      await _accountSync.TrySyncActivitiesAsync(ct);
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
      // Em modo offline, o registro permanece salvo localmente até a próxima sincronização.
    }

    if (updatedSnapshot is not null)
    {
      UpdateSnapshot(updatedSnapshot);
    }
    else
    {
      await RefreshAsync(ct);
    }

    if (celebrationService is not null && beforeUnlocked is not null)
    {
      await celebrationService.CheckForNewAchievementsAsync(beforeUnlocked);
    }
  }

  /// <summary>
  /// Limpa o resumo em memória ao encerrar a sessão do usuário.
  /// </summary>
  public void Clear()
  {
    if (!IsLoaded && Current == BibleChallengeAchievementsSnapshot.Empty)
    {
      return;
    }

    Current = BibleChallengeAchievementsSnapshot.Empty;
    IsLoaded = false;
    Changed?.Invoke();
  }

  /// <inheritdoc />
  public void Dispose()
  {
    _accountSession.Changed -= OnAccountSessionChanged;
  }

  private async Task<Result<BibleChallengeAchievementsSnapshot>> FetchInternalAsync(CancellationToken ct)
  {
    var result = await _api.GetAchievementsSummaryAsync(ct);
    if (result.IsSuccess)
    {
      Current = result.Value;
      IsLoaded = true;
      Changed?.Invoke();
    }

    return result;
  }

  private void OnAccountSessionChanged()
  {
    if (!_accountSession.IsAuthenticated)
    {
      Clear();
    }
  }
}
