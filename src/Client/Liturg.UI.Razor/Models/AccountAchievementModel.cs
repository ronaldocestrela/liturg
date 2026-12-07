namespace Liturg.UI.Razor.Models;

/// <summary>
/// Marco devocional exibido na aba de Conquistas da tela de Conta.
/// </summary>
/// <param name="Id">Identificador estável do marco devocional.</param>
/// <param name="Title">Título sóbrio do marco.</param>
/// <param name="Description">Descrição objetiva do critério de alcance.</param>
/// <param name="CurrentProgress">Progresso atual contabilizado para o marco.</param>
/// <param name="TargetProgress">Meta necessária para desbloquear o marco.</param>
/// <param name="IsUnlocked">Indica se o marco já foi alcançado.</param>
/// <param name="StatusLabel">Rótulo resumido de status (ex.: "Alcançada" ou "2 de 7").</param>
/// <param name="UnlockedAtLabel">Texto formatado com a data em que o marco foi alcançado (ex.: "Alcançada em 7 de dezembro de 2026"), quando desbloqueado.</param>
public sealed record AccountAchievementModel(
  string Id,
  string Title,
  string Description,
  int CurrentProgress,
  int TargetProgress,
  bool IsUnlocked,
  string StatusLabel,
  string? UnlockedAtLabel = null);
