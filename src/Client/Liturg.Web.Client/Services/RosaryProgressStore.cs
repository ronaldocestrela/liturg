using System.Text.Json;
using Liturg.Modules.Rosary.Domain;
using Microsoft.JSInterop;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Persiste o progresso do terço no <c>localStorage</c>.
/// </summary>
public sealed class RosaryProgressStore(IJSRuntime js)
{
  private const string KeyPrefix = "liturg.rosaryProgress.";

  /// <summary>
  /// Carrega progresso salvo ou inicia no começo.
  /// </summary>
  public async Task<RosaryProgress> LoadAsync(RosaryKind kind, MysterySetId mysterySet)
  {
    try
    {
      var json = await js.InvokeAsync<string?>("liturgStorage.getItem", KeyPrefix + kind);
      if (string.IsNullOrWhiteSpace(json))
      {
        return RosaryProgress.Start(kind, mysterySet);
      }

      var dto = JsonSerializer.Deserialize<RosaryProgressDto>(json);
      if (dto is null || dto.Kind != kind || dto.MysterySet != mysterySet)
      {
        return RosaryProgress.Start(kind, mysterySet);
      }

      return new RosaryProgress(kind, mysterySet, dto.StepIndex, dto.IsCompleted);
    }
    catch
    {
      return RosaryProgress.Start(kind, mysterySet);
    }
  }

  /// <summary>
  /// Grava progresso.
  /// </summary>
  public async Task SaveAsync(RosaryProgress progress)
  {
    var dto = new RosaryProgressDto(progress.RosaryKind, progress.MysterySet, progress.StepIndex, progress.IsCompleted);
    var json = JsonSerializer.Serialize(dto);
    await js.InvokeVoidAsync("liturgStorage.setItem", KeyPrefix + progress.RosaryKind, json);
  }

  /// <summary>
  /// Limpa progresso (reiniciar).
  /// </summary>
  public async Task ClearAsync(RosaryKind kind)
  {
    await js.InvokeVoidAsync("liturgStorage.removeItem", KeyPrefix + kind);
  }

  private sealed record RosaryProgressDto(
    RosaryKind Kind,
    MysterySetId MysterySet,
    int StepIndex,
    bool IsCompleted);
}