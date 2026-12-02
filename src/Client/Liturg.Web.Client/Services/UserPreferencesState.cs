using System.Text.Json;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Theme;
using Microsoft.JSInterop;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Preferências de tema e escala persistidas no <c>localStorage</c>.
/// </summary>
public sealed class UserPreferencesState(IJSRuntime js)
{
  private const string StorageKey = "liturg.userPreferences";

  /// <summary>
  /// Escala de leitura ativa.
  /// </summary>
  public decimal ReadingScale { get; private set; } = 1.0m;

  /// <summary>
  /// Aparência ativa.
  /// </summary>
  public LiturgAppearance Appearance { get; private set; } = LiturgAppearance.Pergaminho;

  /// <summary>
  /// Carrega preferências salvas.
  /// </summary>
  public async Task LoadAsync()
  {
    try
    {
      var json = await js.InvokeAsync<string?>("liturgStorage.getItem", StorageKey);
      if (string.IsNullOrWhiteSpace(json))
      {
        return;
      }

      var dto = JsonSerializer.Deserialize<UserPreferencesDto>(json);
      if (dto is null)
      {
        return;
      }

      if (SharedKernel.ReadingScale.Create(dto.ReadingScale).IsSuccess)
      {
        ReadingScale = dto.ReadingScale;
      }

      Appearance = ParseAppearance(dto.Appearance);
    }
    catch
    {
      // localStorage indisponível (prerender ou política do navegador).
    }
  }

  /// <summary>
  /// Persiste escala e aparência.
  /// </summary>
  public async Task SaveAsync(decimal scale, LiturgAppearance appearance)
  {
    if (!SharedKernel.ReadingScale.Create(scale).IsSuccess)
    {
      return;
    }

    ReadingScale = scale;
    Appearance = appearance;
    var dto = new UserPreferencesDto(scale, AppearanceToken(appearance));
    var json = JsonSerializer.Serialize(dto);
    await js.InvokeVoidAsync("liturgStorage.setItem", StorageKey, json);
  }

  private static LiturgAppearance ParseAppearance(string? token) => token?.ToLowerInvariant() switch
  {
    "sistema" => LiturgAppearance.Sistema,
    "vigilia" => LiturgAppearance.Vigilia,
    _ => LiturgAppearance.Pergaminho
  };

  private static string AppearanceToken(LiturgAppearance appearance) => appearance switch
  {
    LiturgAppearance.Sistema => "sistema",
    LiturgAppearance.Vigilia => "vigilia",
    _ => "pergaminho"
  };

  private sealed record UserPreferencesDto(decimal ReadingScale, string Appearance);
}