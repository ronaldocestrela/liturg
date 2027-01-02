using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Contracts;
using Liturg.Modules.Audio.Infrastructure.Options;
using Liturg.SharedKernel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Liturg.Modules.Audio.Infrastructure.Tts;

/// <summary>
/// Adaptador HTTP do provedor TTS ElevenLabs (<c>POST /v1/text-to-speech/{voiceId}</c>) com retry exponencial controlado (ADR-0055).
/// </summary>
public sealed class ElevenLabsTextToSpeechProvider : ITextToSpeechProvider
{
  private const int MaxAttempts = 3;

  private readonly HttpClient _httpClient;
  private readonly AudioElevenLabsOptions _options;
  private readonly ILogger<ElevenLabsTextToSpeechProvider> _logger;
  private readonly Func<TimeSpan, CancellationToken, Task> _delayAsync;

  /// <summary>
  /// Inicializa o adaptador ElevenLabs com <see cref="HttpClient"/> tipado.
  /// </summary>
  /// <param name="httpClient">Cliente HTTP configurado via DI.</param>
  /// <param name="options">Opções do ElevenLabs.</param>
  /// <param name="logger">Logger estruturado.</param>
  public ElevenLabsTextToSpeechProvider(
    HttpClient httpClient,
    IOptions<AudioElevenLabsOptions> options,
    ILogger<ElevenLabsTextToSpeechProvider> logger)
    : this(httpClient, options, logger, Task.Delay)
  {
  }

  /// <summary>
  /// Construtor interno para injeção determinística de atraso em testes unitários.
  /// </summary>
  internal ElevenLabsTextToSpeechProvider(
    HttpClient httpClient,
    IOptions<AudioElevenLabsOptions> options,
    ILogger<ElevenLabsTextToSpeechProvider> logger,
    Func<TimeSpan, CancellationToken, Task> delayAsync)
  {
    _httpClient = httpClient;
    _options = options.Value;
    _logger = logger;
    _delayAsync = delayAsync;
  }

  /// <inheritdoc />
  public string ProviderName => "ElevenLabs";

