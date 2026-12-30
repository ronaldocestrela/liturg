using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Audio.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Application.Queries;

/// <summary>
/// Caso de uso de consulta que resolve a playlist ordenada de capítulos de um dia específico do Desafio Bíblico ativo do assinante.
/// </summary>
/// <param name="bibleSource">Porta de leitura do cronograma e capítulos bíblicos.</param>
/// <param name="chapterQuery">Caso de uso de resolução de capítulo individual.</param>
public sealed class GetBibleDayAudioPlaylistQuery(
  IBibleAudioSource bibleSource,
  GetBibleChapterAudioQuery chapterQuery)
{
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
}
