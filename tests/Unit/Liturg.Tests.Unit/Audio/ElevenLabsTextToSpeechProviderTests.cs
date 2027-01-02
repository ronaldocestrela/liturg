using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Liturg.Modules.Audio.Domain;
using Liturg.Modules.Audio.Domain.Contracts;
using Liturg.Modules.Audio.Infrastructure.Options;
using Liturg.Modules.Audio.Infrastructure.Tts;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Liturg.Tests.Unit.Audio;

/// <summary>
/// Testes unitários do adaptador <see cref="ElevenLabsTextToSpeechProvider"/> (ADR-0055).
/// </summary>
public sealed class ElevenLabsTextToSpeechProviderTests
{
  [Fact]
  public async Task SynthesizeAsync_returns_mp3_and_duration_on_success()
  {
    var mp3Payload = Mp3DurationEstimatorTests.BuildSyntheticMp3(frameCount: 77, includeId3v2Header: false);
    HttpRequestMessage? capturedRequest = null;

    using var handler = new StubHttpMessageHandler((req, _) =>
    {
      capturedRequest = req;
      var response = new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new ByteArrayContent(mp3Payload)
      };
      response.Content.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
      return Task.FromResult(response);
    });

    var provider = CreateProvider(handler, apiKey: "el-test-key", voiceId: "voice-liturg");

    var result = await provider.SynthesizeAsync(new TtsSynthesisRequest("Primeira Leitura."));

