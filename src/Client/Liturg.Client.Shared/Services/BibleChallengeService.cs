using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Models;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Resultado da leitura de um dia do Desafio da Bíblia indicando se o texto veio ao vivo da API ou do cache local offline.
/// </summary>
/// <param name="Reading">Leitura completa do dia (capítulos e versículos).</param>
/// <param name="Origin">Origem dos dados (<see cref="ContentOriginKind.AoVivo"/> ou <see cref="ContentOriginKind.CatalogoOffline"/>).</param>
public sealed record BibleDayReadingLoadResult(
  BibleDayReadingJson Reading,
  ContentOriginKind Origin);

/// <summary>
/// Resultado da leitura de um capítulo bíblico individual indicando se veio ao vivo ou do cache local offline.
/// </summary>
/// <param name="Chapter">Texto integral e metadados do capítulo.</param>
/// <param name="Origin">Origem dos dados (<see cref="ContentOriginKind.AoVivo"/> ou <see cref="ContentOriginKind.CatalogoOffline"/>).</param>
public sealed record BibleChapterLoadResult(
  BibleChapterTextJson Chapter,
  ContentOriginKind Origin);

/// <summary>
/// Serviço de coordenação do Desafio da Bíblia em 1 Ano nos clientes Web/PWA e Mobile MAUI:
/// gerencia estado ativo, cache local inteligente com pré-carregamento em segundo plano, fallback offline
/// e integração automática com o Calendário Devocional (<c>DESAFIO_BIBLIA</c>) e Conquistas.
/// </summary>
public sealed class BibleChallengeService : IDisposable
{
  private readonly IBibleChallengeApiClient _api;
  private readonly IBibleChapterCacheStore _cache;
  private readonly AccountSessionService _accountSession;
  private readonly BibleChallengeAchievementsStateService _achievementsState;
  private readonly AchievementCelebrationService _celebrations;
  private readonly IClock _clock;

  /// <summary>
  /// Evento disparado quando o estado consolidado do desafio ativo muda (para atualizar /biblia, /liturgia e /conta).
  /// </summary>
  public event Action? Changed;

  /// <summary>
  /// Inicializa o serviço de coordenação do Desafio da Bíblia.
  /// </summary>
  /// <param name="api">Cliente HTTP dos endpoints <c>/api/v1/biblia/*</c>.</param>
  /// <param name="cache">Armazenamento local inteligente (LRU) de capítulos.</param>
  /// <param name="accountSession">Serviço de sessão autenticada.</param>
  /// <param name="achievementsState">Serviço de conquistas e registro devocional do desafio.</param>
  /// <param name="celebrations">Serviço do modal celebrativo de conquistas.</param>
  /// <param name="clock">Relógio para data civil local.</param>
  public BibleChallengeService(
    IBibleChallengeApiClient api,
    IBibleChapterCacheStore cache,
    AccountSessionService accountSession,
    BibleChallengeAchievementsStateService achievementsState,
    AchievementCelebrationService celebrations,
    IClock clock)
  {
    _api = api ?? throw new ArgumentNullException(nameof(api));
    _cache = cache ?? throw new ArgumentNullException(nameof(cache));
    _accountSession = accountSession ?? throw new ArgumentNullException(nameof(accountSession));
    _achievementsState = achievementsState ?? throw new ArgumentNullException(nameof(achievementsState));
    _celebrations = celebrations ?? throw new ArgumentNullException(nameof(celebrations));
    _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    _accountSession.Changed += OnAccountSessionChanged;
  }

  /// <summary>
  /// Última visão consolidada carregada do Desafio da Bíblia para o usuário autenticado.
  /// </summary>
  public ActiveBibleChallengeJson? CurrentChallenge { get; private set; }

  /// <summary>
  /// Indica se a última tentativa de consulta ao desafio encontrou falha de conexão.
  /// </summary>
  public bool IsOffline { get; private set; }

