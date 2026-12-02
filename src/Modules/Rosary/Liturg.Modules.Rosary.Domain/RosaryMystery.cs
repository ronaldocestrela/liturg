namespace Liturg.Modules.Rosary.Domain;

/// <summary>
/// Um mistério mariano meditado em uma dezena do Santo Terço.
/// </summary>
/// <param name="Number">Ordem de 1 a 5 no conjunto.</param>
/// <param name="Title">Título do mistério.</param>
/// <param name="ScriptureRef">Referência bíblica.</param>
/// <param name="Fruit">Fruto espiritual associado.</param>
/// <param name="Meditation">Texto de meditação.</param>
public sealed record RosaryMystery(
  int Number,
  string Title,
  string ScriptureRef,
  string Fruit,
  string Meditation);