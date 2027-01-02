using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Audio.Domain;
using Liturg.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Modules.Audio.Application.Queries;

/// <summary>
/// Caso de uso de consulta que resolve a playlist ordenada de capítulos de um dia específico do Desafio Bíblico ativo do assinante.
/// </summary>
/// <param name="bibleSource">Porta de leitura do cronograma e capítulos bíblicos.</param>
/// <param name="chapterQuery">Caso de uso de resolução de capítulo individual.</param>
/// <param name="scopeFactory">Fábrica opcional de escopos DI para resolução paralela isolada por <c>DbContext</c>.</param>
public sealed class GetBibleDayAudioPlaylistQuery(
  IBibleAudioSource bibleSource,
  GetBibleChapterAudioQuery chapterQuery,
  IServiceScopeFactory? scopeFactory = null)
{
  private const int MaxChapterConcurrency = 3;

  /// <summary>
  /// Obtém a playlist de áudio dos capítulos atribuídos ao <paramref name="dayNumber"/> do ciclo ativo do usuário.
  /// </summary>
  /// <param name="userId">Identificador do usuário assinante.</param>
  /// <param name="dayNumber">Número do dia no cronograma ativo (<c>&gt;= 1</c>).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a playlist do dia ou erro tipado.</returns>
  public async Task<Result<BibleDayAudioPlaylistDto>> ExecuteAsync(
    Guid userId,
    int dayNumber,
    CancellationToken cancellationToken = default)
  {
    if (dayNumber <= 0)
    {
      return Result.Failure<BibleDayAudioPlaylistDto>(AudioErrors.InvalidBibleDayNumber);
    }

    var dayResult = await bibleSource.GetUserDayAsync(userId, dayNumber, cancellationToken);
    if (dayResult.IsFailure)
    {
      return Result.Failure<BibleDayAudioPlaylistDto>(dayResult.Error);
    }

    var day = dayResult.Value;
    if (day.Chapters.Count == 0)
    {
      return Result.Success(
        new BibleDayAudioPlaylistDto(
          DayNumber: day.DayNumber,
          ScheduledDate: day.ScheduledDate,
          Tracks: Array.Empty<AudioTrackPlaybackDto>()));
    }

    if (scopeFactory is not null && day.Chapters.Count > 1)
    {
      return await ResolveInParallelAsync(day, userId, cancellationToken);
    }

    var tracks = new List<AudioTrackPlaybackDto>(day.Chapters.Count);

    foreach (var chapter in day.Chapters)
    {
      var trackResult = await chapterQuery.ResolveChapterAsync(
        chapter,
        userId,
        TtsTriggerSource.OnDemand,
        cancellationToken);

      if (trackResult.IsFailure)
      {
        return Result.Failure<BibleDayAudioPlaylistDto>(trackResult.Error);
      }

      tracks.Add(trackResult.Value);
    }

    return Result.Success(
      new BibleDayAudioPlaylistDto(
        DayNumber: day.DayNumber,
        ScheduledDate: day.ScheduledDate,
        Tracks: Array.AsReadOnly(tracks.ToArray())));
  }

  private async Task<Result<BibleDayAudioPlaylistDto>> ResolveInParallelAsync(
    BibleDayAudioSource day,
    Guid userId,
    CancellationToken cancellationToken)
  {
    var results = new Result<AudioTrackPlaybackDto>[day.Chapters.Count];
    var concurrency = Math.Min(MaxChapterConcurrency, day.Chapters.Count);
    using var semaphore = new SemaphoreSlim(concurrency, concurrency);

    var tasks = new Task[day.Chapters.Count];
    for (var i = 0; i < day.Chapters.Count; i++)
    {
      var index = i;
      var chapter = day.Chapters[i];
      tasks[i] = Task.Run(async () =>
      {
        await semaphore.WaitAsync(cancellationToken);
        try
        {
          await using var scope = scopeFactory!.CreateAsyncScope();
          var scopedQuery = scope.ServiceProvider.GetRequiredService<GetBibleChapterAudioQuery>();
          results[index] = await scopedQuery.ResolveChapterAsync(
            chapter,
            userId,
            TtsTriggerSource.OnDemand,
            cancellationToken);
        }
        finally
        {
          semaphore.Release();
        }
      }, cancellationToken);
    }

    await Task.WhenAll(tasks);

    var tracks = new AudioTrackPlaybackDto[results.Length];
    for (var i = 0; i < results.Length; i++)
    {
      if (results[i].IsFailure)
      {
        return Result.Failure<BibleDayAudioPlaylistDto>(results[i].Error);
      }

      tracks[i] = results[i].Value;
    }

    return Result.Success(
      new BibleDayAudioPlaylistDto(
        DayNumber: day.DayNumber,
        ScheduledDate: day.ScheduledDate,
        Tracks: Array.AsReadOnly(tracks)));
  }
}
