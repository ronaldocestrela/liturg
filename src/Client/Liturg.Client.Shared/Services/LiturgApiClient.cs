using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Client.Shared.ApiContracts;
using Microsoft.Extensions.Configuration;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Cliente HTTP tipado para o <c>Liturg.ApiHost</c> com timeout de 6 segundos (ADR-0003).
/// </summary>
public sealed class LiturgApiClient
{
  private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(6);
  private static readonly JsonSerializerOptions JsonOptions = new()
  {
    PropertyNameCaseInsensitive = true
  };

  private readonly HttpClient _http;
  private readonly Uri _baseUri;

  /// <summary>
  /// Cria o cliente com base na configuração do WASM.
  /// </summary>
  public LiturgApiClient(HttpClient http, IConfiguration configuration)
  {
    var baseUrl = configuration["Api:BaseUrl"]
      ?? throw new InvalidOperationException("Api:BaseUrl não configurada.");

    _http = http;
    _baseUri = new Uri(baseUrl.TrimEnd('/') + "/");
  }

  /// <summary>
  /// Obtém a liturgia de uma data; retorna nulo se a chamada falhar.
  /// </summary>
  public async Task<LiturgyDayJson?> TryGetLiturgyAsync(DateOnly date, bool refresh, CancellationToken cancellationToken)
  {
    var atualizar = refresh ? "true" : "false";
    try
    {
      return await GetJsonAsync<LiturgyDayJson>(
        $"liturgia/{date:yyyy-MM-dd}?atualizar={atualizar}",
        cancellationToken);
    }
    catch
    {
      return null;
    }
  }

  /// <summary>
  /// Obtém mistérios do dia.
  /// </summary>
  public async Task<MysteryDayJson?> TryGetMysteriesAsync(DateOnly date, CancellationToken cancellationToken)
  {
    try
    {
      return await GetJsonAsync<MysteryDayJson>(
        $"tercos/misterios/{date:yyyy-MM-dd}",
        cancellationToken);
    }
    catch
    {
      return null;
    }
  }

  /// <summary>
  /// Obtém roteiro de terço.
  /// </summary>
  public async Task<RosaryScriptJson?> TryGetScriptAsync(
    string tipo,
    DateOnly date,
    string? mysterySetPublicId,
    CancellationToken cancellationToken)
  {
    var query = $"tercos/{tipo}/roteiro?data={date:yyyy-MM-dd}";
    if (!string.IsNullOrWhiteSpace(mysterySetPublicId))
    {
      query += $"&conjunto={Uri.EscapeDataString(mysterySetPublicId)}";
    }

    try
    {
      return await GetJsonAsync<RosaryScriptJson>(query, cancellationToken);
    }
    catch
    {
      return null;
    }
  }

  /// <summary>
  /// Lista orações; retorna nulo se a chamada falhar.
  /// </summary>
  public async Task<PrayerListJson?> TryListPrayersAsync(
    string? categoria,
    string? busca,
    CancellationToken cancellationToken)
  {
  var query = new List<string>();
    if (!string.IsNullOrWhiteSpace(categoria))
    {
      query.Add($"categoria={Uri.EscapeDataString(categoria)}");
    }

    if (!string.IsNullOrWhiteSpace(busca))
    {
      query.Add($"busca={Uri.EscapeDataString(busca)}");
    }

    var qs = query.Count == 0 ? string.Empty : "?" + string.Join('&', query);
    try
    {
      return await GetJsonAsync<PrayerListJson>($"oracoes{qs}", cancellationToken);
    }
    catch
    {
      return null;
    }
  }

  /// <summary>
  /// Obtém uma oração; retorna nulo em 404 ou falha de rede.
  /// </summary>
  public async Task<PrayerJson?> TryGetPrayerAsync(string id, CancellationToken cancellationToken)
  {
    try
    {
      return await GetJsonAsync<PrayerJson>($"oracoes/{id}", cancellationToken);
    }
    catch
    {
      return null;
    }
  }

  private async Task<T?> GetJsonAsync<T>(string url, CancellationToken cancellationToken)
  {
    using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    timeoutCts.CancelAfter(RequestTimeout);

    var response = await _http.GetAsync(new Uri(_baseUri, url), timeoutCts.Token);
    if (!response.IsSuccessStatusCode)
    {
      return default;
    }

    return await response.Content.ReadFromJsonAsync<T>(JsonOptions, timeoutCts.Token);
  }
}