  /// <summary>
  /// Atualiza o estado consolidado do Desafio da Bíblia a partir da API.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resultado com o estado consolidado ou erro previsível.</returns>
  public async Task<Result<ActiveBibleChallengeJson>> RefreshChallengeAsync(CancellationToken ct = default)
  {
    if (!_accountSession.IsAuthenticated)
    {
      Clear();
      return Result.Failure<ActiveBibleChallengeJson>(
        new Error("bible.unauthorized", "É necessário estar autenticado.", ErrorType.Validation));
    }

    var result = await _api.GetActiveChallengeAsync(_clock.Today, ct);
    if (result.IsSuccess)
    {
      ApplyChallengeSnapshot(result.Value);
    }
    else if (result.Error.Code == BibleChallengeApiClient.OfflineErrorCode)
    {
      IsOffline = true;
      Changed?.Invoke();
    }

    return result;
  }

  /// <summary>
  /// Inicia um novo ciclo do Desafio da Bíblia em 1 Ano.
  /// </summary>
  /// <param name="startDate">Data de início escolhida pelo usuário.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resultado com o novo ciclo ativo.</returns>
  public async Task<Result<ActiveBibleChallengeJson>> StartChallengeAsync(
    DateOnly startDate,
    CancellationToken ct = default)
  {
    var result = await _api.StartChallengeAsync(startDate, _clock.Today, ct);
    if (result.IsSuccess)
    {
      ApplyChallengeSnapshot(result.Value);
    }

    return result;
  }

  /// <summary>
  /// Arquiva o ciclo ativo atual e inicia um novo ciclo a partir da data informada.
  /// </summary>
  /// <param name="startDate">Data de início do novo ciclo.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resultado com o ciclo arquivado e o novo ciclo ativo.</returns>
  public async Task<Result<RestartBibleChallengeResultJson>> RestartChallengeAsync(
    DateOnly startDate,
    CancellationToken ct = default)
  {
    var result = await _api.RestartChallengeAsync(startDate, _clock.Today, ct);
    if (result.IsSuccess)
    {
      ApplyChallengeSnapshot(result.Value.NewChallenge);
    }

    return result;
  }

  /// <summary>
  /// Obtém os dias do cronograma do ciclo ativo.
  /// </summary>
  /// <param name="status">Filtro opcional (<c>todos</c>, <c>pendentes</c>, <c>concluidos</c>).</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Lista de dias do cronograma.</returns>
  public Task<Result<BibleChallengeScheduleJson>> GetScheduleAsync(
    string? status = null,
    CancellationToken ct = default) =>
    _api.GetScheduleAsync(page: null, pageSize: null, status: status, ct: ct);

  /// <summary>
  /// Carrega os capítulos e textos integrais de um dia do cronograma com fallback automático para o cache local
  /// quando sem conexão, além de disparar pré-carregamento em segundo plano dos próximos dias.
  /// </summary>
  /// <param name="dayNumber">Número sequencial do dia.</param>
  /// <param name="knownDaySummary">Resumo conhecido do dia (usado para reconstrução a partir do cache local quando offline).</param>
  /// <param name="preloadNextDays">Quando <c>true</c>, dispara o pré-carregamento dos próximos dias configurados pela plataforma.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Leitura do dia com indicação de origem (<c>AoVivo</c> ou <c>Offline</c>).</returns>
  public async Task<Result<BibleDayReadingLoadResult>> GetDayReadingAsync(
    int dayNumber,
    BibleChallengeScheduleDayJson? knownDaySummary = null,
    bool preloadNextDays = true,
    CancellationToken ct = default)
  {
    var apiResult = await _api.GetDayReadingAsync(dayNumber, ct);
    if (apiResult.IsSuccess)
    {
      IsOffline = false;
      var reading = apiResult.Value;
      await _cache.SaveManyAsync(reading.Chapters.Select(c => c.Chapter), ct);

      if (preloadNextDays && _cache.PreloadDaysAhead > 0)
      {
        var totalDays = CurrentChallenge?.Pace?.TotalScheduledDays ?? 365;
        _ = PreloadUpcomingDaysAsync(dayNumber, totalDays, CancellationToken.None);
      }

      return Result.Success(new BibleDayReadingLoadResult(reading, ContentOriginKind.AoVivo));
    }

    // Fallback offline gracioso: se todos os capítulos esperados do dia estiverem no cache local, permite leitura normalmente.
    if (apiResult.Error.Code == BibleChallengeApiClient.OfflineErrorCode
        && knownDaySummary is not null
        && knownDaySummary.Chapters.Count > 0)
    {
      IsOffline = true;
      var cachedChapters = new List<BibleDayChapterContentJson>(knownDaySummary.Chapters.Count);
      foreach (var chapterRef in knownDaySummary.Chapters)
      {
        var cached = await _cache.TryGetAsync(chapterRef.CanonicalIndex, ct);
        if (cached is null)
        {
          cachedChapters.Clear();
          break;
        }

        cachedChapters.Add(new BibleDayChapterContentJson(
          cached,
          chapterRef.IsCompleted,
          chapterRef.CompletedOnDate));
      }

      if (cachedChapters.Count == knownDaySummary.Chapters.Count)
      {
        var cycleId = CurrentChallenge?.ActiveCycle?.Id ?? Guid.Empty;
        var offlineReading = new BibleDayReadingJson(
          cycleId,
          knownDaySummary.DayNumber,
          knownDaySummary.ScheduledDate,
          knownDaySummary.TotalVerses,
          knownDaySummary.IsCompleted,
          cachedChapters);

        return Result.Success(new BibleDayReadingLoadResult(offlineReading, ContentOriginKind.CatalogoOffline));
      }
    }

    return Result.Failure<BibleDayReadingLoadResult>(apiResult.Error);
  }

