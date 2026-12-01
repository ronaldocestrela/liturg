namespace Liturg.Modules.Liturgy.Domain;

/// <summary>
/// Orações e antífonas da Missa do dia.
/// </summary>
public sealed record LiturgyPrayers(
  string EntranceAntiphon,
  string Collect,
  string Offerings,
  string CommunionAntiphon,
  string AfterCommunion);