using Liturg.Modules.Rosary.Domain;
using Liturg.UI.Razor.Models;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Monta o modelo visual do hub de terços.
/// </summary>
public static class RosaryHubUi
{
  /// <summary>
  /// Constrói o estado do hub para a data informada.
  /// </summary>
  public static RosaryHubScreenModel Build(DateOnly date, MysterySetId todaySetId)
  {
    var todayDef = RosaryDefinitions.ForSet(todaySetId);
    var mysterySets = RosaryDefinitions.AllMysterySets
      .Select(s => new MysterySetCardModel(
        s.PublicId,
        s.Title,
        s.DaysLabel,
        s.Set == todaySetId))
      .ToList();

    var devotionals = RosaryDefinitions.AllRosaries
      .Where(r => r.Kind is not RosaryKind.SantoTerco)
      .Select(r => new DevotionalRosaryCardModel(
        r.PublicId,
        r.Title,
        r.Subtitle,
        r.Kind == RosaryKind.DivinaMisericordia ? DevotionalAccent.Primary : DevotionalAccent.Tertiary))
      .ToList();

    return new RosaryHubScreenModel(
      todayDef.DaysLabel,
      todayDef.Title,
      todayDef.Description,
      todayDef.PublicId,
      mysterySets,
      Resume: null,
      devotionals);
  }

  /// <summary>
  /// Enriquece o hub com progresso salvo, se houver.
  /// </summary>
  public static RosaryHubScreenModel WithResume(RosaryHubScreenModel hub, RosaryResumeCardModel? resume) =>
    hub with { Resume = resume };

  /// <summary>
  /// Procura um terço em andamento entre os tipos persistidos.
  /// </summary>
  public static async Task<RosaryResumeCardModel?> FindResumeAsync(
    Abstractions.IRosaryProgressStore store,
    DateOnly date,
    CancellationToken cancellationToken)
  {
    foreach (var definition in RosaryDefinitions.AllRosaries)
    {
      var setId = definition.Kind == RosaryKind.SantoTerco
        ? MysterySetForDate.Resolve(date)
        : MysterySetId.Gozosos;

      var progress = await store.LoadAsync(definition.Kind, setId);
      if (progress.StepIndex <= 0 || progress.IsCompleted)
      {
        continue;
      }

      var title = definition.Kind == RosaryKind.SantoTerco
        ? RosaryDefinitions.ForSet(progress.MysterySet).Title
        : definition.Title;

      var setPublicId = definition.Kind == RosaryKind.SantoTerco
        ? RosaryDefinitions.ForSet(progress.MysterySet).PublicId
        : null;

      return new RosaryResumeCardModel(
        definition.PublicId,
        setPublicId,
        title,
        progress.StepIndex);
    }

    return null;
  }
}