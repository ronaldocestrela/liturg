using Liturg.Client.Shared.Abstractions;
using Liturg.Modules.Liturgy.Domain;
using Liturg.Modules.Prayers.Domain;
using Liturg.Modules.Rosary.Domain;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Models;
using Liturg.Client.Shared.ApiContracts;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Orquestra chamadas HTTP ao host e fallback nos catálogos de domínio.
/// </summary>
public sealed class LiturgContentService(LiturgApiClient api, ILiturgyDayCache cache)
{
  /// <summary>
  /// Lê o cache ao vivo sem chamar a API (para pintura imediata no cliente).
  /// </summary>
  public async Task<LiturgyLoadResult?> TryReadLiveAsync(
    DateOnly date,
    string selectedTabId,
    bool isSelectedDateToday,
    CancellationToken cancellationToken)
  {
    var cached = await cache.TryGetLiveAsync(date, cancellationToken);
    if (cached is null)
    {
      return null;
    }

    return new LiturgyLoadResult(
      Source: cached,
      Screen: LiturgyUiMapper.FromJson(cached, selectedTabId, isSelectedDateToday),
      FromApi: false);
  }

  /// <summary>
  /// Liturgia para uma data: API primeiro, cache ao vivo, depois catálogo.
  /// </summary>
  public async Task<LiturgyLoadResult> GetLiturgyAsync(
    DateOnly date,
    bool refresh,
    string selectedTabId,
    bool isSelectedDateToday,
    CancellationToken cancellationToken)
  {
    var json = await api.TryGetLiturgyAsync(date, refresh, cancellationToken);
    if (json is not null)
    {
      await cache.SaveLiveAsync(json, cancellationToken);
      return new LiturgyLoadResult(
        Source: json,
        Screen: LiturgyUiMapper.FromJson(json, selectedTabId, isSelectedDateToday),
        FromApi: true);
    }

    var cached = await cache.TryGetLiveAsync(date, cancellationToken);
    if (cached is not null)
    {
      return new LiturgyLoadResult(
        Source: cached,
        Screen: LiturgyUiMapper.FromJson(cached, selectedTabId, isSelectedDateToday),
        FromApi: false);
    }

    var offline = FallbackLiturgyCatalog.For(date);
    return new LiturgyLoadResult(
      Source: offline,
      Screen: LiturgyUiMapper.FromDomain(offline, date, selectedTabId, isSelectedDateToday),
      FromApi: false);
  }

  /// <summary>
  /// Dados do hub de terços.
  /// </summary>
  public async Task<RosaryHubScreenModel> GetRosaryHubAsync(DateOnly date, CancellationToken cancellationToken)
  {
    var mysteries = await api.TryGetMysteriesAsync(date, cancellationToken);
    var setId = mysteries is not null
      ? ParseMysterySetId(mysteries.MysterySet.Id) ?? MysterySetForDate.Resolve(date)
      : MysterySetForDate.Resolve(date);

    return RosaryHubUi.Build(date, setId);
  }

  /// <summary>
  /// Carrega o roteiro de um terço.
  /// </summary>
  public async Task<RosaryScriptLoadResult?> GetRosaryScriptAsync(
    string tipo,
    DateOnly date,
    string? mysterySetPublicId,
    CancellationToken cancellationToken)
  {
    var json = await api.TryGetScriptAsync(tipo, date, mysterySetPublicId, cancellationToken);
    if (json is not null)
    {
      return RosaryScriptLoadResult.FromApi(json);
    }

    var definition = RosaryDefinitions.FindRosaryByPublicId(tipo);
    if (definition is null)
    {
      return null;
    }

    var setId = ResolveMysterySet(definition.Kind, date, mysterySetPublicId);
    var steps = RosaryScript.Build(definition.Kind, setId);
    return RosaryScriptLoadResult.FromDomain(definition, setId, steps);
  }

  /// <summary>
  /// Lista orações online ou offline.
  /// </summary>
  public async Task<IReadOnlyList<PrayerListItemModel>> ListPrayersAsync(
    string? categoryChip,
    string? search,
    CancellationToken cancellationToken)
  {
    OfflinePrayerFilter.CategoryIds.TryParseChip(categoryChip, out var category);
    var categoryQuery = category is null ? null : OfflinePrayerFilter.CategoryIds.ToPublicId(category.Value);

    var json = await api.TryListPrayersAsync(categoryQuery, search, cancellationToken);
    if (json is not null)
    {
      return json.Items.Select(p =>
        new PrayerListItemModel(p.Id, p.CategoryLabel.ToUpperInvariant(), p.Title, p.LatinTitle)).ToList();
    }

    return OfflinePrayerFilter.Execute(category, search)
      .Select(p => new PrayerListItemModel(
        p.Id,
        p.Category.GetDisplayLabel().ToUpperInvariant(),
        p.Title,
        p.LatinTitle))
      .ToList();
  }