  /// <summary>
  /// Carrega o texto integral de um capítulo específico (ex.: abertura pela aba Livros),
  /// priorizando o cache local e recorrendo à API quando ainda não cacheado.
  /// </summary>
  /// <param name="canonicalIndex">Índice canônico global do capítulo (1 a 1.301).</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Capítulo carregado com sua origem.</returns>
  public async Task<Result<BibleChapterLoadResult>> GetChapterTextAsync(
    int canonicalIndex,
    CancellationToken ct = default)
  {
    var cached = await _cache.TryGetAsync(canonicalIndex, ct);
    if (cached is not null)
    {
      var origin = IsOffline ? ContentOriginKind.CatalogoOffline : ContentOriginKind.AoVivo;
      return Result.Success(new BibleChapterLoadResult(cached, origin));
    }

    var apiResult = await _api.GetChapterTextAsync(canonicalIndex, ct);
    if (apiResult.IsSuccess)
    {
      IsOffline = false;
      await _cache.SaveAsync(apiResult.Value, ct);
      return Result.Success(new BibleChapterLoadResult(apiResult.Value, ContentOriginKind.AoVivo));
    }

    if (apiResult.Error.Code == BibleChallengeApiClient.OfflineErrorCode)
    {
      IsOffline = true;
    }

    return Result.Failure<BibleChapterLoadResult>(apiResult.Error);
  }

  /// <summary>
  /// Marca ou desmarca a conclusão de um capítulo individual e, quando o dia associado acabou de ser concluído,
  /// registra a atividade <c>DESAFIO_BIBLIA</c> no Calendário Devocional e verifica novas conquistas.
  /// </summary>
  /// <param name="canonicalIndex">Índice canônico do capítulo.</param>
  /// <param name="isCompleted"><c>true</c> para marcar como concluído; <c>false</c> para desmarcar.</param>
  /// <param name="dayChapters">Capítulos do dia atual para composição do título no Calendário Devocional.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Estado atualizado da conclusão.</returns>
  public async Task<Result<ChapterCompletionUpdateJson>> SetChapterCompletionAsync(
    int canonicalIndex,
    bool isCompleted,
    IReadOnlyList<BibleDayChapterLabel>? dayChapters = null,
    CancellationToken ct = default)
  {
    var today = _clock.Today;
    var result = await _api.SetChapterCompletionAsync(canonicalIndex, isCompleted, today, ct);
    if (result.IsFailure)
    {
      return result;
    }

    var update = result.Value;
    var refreshed = await RefreshChallengeAsync(ct);

    if (update.DayJustCompleted && update.AssociatedDayNumber is { } dayNum)
    {
      var snapshot = refreshed.IsSuccess && refreshed.Value.AchievementsSummary is { } summary
        ? BibleChallengeApiClient.ToAchievementsSnapshot(summary)
        : null;

      await _achievementsState.RecordDayCompletedAsync(
        update.CycleId,
        dayNum,
        today,
        dayChapters,
        DateTimeOffset.UtcNow,
        _celebrations,
        snapshot,
        ct);
    }

    return result;
  }

