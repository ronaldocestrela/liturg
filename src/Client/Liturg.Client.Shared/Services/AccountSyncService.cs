using System.Net.Http.Json;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.Modules.Rosary.Domain;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Theme;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Sincroniza favoritos, preferências, progresso e conclusões de terço com a conta autenticada,
/// convergindo automaticamente para os dados mais recentes sem exigir resolução manual de conflitos.
/// </summary>
public sealed class AccountSyncService(
  IAccountSessionStore session,
  AccountApiClient api,
  IFavoritesStore favorites,
  IUserPreferencesStore preferences,
  IRosaryCompletionStore completions,
  IDevotionalActivityStore? activities = null)
{
  private long _preferenceVersion;
  private readonly Dictionary<string, long> _progressVersions = new(StringComparer.Ordinal);

  /// <summary>
  /// Atualiza o dispositivo para os dados mais recentes da conta ao autenticar ou restaurar sessão.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result"/> indicando sucesso ou falha previsível de rede/servidor.</returns>
  public async Task<Result> SyncLatestOnSessionAsync(CancellationToken ct)
  {
    if (!session.IsAuthenticated)
    {
      return Result.Success();
    }

    var favoritesResult = await SyncLatestFavoritesAsync(ct);
    if (favoritesResult.IsFailure && favoritesResult.Error.Code == "account.offline")
    {
      return favoritesResult;
    }

    var preferencesResult = await SyncLatestPreferencesAsync(ct);
    var completionsResult = await TrySyncCompletionsAsync(ct);
    var activitiesResult = await TrySyncActivitiesAsync(ct);

    if (favoritesResult.IsFailure)
    {
      return favoritesResult;
    }

    if (preferencesResult.IsFailure)
    {
      return preferencesResult;
    }

    if (completionsResult.IsFailure)
    {
      return completionsResult;
    }

    return activitiesResult;
  }

  /// <summary>
  /// Envia alterações locais de favoritos; em conflito de versão (<c>422</c>), adota automaticamente
  /// a versão mais recente armazenada no servidor.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result"/> indicando sucesso ou falha previsível.</returns>
  public async Task<Result> TrySyncFavoritesAsync(CancellationToken ct)
  {
    if (!session.IsAuthenticated)
    {
      return Result.Success();
    }

    await favorites.LoadAsync();
    var putResult = await api.PutFavoritesAsync(favorites.Version, favorites.PrayerIds, ct);
    if (putResult.IsSuccess)
    {
      await favorites.SetVersionAsync(putResult.Value.Version);
      return Result.Success();
    }

    // Em conflito de versão (422), o servidor está à frente: aplica automaticamente a cópia mais recente.
    if (putResult.Error.ErrorType == ErrorType.Conflict)
    {
      var remoteResult = await api.GetFavoritesAsync(ct);
      if (remoteResult.IsFailure)
      {
        return Result.Failure(remoteResult.Error);
      }

      await favorites.ApplyRemoteAsync(remoteResult.Value.Version, remoteResult.Value.PrayerIds);
      return Result.Success();
    }

    return Result.Failure(putResult.Error);
  }

  /// <summary>
  /// Envia preferências (tema e escala, preservando háptica local); em conflito de versão (<c>422</c>),
  /// adota automaticamente a versão mais recente do servidor.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result"/> indicando sucesso ou falha previsível.</returns>
  public async Task<Result> TrySyncPreferencesAsync(CancellationToken ct)
  {
    if (!session.IsAuthenticated)
    {
      return Result.Success();
    }

    var appearance = AppearanceToken(preferences.Appearance);
    var putResult = await api.PutPreferencesAsync(
      _preferenceVersion,
      appearance,
      preferences.ReadingScale,
      ct);
    if (putResult.IsSuccess)
    {
      _preferenceVersion = putResult.Value.Version;
      return Result.Success();
    }

    if (putResult.Error.ErrorType == ErrorType.Conflict)
    {
      var remoteResult = await api.GetPreferencesAsync(ct);
      if (remoteResult.IsFailure)
      {
        return Result.Failure(remoteResult.Error);
      }

      await ApplyRemotePreferencesAsync(remoteResult.Value);
      return Result.Success();
    }

    return Result.Failure(putResult.Error);
  }

  /// <summary>
  /// Envia progresso do terço atual.
  /// </summary>
  /// <param name="progress">Estado atual do terço em andamento.</param>
  /// <param name="ct">Token de cancelamento.</param>
  public async Task TrySyncRosaryProgressAsync(RosaryProgress progress, CancellationToken ct)
  {
    if (!session.IsAuthenticated)
    {
      return;
    }

    var tipo = RosaryKindToken(progress.RosaryKind);
    var conjunto = progress.MysterySet.ToString().ToUpperInvariant();
    var key = $"{tipo}:{conjunto}";
    _progressVersions.TryGetValue(key, out var version);

    var response = await api.PutRosaryProgressAsync(
      tipo,
      conjunto,
      version,
      progress.StepIndex,
      progress.IsCompleted,
      ct);
    if (response.IsSuccessStatusCode)
    {
      var body = await response.Content.ReadFromJsonAsync<RosaryProgressJson>(cancellationToken: ct);
      if (body is not null)
      {
        _progressVersions[key] = body.Version;
      }
    }
  }

  /// <summary>
  /// Sincroniza o histórico append-only de conclusões de terço com a conta autenticada.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result"/> indicando sucesso ou falha previsível.</returns>
  public async Task<Result> TrySyncCompletionsAsync(CancellationToken ct)
  {
    if (!session.IsAuthenticated)
    {
      return Result.Success();
    }

    await completions.LoadAsync();
    var localEntries = completions.Entries
      .Select(e => new RosaryCompletionEntryJson(e.Id, e.RosaryKind, e.MysterySet, e.CompletedAtUtc))
      .ToList();

    var appendResult = await api.AppendCompletionsAsync(completions.Version, localEntries, ct);
    if (appendResult.IsSuccess)
    {
      await ApplyCompletionsAsync(appendResult.Value);
      return Result.Success();
    }

    // Em conflito de versão (422), obtém o log mais recente do servidor, mescla append-only e reenvia.
    if (appendResult.Error.ErrorType == ErrorType.Conflict)
    {
      var remoteResult = await api.GetCompletionsAsync(ct);
      if (remoteResult.IsFailure)
      {
        return Result.Failure(remoteResult.Error);
      }

      await ApplyCompletionsAsync(remoteResult.Value);

      var mergedEntries = completions.Entries
        .Select(e => new RosaryCompletionEntryJson(e.Id, e.RosaryKind, e.MysterySet, e.CompletedAtUtc))
        .ToList();
      var retryResult = await api.AppendCompletionsAsync(completions.Version, mergedEntries, ct);
      if (retryResult.IsSuccess)
      {
        await ApplyCompletionsAsync(retryResult.Value);
        return Result.Success();
      }

      return Result.Failure(retryResult.Error);
    }

    return Result.Failure(appendResult.Error);
  }

  /// <summary>
  /// Sincroniza o histórico append-only de atividades devocionais (leituras diárias e orações feitas)
  /// com a conta autenticada.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result"/> indicando sucesso ou falha previsível.</returns>
  public async Task<Result> TrySyncActivitiesAsync(CancellationToken ct)
  {
    if (!session.IsAuthenticated || activities is null)
    {
      return Result.Success();
    }

    await activities.LoadAsync();
    var localEntries = activities.Entries
      .Select(e => new DevotionalActivityEntryJson(
        e.Id,
        e.ActivityKind,
        e.ReferenceDate,
        e.ReferenceId,
        e.Title,
        e.CompletedAtUtc))
      .ToList();

    var appendResult = await api.AppendActivitiesAsync(activities.Version, localEntries, ct);
    if (appendResult.IsSuccess)
    {
      await ApplyActivitiesAsync(appendResult.Value);
      return Result.Success();
    }

    // Em conflito de versão (422), obtém o log mais recente do servidor, mescla append-only e reenvia.
    if (appendResult.Error.ErrorType == ErrorType.Conflict)
    {
      var remoteResult = await api.GetActivitiesAsync(ct);
      if (remoteResult.IsFailure)
      {
        return Result.Failure(remoteResult.Error);
      }

      await ApplyActivitiesAsync(remoteResult.Value);

      var mergedEntries = activities.Entries
        .Select(e => new DevotionalActivityEntryJson(
          e.Id,
          e.ActivityKind,
          e.ReferenceDate,
          e.ReferenceId,
          e.Title,
          e.CompletedAtUtc))
        .ToList();
      var retryResult = await api.AppendActivitiesAsync(activities.Version, mergedEntries, ct);
      if (retryResult.IsSuccess)
      {
        await ApplyActivitiesAsync(retryResult.Value);
        return Result.Success();
      }

      return Result.Failure(retryResult.Error);
    }

    return Result.Failure(appendResult.Error);
  }

  private async Task<Result> SyncLatestFavoritesAsync(CancellationToken ct)
  {
    await favorites.LoadAsync();
    var remoteResult = await api.GetFavoritesAsync(ct);
    if (remoteResult.IsFailure)
    {
      return Result.Failure(remoteResult.Error);
    }

    var remote = remoteResult.Value;
    if (remote.Version > favorites.Version)
    {
      await favorites.ApplyRemoteAsync(remote.Version, remote.PrayerIds);
      return Result.Success();
    }

    // Conta recém-criada (versão 0 no servidor): preserva favoritos já salvos offline no aparelho.
    if (remote.Version == 0 && favorites.PrayerIds.Count > 0)
    {
      return await TrySyncFavoritesAsync(ct);
    }

    return Result.Success();
  }

  private async Task<Result> SyncLatestPreferencesAsync(CancellationToken ct)
  {
    await preferences.LoadAsync();
    var remoteResult = await api.GetPreferencesAsync(ct);
    if (remoteResult.IsFailure)
    {
      return Result.Failure(remoteResult.Error);
    }

    var remote = remoteResult.Value;
    if (remote.Version > 0)
    {
      await ApplyRemotePreferencesAsync(remote);
      return Result.Success();
    }

    _preferenceVersion = 0;
    return await TrySyncPreferencesAsync(ct);
  }

  private async Task ApplyRemotePreferencesAsync(PreferencesJson remote)
  {
    _preferenceVersion = remote.Version;
    var appearance = ParseAppearance(remote.Appearance);
    var scale = remote.ReadingScale > 0 ? remote.ReadingScale : preferences.ReadingScale;
    // Háptica permanece estritamente local no aparelho conforme ADR-0019.
    await preferences.SaveAsync(scale, appearance, preferences.HapticsEnabled);
  }

  private Task ApplyCompletionsAsync(CompletionsJson payload)
  {
    var remote = payload.Entries
      .Select(e => new LocalRosaryCompletion(e.Id, e.RosaryKind, e.MysterySet, e.CompletedAtUtc))
      .ToList();
    return completions.MergeRemoteAsync(payload.Version, remote);
  }

  private Task ApplyActivitiesAsync(DevotionalActivitiesJson payload)
  {
    if (activities is null)
    {
      return Task.CompletedTask;
    }

    var remote = payload.Entries
      .Select(e => new LocalDevotionalActivity(
        e.Id,
        e.ActivityKind,
        e.ReferenceDate,
        e.ReferenceId,
        e.Title,
        e.CompletedAtUtc))
      .ToList();
    return activities.MergeRemoteAsync(payload.Version, remote);
  }

  private static string RosaryKindToken(RosaryKind kind) => kind switch
  {
    RosaryKind.DivinaMisericordia => "DIVINA_MISERICORDIA",
    RosaryKind.SaoJose => "SAO_JOSE",
    _ => "SANTO_TERCO"
  };

  private static string AppearanceToken(LiturgAppearance appearance) => appearance switch
  {
    LiturgAppearance.Sistema => "sistema",
    LiturgAppearance.Vigilia => "vigilia",
    _ => "pergaminho"
  };

  private static LiturgAppearance ParseAppearance(string? token) => token?.Trim().ToLowerInvariant() switch
  {
    "sistema" => LiturgAppearance.Sistema,
    "vigilia" => LiturgAppearance.Vigilia,
    _ => LiturgAppearance.Pergaminho
  };
}
