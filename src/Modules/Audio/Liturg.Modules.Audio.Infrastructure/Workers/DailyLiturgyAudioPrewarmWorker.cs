using System.Globalization;
using Liturg.Modules.Audio.Application.Commands;
using Liturg.Modules.Audio.Infrastructure.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Liturg.Modules.Audio.Infrastructure.Workers;

/// <summary>
/// Serviço em segundo plano que pré-gera diariamente na madrugada (padrão 03:00 horário de Brasília)
/// as faixas da Liturgia da Palavra de hoje e amanhã (<c>D+1</c>) de forma idempotente (ADR-0056).
/// </summary>
/// <param name="scopeFactory">Fábrica de escopos DI para resolver o comando de pré-aquecimento.</param>
/// <param name="options">Configurações de habilitação e horário local do job diário.</param>
/// <param name="timeProvider">Provedor de relógio testável.</param>
/// <param name="logger">Logger estruturado.</param>
public sealed class DailyLiturgyAudioPrewarmWorker(
  IServiceScopeFactory scopeFactory,
  IOptions<AudioDailyPrewarmOptions> options,
  TimeProvider timeProvider,
  ILogger<DailyLiturgyAudioPrewarmWorker> logger) : BackgroundService
{
  private static readonly TimeZoneInfo BrasiliaTimeZone = ResolveBrasiliaTimeZone();

  /// <summary>
  /// Calcula o próximo instante UTC de execução com base no horário local configurado (<c>HH:mm</c>) no fuso de Brasília.
  /// </summary>
  /// <param name="nowUtc">Instante UTC atual.</param>
  /// <param name="runAtLocalTime">Horário local no formato <c>HH:mm</c> (usa <c>03:00</c> em caso de valor inválido).</param>
  /// <returns>Próximo instante UTC estritamente posterior a <paramref name="nowUtc"/>.</returns>
  public static DateTimeOffset ComputeNextRunUtc(DateTimeOffset nowUtc, string? runAtLocalTime)
  {
    var targetTime = ParseLocalTimeOrDefault(runAtLocalTime);
    var localNow = TimeZoneInfo.ConvertTime(nowUtc, BrasiliaTimeZone);
    var candidateLocal = new DateTime(
      localNow.Year,
      localNow.Month,
      localNow.Day,
      targetTime.Hour,
      targetTime.Minute,
      0,
      DateTimeKind.Unspecified);

    if (candidateLocal <= localNow.DateTime)
    {
      candidateLocal = candidateLocal.AddDays(1);
    }

    var offset = BrasiliaTimeZone.GetUtcOffset(candidateLocal);
    return new DateTimeOffset(candidateLocal, offset).ToUniversalTime();
  }

  /// <summary>
  /// Executa um ciclo único de pré-aquecimento da Liturgia da Palavra para hoje e amanhã (<c>D+1</c>) no fuso de Brasília.
  /// </summary>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  public async Task RunOnceAsync(CancellationToken cancellationToken)
  {
    var localNow = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), BrasiliaTimeZone);
    var today = DateOnly.FromDateTime(localNow.DateTime);
    var tomorrow = today.AddDays(1);

    await using var scope = scopeFactory.CreateAsyncScope();
    var command = scope.ServiceProvider.GetRequiredService<PrewarmLiturgyWordAudioCommand>();
    var result = await command.ExecuteAsync([today, tomorrow], cancellationToken);

    if (result.IsFailure)
    {
      logger.LogWarning(
        "Pré-geração diária da Liturgia da Palavra falhou para {Today} e {Tomorrow}: [{Code}] {Message}",
        today,
        tomorrow,
        result.Error.Code,
        result.Error.Message);
      return;
    }

    var report = result.Value;
    logger.LogInformation(
      "Pré-geração diária da Liturgia da Palavra concluída ({Today} e {Tomorrow}): Total={TotalItems}, CacheHits={CacheHits}, Sintetizadas={Synthesized}, Falhas={Failed}",
      today,
      tomorrow,
      report.TotalItems,
      report.CacheHits,
      report.SynthesizedCount,
      report.FailedCount);
  }

  /// <inheritdoc />
  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    var cfg = options.Value;
    if (!cfg.Enabled)
    {
      logger.LogInformation("DailyLiturgyAudioPrewarmWorker desabilitado por configuração (Audio:DailyPrewarm:Enabled=false).");
      return;
    }

    while (!stoppingToken.IsCancellationRequested)
    {
      var nowUtc = timeProvider.GetUtcNow();
      var nextRunUtc = ComputeNextRunUtc(nowUtc, cfg.RunAtLocalTime);
      var delay = nextRunUtc - nowUtc;
      if (delay < TimeSpan.FromSeconds(1))
      {
        delay = TimeSpan.FromSeconds(1);
      }

      logger.LogInformation(
        "Próxima pré-geração diária da Liturgia da Palavra agendada para {NextRunUtc:O} (em {Delay}).",
        nextRunUtc,
        delay);

      try
      {
        await Task.Delay(delay, timeProvider, stoppingToken);
      }
      catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
      {
        break;
      }

      try
      {
        await RunOnceAsync(stoppingToken);
      }
      catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
      {
        break;
      }
      catch (Exception ex)
      {
        logger.LogError(ex, "Erro inesperado ao executar a pré-geração diária da Liturgia da Palavra.");
      }
    }
  }

  private static TimeOnly ParseLocalTimeOrDefault(string? value)
  {
    if (!string.IsNullOrWhiteSpace(value)
      && TimeOnly.TryParseExact(value.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
    {
      return parsed;
    }

    return new TimeOnly(3, 0);
  }

  private static TimeZoneInfo ResolveBrasiliaTimeZone()
  {
    try
    {
      return TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
    }
    catch (TimeZoneNotFoundException)
    {
      try
      {
        return TimeZoneInfo.FindSystemTimeZoneById("E. South America Standard Time");
      }
      catch (TimeZoneNotFoundException)
      {
        return TimeZoneInfo.CreateCustomTimeZone("Brasilia", TimeSpan.FromHours(-3), "Horário de Brasília", "BRT");
      }
    }
  }
}