  /// <summary>
  /// Conclui em lote todos os capítulos pendentes de um dia e registra o marco no Calendário Devocional e Conquistas.
  /// </summary>
  /// <param name="dayNumber">Número do dia no cronograma.</param>
  /// <param name="dayChapters">Capítulos do dia para composição do título no calendário.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resumo da conclusão do dia.</returns>
  public async Task<Result<CompleteChallengeDayResultJson>> CompleteDayAsync(
    int dayNumber,
    IReadOnlyList<BibleDayChapterLabel>? dayChapters = null,
    CancellationToken ct = default)
  {
    var today = _clock.Today;
    var result = await _api.CompleteDayAsync(dayNumber, today, ct);
    if (result.IsFailure)
    {
      return result;
    }

    var update = result.Value;
    var refreshed = await RefreshChallengeAsync(ct);

    if (update.DayJustCompleted)
    {
      var snapshot = refreshed.IsSuccess && refreshed.Value.AchievementsSummary is { } summary
        ? BibleChallengeApiClient.ToAchievementsSnapshot(summary)
        : null;

      await _achievementsState.RecordDayCompletedAsync(
        update.CycleId,
        dayNumber,
        today,
        dayChapters,
        DateTimeOffset.UtcNow,
        _celebrations,
        snapshot,
        ct);
    }

    return result;
  }

  /// <summary>
  /// Solicita pré-visualização do recálculo de ritmo por compressão sem persistir alterações.
  /// </summary>
  /// <param name="newTargetEndDate">Nova data final opcional (para casos de prazo vencido).</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Prévia do recálculo ou erro <c>BibleChallenge.DeadlineExpired</c>.</returns>
  public Task<Result<RecalculatePaceResultJson>> PreviewRecalculatePaceAsync(
    DateOnly? newTargetEndDate = null,
    CancellationToken ct = default) =>
    _api.RecalculatePaceAsync(newTargetEndDate, _clock.Today, previewOnly: true, ct);

  /// <summary>
  /// Aplica o recálculo de ritmo por compressão e atualiza o estado consolidado do ciclo.
  /// </summary>
  /// <param name="newTargetEndDate">Nova data final opcional.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Resultado do recálculo aplicado.</returns>
  public async Task<Result<RecalculatePaceResultJson>> ApplyRecalculatePaceAsync(
    DateOnly? newTargetEndDate = null,
    CancellationToken ct = default)
  {
    var result = await _api.RecalculatePaceAsync(newTargetEndDate, _clock.Today, previewOnly: false, ct);
    if (result.IsSuccess)
    {
      await RefreshChallengeAsync(ct);
    }

    return result;
  }

  /// <summary>
  /// Lista o histórico de ciclos concluídos e arquivados da conta.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Lista ordenada de ciclos anteriores.</returns>
  public Task<Result<IReadOnlyList<BibleChallengeCycleSummaryJson>>> ListCyclesAsync(
    CancellationToken ct = default) =>
    _api.ListCyclesAsync(ct);

