using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.Modules.Rosary.Domain;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Theme;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Envia e recebe documentos sincronizados quando há sessão.
/// </summary>
public sealed class AccountSyncService(
  IAccountSessionStore session,
  AccountApiClient api,
  IFavoritesStore favorites,
  IUserPreferencesStore preferences,
  IAccountConflictState conflict,
  IRosaryCompletionStore completions)
{
  private long _preferenceVersion;
  private readonly Dictionary<string, long> _progressVersions = new(StringComparer.Ordinal);

  /// <summary>
  /// Tenta sincronizar favoritos.
  /// </summary>
  public async Task TrySyncFavoritesAsync(CancellationToken ct)
  {
    if (!session.IsAuthenticated)
    {
      return;
    }

    await favorites.LoadAsync();
    var response = await api.PutFavoritesAsync(favorites.Version, favorites.PrayerIds, ct);
    if (response.StatusCode == HttpStatusCode.UnprocessableEntity)
    {
      await HandleFavoritesConflictAsync(response, ct);
      return;
    }

    if (response.IsSuccessStatusCode)
    {
      var body = await response.Content.ReadFromJsonAsync<FavoritesJson>(cancellationToken: ct);
      if (body is not null)
      {
        await favorites.SetVersionAsync(body.Version);
      }
    }
  }

  /// <summary>
  /// Resolve conflito mantendo cópia do aparelho e reenvia.
  /// </summary>
  public async Task ResolveKeepDeviceAsync(CancellationToken ct)
  {
    if (!session.IsAuthenticated)
    {
      return;
    }

    var remote = await api.GetFavoritesAsync(ct);
    if (remote is null)
    {
      conflict.Clear();
      return;
    }

    await favorites.SetVersionAsync(remote.Version);
    conflict.Clear();
    await TrySyncFavoritesAsync(ct);
  }

  /// <summary>
  /// Resolve conflito aplicando cópia da conta.
  /// </summary>
  public async Task ResolveKeepAccountAsync(CancellationToken ct)
  {
    var remote = await api.GetFavoritesAsync(ct);
    if (remote is null)
    {
      conflict.Clear();
      return;
    }

    await favorites.ApplyRemoteAsync(remote.Version, remote.PrayerIds);
    conflict.Clear();
  }

  /// <summary>
  /// Envia preferências (tema e escala, sem háptica).
  /// </summary>
  public async Task TrySyncPreferencesAsync(CancellationToken ct)
  {
    if (!session.IsAuthenticated)
    {
      return;
    }

    var appearance = AppearanceToken(preferences.Appearance);
    var response = await api.PutPreferencesAsync(
      _preferenceVersion,
      appearance,
      preferences.ReadingScale,
      ct);
    if (response.IsSuccessStatusCode)
    {
      var body = await response.Content.ReadFromJsonAsync<PreferencesJson>(cancellationToken: ct);
      if (body is not null)
      {
        _preferenceVersion = body.Version;
      }
    }
  }

  private async Task HandleFavoritesConflictAsync(HttpResponseMessage response, CancellationToken ct)
  {
    using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
    var root = doc.RootElement;
    var device = favorites.PrayerIds;
    List<string> account = [];
    if (root.TryGetProperty("servidor", out var server) && server.TryGetProperty("prayerIds", out var ids))
    {
      account = ids.Deserialize<List<string>>() ?? [];
    }

    conflict.SetFavoritesConflict(device, account);
  }

  /// <summary>
  /// Envia progresso do terço atual.
  /// </summary>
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
  public async Task TrySyncCompletionsAsync(CancellationToken ct)
  {
    if (!session.IsAuthenticated)
    {
      return;
    }

    await completions.LoadAsync();
    var localEntries = completions.Entries
      .Select(e => new RosaryCompletionEntryJson(e.Id, e.RosaryKind, e.MysterySet, e.CompletedAtUtc))
      .ToList();

    var appendResult = await api.AppendCompletionsAsync(completions.Version, localEntries, ct);
    if (appendResult.IsSuccess)
    {
      await ApplyCompletionsAsync(appendResult.Value);
      return;
    }

    // Em conflito de versão (422), obtém o log mais recente do servidor, mescla append-only e reenvia.
    if (appendResult.Error.ErrorType == ErrorType.Conflict)
    {
      var remoteResult = await api.GetCompletionsAsync(ct);
      if (remoteResult.IsFailure)
      {
        return;
      }

      await ApplyCompletionsAsync(remoteResult.Value);

      var mergedEntries = completions.Entries
        .Select(e => new RosaryCompletionEntryJson(e.Id, e.RosaryKind, e.MysterySet, e.CompletedAtUtc))
        .ToList();
      var retryResult = await api.AppendCompletionsAsync(completions.Version, mergedEntries, ct);
      if (retryResult.IsSuccess)
      {
        await ApplyCompletionsAsync(retryResult.Value);
      }
    }
  }

  private Task ApplyCompletionsAsync(CompletionsJson payload)
  {
    var remote = payload.Entries
      .Select(e => new LocalRosaryCompletion(e.Id, e.RosaryKind, e.MysterySet, e.CompletedAtUtc))
      .ToList();
    return completions.MergeRemoteAsync(payload.Version, remote);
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
}