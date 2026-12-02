namespace Liturg.Modules.Rosary.Domain;

/// <summary>
/// Passo individual do roteiro guiado de um terço.
/// </summary>
/// <param name="Index">Índice zero-based no roteiro completo.</param>
/// <param name="SectionLabel">Rótulo de seção para o player.</param>
/// <param name="PrayerTitle">Título da oração exibido.</param>
/// <param name="PrayerText">Texto completo a rezar.</param>
/// <param name="BeadKind">Espécie da conta no arco.</param>
/// <param name="DecadeNumber">0 = introdução, 1..5 = dezenas, 6 = encerramento.</param>
/// <param name="AveIndexInDecade">0 fora de Ave; 1..10 para Ave-Marias da dezena.</param>
/// <param name="Mystery">Mistério anunciado, quando aplicável.</param>
public sealed record RosaryStep(
  int Index,
  string SectionLabel,
  string PrayerTitle,
  string PrayerText,
  BeadKind BeadKind,
  int DecadeNumber,
  int AveIndexInDecade,
  RosaryMystery? Mystery);