  /// <inheritdoc />
  public async Task<Result<TtsSynthesisResult>> SynthesizeAsync(
    TtsSynthesisRequest request,
    CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(request);

    if (string.IsNullOrWhiteSpace(request.NormalizedText))
    {
      return Result.Failure<TtsSynthesisResult>(AudioErrors.InvalidNarrationInput);
    }

    var voiceId = string.IsNullOrWhiteSpace(request.VoiceId) ? _options.VoiceId : request.VoiceId.Trim();
    var modelId = string.IsNullOrWhiteSpace(request.ModelId) ? _options.ModelId : request.ModelId.Trim();
    var outputFormat = string.IsNullOrWhiteSpace(request.OutputFormat) ? _options.OutputFormat : request.OutputFormat.Trim();

    if (string.IsNullOrWhiteSpace(_options.ApiKey) || string.IsNullOrWhiteSpace(voiceId))
    {
      return Result.Failure<TtsSynthesisResult>(AudioErrors.ProviderNotConfigured);
    }

    var relativeUri = $"v1/text-to-speech/{Uri.EscapeDataString(voiceId)}?output_format={Uri.EscapeDataString(outputFormat)}";
    var payload = new ElevenLabsTtsPayload(
      request.NormalizedText,
      modelId,
      new ElevenLabsVoiceSettings(_options.VoiceStability, _options.VoiceSimilarityBoost));

    for (var attempt = 1; attempt <= MaxAttempts; attempt++)
    {
      var stopwatch = Stopwatch.StartNew();
      try
      {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, relativeUri);
        httpRequest.Headers.Add("xi-api-key", _options.ApiKey);
        httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("audio/mpeg"));
        httpRequest.Content = JsonContent.Create(payload);

        using var response = await _httpClient.SendAsync(
          httpRequest,
          HttpCompletionOption.ResponseHeadersRead,
          cancellationToken);

        if (response.IsSuccessStatusCode)
        {
          var audioBytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
          stopwatch.Stop();

          if (audioBytes.Length == 0)
          {
            return Result.Failure<TtsSynthesisResult>(
              AudioErrors.ProviderFailure("Resposta vazia recebida do ElevenLabs."));
          }

          var mimeType = response.Content.Headers.ContentType?.MediaType ?? "audio/mpeg";
          var durationSeconds = Mp3DurationEstimator.EstimateDurationSeconds(audioBytes);

          _logger.LogInformation(
            "Síntese ElevenLabs concluída em {ElapsedMs}ms (modelo={ModelId}, chars={CharCount}, bytes={FileSizeBytes}, duracao={DurationSeconds}s).",
            stopwatch.ElapsedMilliseconds,
            modelId,
            request.NormalizedText.Length,
            audioBytes.LongLength,
            durationSeconds);

          return Result.Success(new TtsSynthesisResult(
            audioBytes,
            mimeType,
            durationSeconds,
            audioBytes.LongLength,
            request.NormalizedText.Length,
            ProviderName,
            voiceId,
            modelId));
        }

        var statusCode = (int)response.StatusCode;
        var errorSnippet = await ReadSafeErrorSnippetAsync(response, cancellationToken);
        var isTransient = response.StatusCode is HttpStatusCode.TooManyRequests
          or HttpStatusCode.BadGateway
          or HttpStatusCode.ServiceUnavailable
          or HttpStatusCode.GatewayTimeout;

        if (isTransient && attempt < MaxAttempts)
        {
          var delay = ComputeBackoffDelay(attempt);
          _logger.LogWarning(
            "ElevenLabs retornou HTTP {StatusCode} na tentativa {Attempt}/{MaxAttempts} após {ElapsedMs}ms (chars={CharCount}, detalhe={ErrorSnippet}). Nova tentativa em {DelayMs}ms.",
            statusCode,
            attempt,
            MaxAttempts,
            stopwatch.ElapsedMilliseconds,
            request.NormalizedText.Length,
            errorSnippet,
            delay.TotalMilliseconds);

          await _delayAsync(delay, cancellationToken);
          continue;
        }

        _logger.LogError(
          "Falha definitiva na síntese ElevenLabs com HTTP {StatusCode} na tentativa {Attempt} após {ElapsedMs}ms (modelo={ModelId}, chars={CharCount}, detalhe={ErrorSnippet}).",
          statusCode,
          attempt,
          stopwatch.ElapsedMilliseconds,
          modelId,
          request.NormalizedText.Length,
          errorSnippet);

        return Result.Failure<TtsSynthesisResult>(
          AudioErrors.ProviderFailure($"HTTP {statusCode} retornado pelo ElevenLabs."));
      }
      catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
      {
        // Não faz retry após timeout HTTP: o POST já foi enviado ao ElevenLabs e pode ter sido sintetizado/cobrado.
        _logger.LogError(
          ex,
          "Timeout ao aguardar resposta do ElevenLabs na tentativa {Attempt} após {ElapsedMs}ms (chars={CharCount}). Retry suprimido para evitar cobrança duplicada.",
          attempt,
          stopwatch.ElapsedMilliseconds,
          request.NormalizedText.Length);
        return Result.Failure<TtsSynthesisResult>(
          AudioErrors.ProviderFailure("Timeout ao aguardar resposta do ElevenLabs."));
      }
      catch (HttpRequestException ex) when (!cancellationToken.IsCancellationRequested)
      {
        if (attempt < MaxAttempts)
        {
          var delay = ComputeBackoffDelay(attempt);
          _logger.LogWarning(
            ex,
            "Erro transitório de conexão ao chamar ElevenLabs na tentativa {Attempt}/{MaxAttempts}.",
            attempt,
            MaxAttempts);

          await _delayAsync(delay, cancellationToken);
          continue;
        }

        _logger.LogError(ex, "Falha de conexão ao chamar ElevenLabs após {MaxAttempts} tentativas.", MaxAttempts);
        return Result.Failure<TtsSynthesisResult>(AudioErrors.ProviderFailure("Falha de conexão com o ElevenLabs."));
      }
    }

    return Result.Failure<TtsSynthesisResult>(AudioErrors.ProviderFailure("Número máximo de tentativas excedido."));
  }

  private static TimeSpan ComputeBackoffDelay(int attempt) =>
    TimeSpan.FromMilliseconds(400 * Math.Pow(2, attempt - 1));

  private static async Task<string> ReadSafeErrorSnippetAsync(
    HttpResponseMessage response,
    CancellationToken cancellationToken)
  {
    try
    {
      var body = await response.Content.ReadAsStringAsync(cancellationToken);
      if (string.IsNullOrWhiteSpace(body))
      {
        return "(vazio)";
      }

      var trimmed = body.Trim().ReplaceLineEndings(" ");
      return trimmed.Length <= 400 ? trimmed : trimmed[..400] + "…";
    }
    catch
    {
      return "(indisponível)";
    }
  }

  private sealed record ElevenLabsTtsPayload(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("model_id")] string ModelId,
    [property: JsonPropertyName("voice_settings")] ElevenLabsVoiceSettings VoiceSettings);

  private sealed record ElevenLabsVoiceSettings(
    [property: JsonPropertyName("stability")] double Stability,
    [property: JsonPropertyName("similarity_boost")] double SimilarityBoost);
}
