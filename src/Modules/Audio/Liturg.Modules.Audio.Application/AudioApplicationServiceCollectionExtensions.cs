using Liturg.Modules.Audio.Application.Commands;
using Liturg.Modules.Audio.Application.Queries;
using Liturg.Modules.Audio.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Modules.Audio.Application;

/// <summary>
/// Extensões de registro de serviços da camada Application do módulo <c>Audio</c>.
/// </summary>
public static class AudioApplicationServiceCollectionExtensions
{
  /// <summary>
  /// Registra o orquestrador e os casos de uso (queries e commands) de aplicação do módulo <c>Audio</c>.
  /// </summary>
  /// <param name="services">Coleção de serviços do host.</param>
  /// <returns>A própria instância de <see cref="IServiceCollection"/> para encadeamento.</returns>
  public static IServiceCollection AddAudioApplication(this IServiceCollection services)
  {
    ArgumentNullException.ThrowIfNull(services);

    services.AddScoped<AudioTrackOrchestrator>();
    services.AddScoped<GetLiturgyWordAudioPlaylistQuery>();
    services.AddScoped<GetBibleChapterAudioQuery>();
    services.AddScoped<GetBibleDayAudioPlaylistQuery>();
    services.AddScoped<GetFreeVoiceSampleQuery>();
    services.AddScoped<GetAudioBackofficeMetricsQuery>();
    services.AddScoped<PrewarmLiturgyWordAudioCommand>();
    services.AddScoped<PrewarmBibleAudioCommand>();
    services.AddScoped<UploadFreeVoiceSampleCommand>();
    services.AddScoped<RegenerateAudioTrackCommand>();

    return services;
  }
}