    Assert.True(result.IsSuccess);
    Assert.Equal("ElevenLabs", result.Value.ProviderName);
    Assert.Equal("audio/mpeg", result.Value.MimeType);
    Assert.Equal(mp3Payload.LongLength, result.Value.FileSizeBytes);
    Assert.Equal(2, result.Value.DurationSeconds);
    Assert.Equal("Primeira Leitura.".Length, result.Value.CharacterCount);
    Assert.NotNull(capturedRequest);
    Assert.Equal("/v1/text-to-speech/voice-liturg?output_format=mp3_44100_64", capturedRequest!.RequestUri!.PathAndQuery);
    Assert.Equal("el-test-key", capturedRequest.Headers.GetValues("xi-api-key").Single());
  }

  [Fact]
  public async Task SynthesizeAsync_retries_on_429_and_503_then_succeeds()
  {
    var mp3Payload = Mp3DurationEstimatorTests.BuildSyntheticMp3(frameCount: 39, includeId3v2Header: false);
    var attempts = 0;

    using var handler = new StubHttpMessageHandler((_, _) =>
    {
      attempts++;
      if (attempts == 1)
      {
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests));
      }

      if (attempts == 2)
      {
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
      }

      var ok = new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new ByteArrayContent(mp3Payload)
      };
      ok.Content.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
      return Task.FromResult(ok);
    });

    var provider = CreateProvider(handler, apiKey: "el-test-key", voiceId: "voice-liturg");

    var result = await provider.SynthesizeAsync(new TtsSynthesisRequest("Evangelho."));

    Assert.True(result.IsSuccess);
    Assert.Equal(3, attempts);
  }

  [Fact]
  public async Task SynthesizeAsync_does_not_retry_on_401_unauthorized()
  {
    var attempts = 0;
    using var handler = new StubHttpMessageHandler((_, _) =>
    {
      attempts++;
      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
    });

    var provider = CreateProvider(handler, apiKey: "bad-key", voiceId: "voice-liturg");

    var result = await provider.SynthesizeAsync(new TtsSynthesisRequest("Evangelho."));

    Assert.True(result.IsFailure);
    Assert.Equal("audio.tts_provider_failure", result.Error.Code);
    Assert.Equal(1, attempts);
  }

  [Fact]
  public async Task SynthesizeAsync_returns_provider_failure_when_400_includes_json_error_body()
  {
    var attempts = 0;
    using var handler = new StubHttpMessageHandler((_, _) =>
    {
      attempts++;
      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
      {
        Content = new StringContent("""{"detail":{"status":"character_limit_exceeded","message":"Text exceeds limit"}}""")
      });
    });

    var provider = CreateProvider(handler, apiKey: "el-test-key", voiceId: "voice-liturg");

    var result = await provider.SynthesizeAsync(new TtsSynthesisRequest("Capítulo muito longo."));

    Assert.True(result.IsFailure);
    Assert.Equal("audio.tts_provider_failure", result.Error.Code);
    Assert.Equal(1, attempts);
  }

  [Fact]
  public async Task SynthesizeAsync_does_not_retry_on_http_timeout()
  {
    var attempts = 0;
    using var handler = new StubHttpMessageHandler((_, _) =>
    {
      attempts++;
      throw new TaskCanceledException("Simulated HttpClient timeout.");
    });

    var provider = CreateProvider(handler, apiKey: "el-test-key", voiceId: "voice-liturg");

    var result = await provider.SynthesizeAsync(new TtsSynthesisRequest("Evangelho longo."));

    Assert.True(result.IsFailure);
    Assert.Equal("audio.tts_provider_failure", result.Error.Code);
    Assert.Equal(1, attempts);
  }

  [Fact]
  public async Task SynthesizeAsync_chunks_long_text_sends_prosody_context_and_concatenates_mp3()
  {
    var mp3Chunk = Mp3DurationEstimatorTests.BuildSyntheticMp3(frameCount: 39, includeId3v2Header: true);
    var capturedBodies = new List<string>();

    using var handler = new StubHttpMessageHandler(async (req, ct) =>
    {
      capturedBodies.Add(await req.Content!.ReadAsStringAsync(ct));
      var response = new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new ByteArrayContent(mp3Chunk)
      };
      response.Content.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
      return response;
    });

    // MaxChunkCharacters mínimo no clamp é 1000; montamos um texto de ~2.400 caracteres para gerar 3 fatias.
    var sentences = Enumerable.Range(1, 30)
      .Select(i => $"Versículo {i}: Bem-aventurados os que guardam os preceitos do Senhor de todo o coração.")
      .ToArray();
    var longText = string.Join(' ', sentences);

    var provider = CreateProvider(handler, apiKey: "el-test-key", voiceId: "voice-liturg", maxChunkCharacters: 1000);
    var result = await provider.SynthesizeAsync(new TtsSynthesisRequest(longText));

    Assert.True(result.IsSuccess);
    Assert.Equal(3, capturedBodies.Count);
    Assert.Equal(3, result.Value.DurationSeconds);

    using var doc0 = JsonDocument.Parse(capturedBodies[0]);
    using var doc1 = JsonDocument.Parse(capturedBodies[1]);
    using var doc2 = JsonDocument.Parse(capturedBodies[2]);

    // 1ª fatia: sem previous_text, com next_text.
    Assert.False(doc0.RootElement.TryGetProperty("previous_text", out _));
    Assert.True(doc0.RootElement.TryGetProperty("next_text", out _));

    // 2ª fatia: com previous_text e next_text.
    Assert.True(doc1.RootElement.TryGetProperty("previous_text", out _));
    Assert.True(doc1.RootElement.TryGetProperty("next_text", out _));

    // 3ª fatia: com previous_text, sem next_text.
    Assert.True(doc2.RootElement.TryGetProperty("previous_text", out _));
    Assert.False(doc2.RootElement.TryGetProperty("next_text", out _));
  }

  [Fact]
  public async Task SynthesizeAsync_aborts_immediately_when_intermediate_chunk_fails()
  {
    var mp3Chunk = Mp3DurationEstimatorTests.BuildSyntheticMp3(frameCount: 39, includeId3v2Header: false);
    var calls = 0;

    using var handler = new StubHttpMessageHandler((_, _) =>
    {
      calls++;
      if (calls == 2)
      {
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
          Content = new StringContent("""{"detail":"simulated error"}""")
        });
      }

      var response = new HttpResponseMessage(HttpStatusCode.OK)
      {
        Content = new ByteArrayContent(mp3Chunk)
      };
      response.Content.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
      return Task.FromResult(response);
    });

    var longText = string.Join(' ', Enumerable.Range(1, 30)
      .Select(i => $"Versículo {i}: Bem-aventurados os que guardam os preceitos do Senhor de todo o coração."));

    var provider = CreateProvider(handler, apiKey: "el-test-key", voiceId: "voice-liturg", maxChunkCharacters: 1000);
    var result = await provider.SynthesizeAsync(new TtsSynthesisRequest(longText));

    Assert.True(result.IsFailure);
    Assert.Equal(2, calls);
    Assert.Contains("fatia 2/3", result.Error.Message);
  }

  [Fact]
  public async Task SynthesizeAsync_returns_provider_not_configured_when_api_key_missing()
  {
    using var handler = new StubHttpMessageHandler((_, _) =>
      throw new InvalidOperationException("Não deveria chamar HTTP sem ApiKey."));

    var provider = CreateProvider(handler, apiKey: "", voiceId: "voice-liturg");

    var result = await provider.SynthesizeAsync(new TtsSynthesisRequest("Salmo Responsorial."));

    Assert.True(result.IsFailure);
    Assert.Equal(AudioErrors.ProviderNotConfigured.Code, result.Error.Code);
  }

  private static ElevenLabsTextToSpeechProvider CreateProvider(
    HttpMessageHandler handler,
    string apiKey,
    string voiceId,
    int maxChunkCharacters = 4500)
  {
    var client = new HttpClient(handler)
    {
      BaseAddress = new Uri("https://api.elevenlabs.io/")
    };

    var options = Microsoft.Extensions.Options.Options.Create(new AudioElevenLabsOptions
    {
      ApiKey = apiKey,
      VoiceId = voiceId,
      ModelId = AudioModule.DefaultModelId,
      OutputFormat = AudioModule.DefaultOutputFormat,
      MaxChunkCharacters = maxChunkCharacters
    });

    return new ElevenLabsTextToSpeechProvider(
      client,
      options,
      NullLogger<ElevenLabsTextToSpeechProvider>.Instance,
      (_, _) => Task.CompletedTask);
  }

  private sealed class StubHttpMessageHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
    : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(
      HttpRequestMessage request,
      CancellationToken cancellationToken) => responder(request, cancellationToken);
  }
}
