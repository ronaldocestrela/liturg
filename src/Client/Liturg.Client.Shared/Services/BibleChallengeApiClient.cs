using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.SharedKernel;
using Microsoft.Extensions.Configuration;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Cliente HTTP leve para consulta ao resumo de conquistas do Desafio da Bíblia (<c>GET /api/v1/biblia/desafio</c>).
/// </summary>
/// <param name="http">Cliente HTTP autenticado configurado no host.</param>
/// <param name="configuration">Configuração com <c>Api:BaseUrl</c>.</param>
/// <param name="session">Armazenamento local da sessão autenticada.</param>
public sealed class BibleChallengeApiClient(
  HttpClient http,
  IConfiguration configuration,
  IAccountSessionStore session)
{
  private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

  private static readonly Error OfflineError = new(
    "bible.offline",
    "Sem conexão com o servidor para atualizar o progresso do Desafio da Bíblia.",
    ErrorType.ExternalFailure);

  private static readonly Error UnauthorizedError = new(
    "bible.unauthorized",
    "É necessário estar autenticado para consultar o progresso do Desafio da Bíblia.",
    ErrorType.Validation);

  private static readonly Error UnexpectedError = new(
    "bible.unexpected",
    "Não foi possível consultar o resumo do Desafio da Bíblia no momento.",
    ErrorType.ExternalFailure);

  /// <summary>
  /// Consulta o resumo acumulado de conquistas do Desafio da Bíblia do usuário autenticado.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result{T}"/> com <see cref="BibleChallengeAchievementsSnapshot"/> ou falha previsível.</returns>
  public async Task<Result<BibleChallengeAchievementsSnapshot>> GetAchievementsSummaryAsync(
    CancellationToken ct = default)
  {
    if (!session.IsAuthenticated || string.IsNullOrWhiteSpace(session.AccessToken))
    {
      return Result.Failure<BibleChallengeAchievementsSnapshot>(UnauthorizedError);
    }

    try
    {
      using var request = new HttpRequestMessage(HttpMethod.Get, BuildUri("api/v1/biblia/desafio"));
      request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);

      using var response = await http.SendAsync(request, ct);
      if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
      {
        return Result.Failure<BibleChallengeAchievementsSnapshot>(UnauthorizedError);
      }

      if (!response.IsSuccessStatusCode)
      {
        return Result.Failure<BibleChallengeAchievementsSnapshot>(UnexpectedError);
      }

      var payload = await response.Content.ReadFromJsonAsync<ActiveBibleChallengeOverviewJson>(JsonOptions, ct);
      if (payload?.AchievementsSummary is not { } summary)
      {
        return Result.Success(BibleChallengeAchievementsSnapshot.Empty);
      }

      return Result.Success(new BibleChallengeAchievementsSnapshot(
        TotalCompletedDays: summary.TotalCompletedDays,
        LongestStreakDays: summary.LongestStreakDays,
        PentateuchCompletedBooks: summary.PentateuchCompletedBooks,
        GospelsCompletedBooks: summary.GospelsCompletedBooks,
        OldTestamentCompletedBooks: summary.OldTestamentCompletedBooks,
        NewTestamentCompletedBooks: summary.NewTestamentCompletedBooks,
        CompletedCyclesCount: summary.CompletedCyclesCount));
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested)
    {
      throw;
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
    {
      return Result.Failure<BibleChallengeAchievementsSnapshot>(OfflineError);
    }
  }

  private Uri BuildUri(string relativePath)
  {
    var baseUrl = configuration["Api:BaseUrl"];
    if (!string.IsNullOrWhiteSpace(baseUrl))
    {
      return new Uri(baseUrl.TrimEnd('/') + "/" + relativePath.TrimStart('/'));
    }

    if (http.BaseAddress is not null)
    {
      return new Uri(http.BaseAddress, relativePath.TrimStart('/'));
    }

    return new Uri("http://localhost:5001/" + relativePath.TrimStart('/'));
  }
}