  /// <summary>
  /// Detalhe de oração.
  /// </summary>
  public async Task<PrayerDetailModel?> GetPrayerAsync(string id, CancellationToken cancellationToken)
  {
    var json = await api.TryGetPrayerAsync(id, cancellationToken);
    if (json is not null)
    {
      return PrayerDetailModel.FromJson(json);
    }

    var prayer = PrayerCatalog.AllPrayers.FirstOrDefault(p =>
      string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    return prayer is null ? null : PrayerDetailModel.FromDomain(prayer);
  }

  private static MysterySetId? ParseMysterySetId(string? id) =>
    RosaryDefinitions.FindMysterySetByPublicId(id ?? string.Empty)?.Set;

  private static MysterySetId ResolveMysterySet(RosaryKind kind, DateOnly date, string? mysterySetPublicId)
  {
    if (kind is not RosaryKind.SantoTerco)
    {
      return MysterySetId.Gozosos;
    }

    if (!string.IsNullOrWhiteSpace(mysterySetPublicId))
    {
      var explicitSet = RosaryDefinitions.FindMysterySetByPublicId(mysterySetPublicId);
      if (explicitSet is not null)
      {
        return explicitSet.Set;
      }
    }

    return MysterySetForDate.Resolve(date);
  }
}

/// <summary>
/// Resultado do carregamento da liturgia com fonte preservada para compartilhar.
/// </summary>
public sealed record LiturgyLoadResult(object Source, LiturgyScreenModel Screen, bool FromApi);

/// <summary>
/// Roteiro carregado para o player.
/// </summary>
public sealed record RosaryScriptLoadResult(
  string Tipo,
  string Title,
  MysterySetId? MysterySet,
  IReadOnlyList<RosaryStep> Steps)
{
  /// <summary>
  /// Converte resposta da API.
  /// </summary>
  public static RosaryScriptLoadResult FromApi(RosaryScriptJson json) =>
    new(
      json.Rosary.Id,
      json.Rosary.Title,
      ParseMysterySet(json.MysterySet?.Id),
      json.Steps.Select(MapStep).ToList());

  /// <summary>
  /// Converte domínio offline.
  /// </summary>
  public static RosaryScriptLoadResult FromDomain(
    RosaryDefinition definition,
    MysterySetId setId,
    IReadOnlyList<RosaryStep> steps) =>
    new(
      definition.PublicId,
      definition.Title,
      definition.Kind == RosaryKind.SantoTerco ? setId : null,
      steps);

  private static MysterySetId? ParseMysterySet(string? id) => id?.ToUpperInvariant() switch
  {
    "GOZOSOS" => MysterySetId.Gozosos,
    "DOLOROSOS" => MysterySetId.Dolorosos,
    "GLORIOSOS" => MysterySetId.Gloriosos,
    "LUMINOSOS" => MysterySetId.Luminosos,
    _ => null
  };

  private static RosaryStep MapStep(RosaryStepJson step) =>
    new(
      step.Index,
      step.SectionLabel,
      step.PrayerTitle,
      step.PrayerText,
      Enum.TryParse<BeadKind>(step.BeadKind, out var kind) ? kind : BeadKind.IntroBead,
      step.DecadeNumber,
      step.AveIndexInDecade,
      step.Mystery is null
        ? null
        : new RosaryMystery(
          step.Mystery.Number,
          step.Mystery.Title,
          step.Mystery.ScriptureRef,
          step.Mystery.Fruit,
          step.Mystery.Meditation));
}

/// <summary>
/// Modelo de detalhe de oração para a UI.
/// </summary>
public sealed record PrayerDetailModel(
  string Id,
  string Title,
  string Subtitle,
  string CategoryLabel,
  string? LatinTitle,
  string Text)
{
  /// <summary>
  /// Mapeia JSON da API.
  /// </summary>
  public static PrayerDetailModel FromJson(PrayerJson json) =>
    new(json.Id, json.Title, json.Subtitle, json.CategoryLabel, json.LatinTitle, json.Text);

  /// <summary>
  /// Mapeia oração de domínio.
  /// </summary>
  public static PrayerDetailModel FromDomain(Prayer prayer) =>
    new(
      prayer.Id,
      prayer.Title,
      prayer.Subtitle,
      prayer.Category.GetDisplayLabel().ToUpperInvariant(),
      prayer.LatinTitle,
      prayer.Text);
}