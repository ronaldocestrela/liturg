namespace Liturg.UI.Razor.Models;

/// <summary>
/// Bloco de leitura sagrada com kicker, título e corpo.
/// </summary>
/// <param name="Kicker">Rótulo superior em caixa alta.</param>
/// <param name="Title">Título editorial.</param>
/// <param name="Body">Texto completo.</param>
/// <param name="PsalmRefrain">Refrão do salmo, quando aplicável.</param>
/// <param name="ShowGospelHonorific">Exibe a linha de glória antes do divisor no evangelho.</param>
/// <param name="UseCapitular">Aplica capitular bordô na primeira letra.</param>
/// <param name="FormatVerseNumbers">Formata números de versículos embutidos em estilo bíblico sobrescrito.</param>
public sealed record ReadingBlockModel(
  string Kicker,
  string Title,
  string Body,
  string? PsalmRefrain = null,
  bool ShowGospelHonorific = false,
  bool UseCapitular = true,
  bool FormatVerseNumbers = true);