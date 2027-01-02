using Liturg.Modules.Audio.Application;
using Liturg.Modules.Audio.Application.Contracts;
using Liturg.Modules.Audio.Domain.Contracts;
using Liturg.Modules.Audio.Domain.Normalization;
using Liturg.Modules.Audio.Infrastructure.Options;
using Liturg.Modules.Audio.Infrastructure.Persistence;
using Liturg.Modules.Audio.Infrastructure.Sources;
using Liturg.Modules.Audio.Infrastructure.Storage;
using Liturg.Modules.Audio.Infrastructure.Tts;
using Liturg.Modules.Audio.Infrastructure.Workers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Liturg.Modules.Audio.Infrastructure;

/// <summary>
/// Extensões de composição de infraestrutura do módulo <c>Audio</c> no <c>Liturg.ApiHost</c>.
/// </summary>
public static class AudioInfrastructureServiceCollectionExtensions
{
  /// <summary>
  /// Registra os serviços de infraestrutura, persistência SQL Server (<c>audio</c>), MinIO, ElevenLabs e aplicação do módulo <c>Audio</c>.
  /// </summary>
  /// <param name="services">Coleção de serviços do host.</param>
  /// <param name="configuration">Configuração da aplicação.</param>
  /// <returns>A própria instância de <see cref="IServiceCollection"/> para encadeamento.</returns>
  public static IServiceCollection AddAudioInfrastructure(
    this IServiceCollection services,
    IConfiguration configuration)
  {
    ArgumentNullException.ThrowIfNull(services);
    ArgumentNullException.ThrowIfNull(configuration);

    services.TryAddSingleton(TimeProvider.System);
    services.TryAddSingleton<LiturgicalTextNormalizer>();

    services.Configure<AudioMinioOptions>(configuration.GetSection(AudioMinioOptions.SectionName));
    services.Configure<AudioElevenLabsOptions>(configuration.GetSection(AudioElevenLabsOptions.SectionName));
    services.Configure<AudioLimitsOptions>(configuration.GetSection(AudioLimitsOptions.SectionName));
    services.Configure<AudioDailyPrewarmOptions>(configuration.GetSection(AudioDailyPrewarmOptions.SectionName));

    var connectionString = configuration.GetConnectionString("Liturg");
    if (!string.IsNullOrWhiteSpace(connectionString))
    {
      services.AddDbContext<AudioDbContext>(options =>
        options.UseSqlServer(
          connectionString,
          sql => sql.MigrationsAssembly(typeof(AudioDbContext).Assembly.GetName().Name)));
    }

    services.AddScoped<IAudioTrackRepository, SqlAudioTrackRepository>();
    services.AddScoped<ITtsUsageLedgerRepository, SqlTtsUsageLedgerRepository>();
    services.AddSingleton<IAudioGenerationLock, SqlAudioGenerationLock>();
    services.AddSingleton<IAudioObjectStorage, MinioAudioObjectStorage>();
    services.AddSingleton<IAudioSynthesisSettings, AudioSynthesisSettingsAdapter>();
    services.AddSingleton<IMp3DurationCalculator, Mp3DurationCalculatorAdapter>();
    services.AddScoped<ILiturgyAudioSource, LiturgyAudioSourceAdapter>();
    services.AddScoped<IBibleAudioSource, BibleAudioSourceAdapter>();

    services.AddHttpClient<ITextToSpeechProvider, ElevenLabsTextToSpeechProvider>((serviceProvider, client) =>
    {
      var options = serviceProvider.GetRequiredService<IOptions<AudioElevenLabsOptions>>().Value;
      var baseUrl = string.IsNullOrWhiteSpace(options.BaseUrl)
        ? "https://api.elevenlabs.io/"
        : options.BaseUrl.TrimEnd('/') + "/";
      client.BaseAddress = new Uri(baseUrl, UriKind.Absolute);
      client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.HttpTimeoutSeconds, 5, 150));
    });

    services.AddAudioApplication();
    return services;
  }

  /// <summary>
  /// Registra os serviços em segundo plano do módulo <c>Audio</c> no <c>Liturg.ApiHost</c> (ex.: pré-geração diária da Liturgia da Palavra).
  /// </summary>
  /// <param name="services">Coleção de serviços do host HTTP.</param>
  /// <returns>A própria instância de <see cref="IServiceCollection"/> para encadeamento.</returns>
  public static IServiceCollection AddAudioBackgroundWorkers(this IServiceCollection services)
  {
    ArgumentNullException.ThrowIfNull(services);
    services.AddHostedService<DailyLiturgyAudioPrewarmWorker>();
    return services;
  }
}
