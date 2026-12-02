namespace Liturg.UI.Razor.Models;

/// <summary>
/// Estado apresentado na pré-visualização da liturgia.
/// </summary>
public sealed record LiturgyScreenModel(
  string DateLabel,
  string CelebrationTitle,
  ContentOriginKind Origin,
  Liturg.SharedKernel.LiturgicalColor LiturgicalColor,
  IReadOnlyList<LiturgyTabModel> Tabs,
  ReadingBlockModel Reading,
  AcclamationModel? Acclamation);