  /// <summary>
  /// Constrói o modelo enxuto de atalho para exibição nos cartões de destaque das telas de Liturgia e Conta.
  /// </summary>
  /// <returns>Modelo imutável do cartão de atalho para <c>/biblia</c>.</returns>
  public BibleChallengeShortcutModel BuildShortcutModel()
  {
    if (!_accountSession.IsAuthenticated || CurrentChallenge is not { HasActiveChallenge: true, ActiveCycle: { } cycle })
    {
      return new BibleChallengeShortcutModel(
        HasActiveChallenge: false,
        Kicker: "DESAFIO DA BÍBLIA EM 1 ANO",
        Title: "Leia os 73 livros em 365 dias",
        Subtitle: "Ordem canônica com ritmo equilibrado • Gratuito",
        CompletionPercentage: null);
    }

    var today = CurrentChallenge.TodayReading;
    var rangeLabel = today is not null && today.Chapters.Count > 0
      ? FormatChapterRange(today.Chapters)
      : null;

    var title = today is not null
      ? (rangeLabel is not null ? $"Dia {today.DayNumber} · {rangeLabel}" : $"Dia {today.DayNumber} do desafio")
      : $"{cycle.CompletedChapters} de {cycle.TotalChapters} capítulos";

    var subtitle = today is { IsCompleted: true }
      ? $"Leitura de hoje concluída · {cycle.CompletionPercentage:0.#}% do plano"
      : $"{cycle.CompletedChapters}/{cycle.TotalChapters} capítulos · {cycle.CompletionPercentage:0.#}% concluído";

    return new BibleChallengeShortcutModel(
      HasActiveChallenge: true,
      Kicker: "DESAFIO DA BÍBLIA",
      Title: title,
      Subtitle: subtitle,
      CompletionPercentage: cycle.CompletionPercentage);
  }

  /// <summary>
  /// Limpa o estado em memória quando a sessão é encerrada.
  /// </summary>
  public void Clear()
  {
    if (CurrentChallenge is null && !IsOffline)
    {
      return;
    }

    CurrentChallenge = null;
    IsOffline = false;
    Changed?.Invoke();
  }

  /// <inheritdoc />
  public void Dispose()
  {
    _accountSession.Changed -= OnAccountSessionChanged;
  }

  /// <summary>
  /// Formata de forma concisa a faixa canônica de capítulos de um dia (ex.: <c>Gn 1–3</c> ou <c>Gn 50–Ex 2</c>).
  /// </summary>
  /// <param name="chapters">Capítulos do dia em ordem canônica.</param>
  /// <returns>Texto curto da faixa de capítulos.</returns>
  public static string FormatChapterRange(IReadOnlyList<BibleChallengeDayChapterRefJson> chapters)
  {
    if (chapters.Count == 0)
    {
      return string.Empty;
    }

    var first = chapters[0];
    var last = chapters[^1];
    if (chapters.Count == 1)
    {
      return $"{first.BookAbbreviation} {first.ChapterNumber}";
    }

    if (string.Equals(first.BookAbbreviation, last.BookAbbreviation, StringComparison.OrdinalIgnoreCase))
    {
      return first.ChapterNumber == last.ChapterNumber
        ? $"{first.BookAbbreviation} {first.ChapterNumber}"
        : $"{first.BookAbbreviation} {first.ChapterNumber}–{last.ChapterNumber}";
    }

    return $"{first.BookAbbreviation} {first.ChapterNumber}–{last.BookAbbreviation} {last.ChapterNumber}";
  }

  private void ApplyChallengeSnapshot(ActiveBibleChallengeJson challenge)
  {
    CurrentChallenge = challenge;
    IsOffline = false;
    if (challenge.AchievementsSummary is { } summary)
    {
      _achievementsState.UpdateSnapshot(BibleChallengeApiClient.ToAchievementsSnapshot(summary));
    }

    Changed?.Invoke();
  }

  private async Task PreloadUpcomingDaysAsync(int currentDayNumber, int totalDays, CancellationToken ct)
  {
    var limit = Math.Min(totalDays, currentDayNumber + _cache.PreloadDaysAhead);
    for (var nextDay = currentDayNumber + 1; nextDay <= limit; nextDay++)
    {
      try
      {
        var result = await _api.GetDayReadingAsync(nextDay, ct);
        if (result.IsSuccess)
        {
          await _cache.SaveManyAsync(result.Value.Chapters.Select(c => c.Chapter), ct);
        }
        else if (result.Error.Code == BibleChallengeApiClient.OfflineErrorCode)
        {
          break;
        }
      }
      catch
      {
        // Pré-carregamento em segundo plano nunca deve interromper a navegação.
        break;
      }
    }
  }

  private void OnAccountSessionChanged()
  {
    if (!_accountSession.IsAuthenticated)
    {
      Clear();
    }
  }
}
