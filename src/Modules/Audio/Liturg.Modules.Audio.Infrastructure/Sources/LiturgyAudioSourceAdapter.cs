using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Liturgy.Application;
using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Infrastructure.Sources;

/// <summary>
/// Adaptador cross-module que consome o caso de uso público <see cref="GetLiturgyByDate"/> do módulo <c>Liturgy</c>
/// sem acoplar <c>Audio</c> à camada de infraestrutura de <c>Liturgy</c>.
/// </summary>
/// <param name="getLiturgyByDate">Caso de uso público do módulo <c>Liturgy</c>.</param>
public sealed class LiturgyAudioSourceAdapter(GetLiturgyByDate getLiturgyByDate) : ILiturgyAudioSource
{
  /// <inheritdoc />
  public async Task<Result<LiturgyWordAudioSource>> GetLiturgyWordAsync(
    DateOnly date,
    bool forceRefresh = false,
    CancellationToken cancellationToken = default)
  {
    var daily = await getLiturgyByDate.ExecuteResponseAsync(date, forceRefresh, cancellationToken);

    var secondReading = daily.SecondReading is null
      ? null
      : new LiturgyReadingAudioInput(
        LiturgyAudioSectionKind.SecondReading,
        daily.SecondReading.Reference,
        daily.SecondReading.Title,
        daily.SecondReading.Text);

    return Result.Success(
      new LiturgyWordAudioSource(
        Date: date,
        CelebrationTitle: daily.CelebrationTitle,
        FirstReading: new LiturgyReadingAudioInput(
          LiturgyAudioSectionKind.FirstReading,
          daily.FirstReading.Reference,
          daily.FirstReading.Title,
          daily.FirstReading.Text),
        Psalm: new LiturgyPsalmAudioInput(
          daily.Psalm.Reference,
          daily.Psalm.Refrain,
          daily.Psalm.Text),
        SecondReading: secondReading,
        Gospel: new LiturgyReadingAudioInput(
          LiturgyAudioSectionKind.Gospel,
          daily.Gospel.Reference,
          daily.Gospel.Title,
          daily.Gospel.Text),
        IsLiveOrigin: string.Equals(daily.Origin, "AoVivo", StringComparison.OrdinalIgnoreCase)));
  }
}
