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
    var maxChunkCharacters = Math.Clamp(_options.MaxChunkCharacters, 1000, 9500);
    var chunks = NarrationTextChunker.Split(request.NormalizedText, maxChunkCharacters);
    if (chunks.Count == 0)
    {
      return Result.Failure<TtsSynthesisResult>(AudioErrors.InvalidNarrationInput);
    }

    var totalStopwatch = Stopwatch.StartNew();
    var chunkAudioBuffers = new List<byte[]>(chunks.Count);
    string? resolvedMimeType = null;
    var totalSynthesizedChars = 0;

    for (var chunkIndex = 0; chunkIndex < chunks.Count; chunkIndex++)
    {
      var chunkText = chunks[chunkIndex];
      var previousText = chunks.Count > 1 && chunkIndex > 0
        ? NarrationTextChunker.ExtractContextSuffix(chunks[chunkIndex - 1])
        : null;
      var nextText = chunks.Count > 1 && chunkIndex < chunks.Count - 1
        ? NarrationTextChunker.ExtractContextPrefix(chunks[chunkIndex + 1])
        : null;

      var chunkResult = await SynthesizeSingleChunkAsync(
        relativeUri,
        chunkText,
        modelId,
        previousText,
        nextText,
        chunkIndex + 1,
        chunks.Count,
        cancellationToken);

      if (chunkResult.IsFailure)
      {
        return Result.Failure<TtsSynthesisResult>(chunkResult.Error);
      }

      chunkAudioBuffers.Add(chunkResult.Value.AudioBytes);
      resolvedMimeType ??= chunkResult.Value.MimeType;
      totalSynthesizedChars += chunkText.Length;
    }

    var mergedAudioBytes = Mp3FrameConcatenator.Concatenate(chunkAudioBuffers);
    if (mergedAudioBytes.Length == 0)
    {
      return Result.Failure<TtsSynthesisResult>(
        AudioErrors.ProviderFailure("Resposta vazia após concatenação dos segmentos MP3 do ElevenLabs."));
    }

    var mimeType = resolvedMimeType ?? "audio/mpeg";
    var durationSeconds = Mp3DurationEstimator.EstimateDurationSeconds(mergedAudioBytes);
    totalStopwatch.Stop();

    _logger.LogInformation(
      "Síntese ElevenLabs concluída em {ElapsedMs}ms (modelo={ModelId}, chunks={ChunkCount}, chars={CharCount}, bytes={FileSizeBytes}, duracao={DurationSeconds}s).",
      totalStopwatch.ElapsedMilliseconds,
      modelId,
      chunks.Count,
      totalSynthesizedChars,
      mergedAudioBytes.LongLength,
      durationSeconds);

    return Result.Success(new TtsSynthesisResult(
      mergedAudioBytes,
      mimeType,
      durationSeconds,
      mergedAudioBytes.LongLength,
      totalSynthesizedChars,
      ProviderName,
      voiceId,
      modelId));
  }

  private async Task<Result<(byte[] AudioBytes, string MimeType)>> SynthesizeSingleChunkAsync(
    string relativeUri,
    string chunkText,
    string modelId,
    string? previousText,
    string? nextText,
    int chunkNumber,
    int totalChunks,
    CancellationToken cancellationToken)
  {
    var payload = new ElevenLabsTtsPayload(
      chunkText,
      modelId,
      new ElevenLabsVoiceSettings(_options.VoiceStability, _options.VoiceSimilarityBoost),
      string.IsNullOrWhiteSpace(previousText) ? null : previousText,
      string.IsNullOrWhiteSpace(nextText) ? null : nextText);

    var chunkSuffix = totalChunks > 1 ? $" (fatia {chunkNumber}/{totalChunks})" : string.Empty;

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
            return Result.Failure<(byte[] AudioBytes, string MimeType)>(
              AudioErrors.ProviderFailure($"Resposta vazia recebida do ElevenLabs{chunkSuffix}."));
          }

          var mimeType = response.Content.Headers.ContentType?.MediaType ?? "audio/mpeg";
          if (totalChunks > 1)
          {
            _logger.LogInformation(
              "Fatia {ChunkNumber}/{TotalChunks} sintetizada no ElevenLabs em {ElapsedMs}ms (chars={CharCount}, bytes={FileSizeBytes}).",
              chunkNumber,
              totalChunks,
              stopwatch.ElapsedMilliseconds,
              chunkText.Length,
              audioBytes.LongLength);
          }

          return Result.Success((audioBytes, mimeType));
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
            "ElevenLabs retornou HTTP {StatusCode} na tentativa {Attempt}/{MaxAttempts}{ChunkSuffix} após {ElapsedMs}ms (chars={CharCount}, detalhe={ErrorSnippet}). Nova tentativa em {DelayMs}ms.",
            statusCode,
            attempt,
            MaxAttempts,
            chunkSuffix,
            stopwatch.ElapsedMilliseconds,
            chunkText.Length,
            errorSnippet,
            delay.TotalMilliseconds);

          await _delayAsync(delay, cancellationToken);
          continue;
        }

        _logger.LogError(
          "Falha definitiva na síntese ElevenLabs com HTTP {StatusCode} na tentativa {Attempt}{ChunkSuffix} após {ElapsedMs}ms (modelo={ModelId}, chars={CharCount}, detalhe={ErrorSnippet}).",
          statusCode,
          attempt,
          chunkSuffix,
          stopwatch.ElapsedMilliseconds,
          modelId,
          chunkText.Length,
          errorSnippet);

        return Result.Failure<(byte[] AudioBytes, string MimeType)>(
          AudioErrors.ProviderFailure($"HTTP {statusCode} retornado pelo ElevenLabs{chunkSuffix}."));
      }
      catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
      {
        // Não faz retry após timeout HTTP: o POST já foi enviado ao ElevenLabs e pode ter sido sintetizado/cobrado.
        _logger.LogError(
          ex,
          "Timeout ao aguardar resposta do ElevenLabs na tentativa {Attempt}{ChunkSuffix} após {ElapsedMs}ms (chars={CharCount}). Retry suprimido para evitar cobrança duplicada.",
          attempt,
          chunkSuffix,
          stopwatch.ElapsedMilliseconds,
          chunkText.Length);
        return Result.Failure<(byte[] AudioBytes, string MimeType)>(
          AudioErrors.ProviderFailure($"Timeout ao aguardar resposta do ElevenLabs{chunkSuffix}."));
      }
      catch (HttpRequestException ex) when (!cancellationToken.IsCancellationRequested)
      {
        if (attempt < MaxAttempts)
        {
          var delay = ComputeBackoffDelay(attempt);
          _logger.LogWarning(
            ex,
            "Erro transitório de conexão ao chamar ElevenLabs na tentativa {Attempt}/{MaxAttempts}{ChunkSuffix}.",
            attempt,
            MaxAttempts,
            chunkSuffix);

          await _delayAsync(delay, cancellationToken);
          continue;
        }

        _logger.LogError(
          ex,
          "Falha de conexão ao chamar ElevenLabs após {MaxAttempts} tentativas{ChunkSuffix}.",
          MaxAttempts,
          chunkSuffix);
        return Result.Failure<(byte[] AudioBytes, string MimeType)>(
          AudioErrors.ProviderFailure($"Falha de conexão com o ElevenLabs{chunkSuffix}."));
      }
    }

    return Result.Failure<(byte[] AudioBytes, string MimeType)>(
      AudioErrors.ProviderFailure($"Número máximo de tentativas excedido{chunkSuffix}."));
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
    [property: JsonPropertyName("voice_settings")] ElevenLabsVoiceSettings VoiceSettings,
    [property: JsonPropertyName("previous_text")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? PreviousText = null,
    [property: JsonPropertyName("next_text")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? NextText = null);

  private sealed record ElevenLabsVoiceSettings(
    [property: JsonPropertyName("stability")] double Stability,
    [property: JsonPropertyName("similarity_boost")] double SimilarityBoost);
}
