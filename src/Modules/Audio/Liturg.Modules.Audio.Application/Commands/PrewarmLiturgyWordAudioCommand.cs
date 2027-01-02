using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Audio.Application.Queries;
using Liturg.Modules.Audio.Application.Services;
using Liturg.Modules.Audio.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Application.Commands;

/// <summary>
/// Caso de uso idempotente de pré-geração diária da Liturgia da Palavra para uma lista de datas (ex.: hoje e D+1),
/// executado pelo <c>DailyLiturgyAudioPrewarmWorker</c> na madrugada (ADR-0056).
/// </summary>
/// <param name="playlistQuery">Caso de uso de resolução da playlist da Liturgia da Palavra.</param>
/// <param name="orchestrator">Orquestrador de áudio para estimativa de custo.</param>
public sealed class PrewarmLiturgyWordAudioCommand(
  GetLiturgyWordAudioPlaylistQuery playlistQuery,
  AudioTrackOrchestrator orchestrator)
{
  /// <summary>
  /// Pré-gera de forma idempotente as faixas da Liturgia da Palavra para todas as datas informadas.
  /// </summary>
  /// <param name="dates">Datas litúrgicas a pré-aquecer (tipicamente hoje e amanhã).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com relatório consolidado da execução.</returns>
  public async Task<Result<AudioPrewarmReportDto>> ExecuteAsync(
    IReadOnlyList<DateOnly> dates,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(dates);

    var totalItems = 0;
    var cacheHits = 0;
    var synthesized = 0;
    var failed = 0;
    var errors = new List<string>();

    foreach (var date in dates.Distinct().OrderBy(d => d))
    {
      cancellationToken.ThrowIfCancellationRequested();

      var result = await playlistQuery.ExecuteAsync(
        date: date,
        userId: null,
        triggerSource: TtsTriggerSource.DailyJob,
        forceRefreshLiturgy: false,
        cancellationToken: cancellationToken);

      // Se o cache da liturgia continha apenas CatalogoOffline e ainda não há áudio pronto,
      // tenta uma atualização ao vivo antes de reportar falha.
      if (result.IsFailure && result.Error.Code == AudioErrors.LiturgyLiveUnavailable.Code)
      {
        result = await playlistQuery.ExecuteAsync(
          date: date,
          userId: null,
          triggerSource: TtsTriggerSource.DailyJob,
          forceRefreshLiturgy: true,
          cancellationToken: cancellationToken);
      }

      if (result.IsFailure)
      {
        failed++;
        errors.Add($"{date:yyyy-MM-dd}: [{result.Error.Code}] {result.Error.Message}");
        continue;
      }

      foreach (var track in result.Value.Tracks)
      {
        totalItems++;
        if (track.CacheHit)
        {
          cacheHits++;
        }
        else
        {
          synthesized++;
        }
      }
    }

    return Result.Success(
      new AudioPrewarmReportDto(
        TotalItems: totalItems,
        CacheHits: cacheHits,
        SynthesizedCount: synthesized,
        FailedCount: failed,
        TotalCharacters: 0,
        EstimatedCostUsd: orchestrator.EstimateCostUsd(0),
        DryRun: false,
        Errors: Array.AsReadOnly(errors.ToArray())));
  }
}
