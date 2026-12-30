namespace Liturg.Tests.Unit.Architecture;

/// <summary>
/// Garante os artefatos de governança (ADRs 0055–0057), composição do módulo <c>Audio</c> e provisionamento MinIO da Fase 0.
/// </summary>
public sealed class AudioGovernanceAndInfraTests
{
  private static readonly string RepositoryRoot = FindRepositoryRoot();

  /// <summary>
  /// Verifica que os ADRs 0055, 0056 e 0057 existem em <c>docs/adr/</c> e documentam as decisões essenciais do módulo <c>Audio</c>.
  /// </summary>
  [Fact]
  public void Audio_adrs_0055_to_0057_must_exist_with_required_governance_decisions()
  {
    var adr55Path = Path.Combine(RepositoryRoot, "docs/adr/0055-modulo-audio-tts-normalizador-e-cache-deterministico.md");
    var adr56Path = Path.Combine(RepositoryRoot, "docs/adr/0056-armazenamento-minio-presigned-urls-geracao-hibrida-e-guardrails.md");
    var adr57Path = Path.Combine(RepositoryRoot, "docs/adr/0057-player-audio-multiplataforma-e-download-offline-7-dias.md");

    Assert.True(File.Exists(adr55Path), $"ADR-0055 ausente: {adr55Path}");
    Assert.True(File.Exists(adr56Path), $"ADR-0056 ausente: {adr56Path}");
    Assert.True(File.Exists(adr57Path), $"ADR-0057 ausente: {adr57Path}");

    var adr55 = File.ReadAllText(adr55Path);
    Assert.Contains("ADR-0055", adr55);
    Assert.Contains("audio", adr55);
    Assert.Contains("ITextToSpeechProvider", adr55);
    Assert.Contains("ElevenLabs", adr55);

    var adr56 = File.ReadAllText(adr56Path);
    Assert.Contains("ADR-0056", adr56);
    Assert.Contains("MinIO", adr56);
    Assert.Contains("SubscriptionPolicies.RequireActiveSubscription", adr56);
    Assert.Contains("CORS", adr56);
    Assert.Contains("Range", adr56);
    Assert.Contains("WEB_PUBLIC_URL", adr56);

    var adr57 = File.ReadAllText(adr57Path);
    Assert.Contains("ADR-0057", adr57);
    Assert.Contains("MAUI", adr57);
    Assert.Contains("7 dias", adr57);
  }

  /// <summary>
  /// Verifica que <c>docker-compose.prod.yml</c> provisiona o serviço <c>minio</c> e repassa todas as variáveis <c>Audio__*</c> ao container <c>api</c>.
  /// </summary>
  [Fact]
  public void Production_compose_must_define_minio_service_and_audio_api_env_vars()
  {
    var composePath = Path.Combine(RepositoryRoot, "docker-compose.prod.yml");
    Assert.True(File.Exists(composePath), $"docker-compose.prod.yml ausente: {composePath}");

    var content = File.ReadAllText(composePath);

    Assert.Contains("minio:", content);
    Assert.Contains("image: coollabsio/minio", content);
    Assert.Contains("container_name: liturg-prod-minio", content);
    Assert.Contains("liturg-prod-minio-data:", content);
    Assert.Contains("\"mc\", \"ready\", \"local\"", content);
    Assert.Contains("${MINIO_API_BIND_ADDRESS:-127.0.0.1}:${MINIO_API_PORT:-9000}:9000", content);
    Assert.Contains("${MINIO_CONSOLE_BIND_ADDRESS:-127.0.0.1}:${MINIO_CONSOLE_PORT:-9001}:9001", content);
    Assert.Contains("MINIO_ROOT_USER: ${AUDIO_MINIO_ACCESS_KEY:?", content);
    Assert.Contains("MINIO_ROOT_PASSWORD: ${AUDIO_MINIO_SECRET_KEY:?", content);

    Assert.Contains("Audio__Minio__InternalEndpoint: ${AUDIO_MINIO_INTERNAL_ENDPOINT:-http://minio:9000}", content);
    Assert.Contains("Audio__Minio__PublicEndpoint: ${AUDIO_MINIO_PUBLIC_ENDPOINT:-}", content);
    Assert.Contains("Audio__Minio__AccessKey: ${AUDIO_MINIO_ACCESS_KEY:?", content);
    Assert.Contains("Audio__Minio__SecretKey: ${AUDIO_MINIO_SECRET_KEY:?", content);
    Assert.Contains("Audio__Minio__BucketName: ${AUDIO_MINIO_BUCKET_NAME:-liturg-audio}", content);
    Assert.Contains("Audio__Minio__PresignedUrlTtlMinutes: ${AUDIO_MINIO_PRESIGNED_URL_TTL_MINUTES:-15}", content);
    Assert.Contains("Audio__ElevenLabs__ApiKey: ${AUDIO_ELEVENLABS_API_KEY:-}", content);
    Assert.Contains("Audio__ElevenLabs__VoiceId: ${AUDIO_ELEVENLABS_VOICE_ID:-}", content);
    Assert.Contains("Audio__ElevenLabs__ModelId: ${AUDIO_ELEVENLABS_MODEL_ID:-eleven_multilingual_v2}", content);
    Assert.Contains("Audio__ElevenLabs__OutputFormat: ${AUDIO_ELEVENLABS_OUTPUT_FORMAT:-mp3_44100_64}", content);
    Assert.Contains("Audio__Limits__MaxOnDemandGenerationsPerUserPerDay: ${AUDIO_LIMITS_MAX_ONDEMAND_GENERATIONS_PER_USER_PER_DAY:-15}", content);
    Assert.Contains("Audio__Limits__MonthlyCharacterBudget: ${AUDIO_LIMITS_MONTHLY_CHARACTER_BUDGET:-500000}", content);
    Assert.Contains("Audio__DailyPrewarm__Enabled: ${AUDIO_DAILY_PREWARM_ENABLED:-true}", content);
    Assert.Contains("Audio__DailyPrewarm__RunAtLocalTime: ${AUDIO_DAILY_PREWARM_RUN_AT_LOCAL_TIME:-03:00}", content);
  }

  /// <summary>
  /// Verifica que <c>.env.example</c> documenta todas as variáveis do módulo <c>Audio</c>/MinIO sem credenciais embutidas.
  /// </summary>
  [Fact]
  public void Env_example_must_document_audio_and_minio_variables_without_hardcoded_secrets()
  {
    var envExamplePath = Path.Combine(RepositoryRoot, ".env.example");
    Assert.True(File.Exists(envExamplePath), $".env.example ausente: {envExamplePath}");

    var content = File.ReadAllText(envExamplePath);
    Assert.Contains("CORS", content);
    Assert.Contains("Range", content);

    var values = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (var raw in File.ReadAllLines(envExamplePath))
    {
      var trimmed = raw.Trim();
      if (trimmed.Length == 0 || trimmed.StartsWith('#'))
      {
        continue;
      }

      var idx = trimmed.IndexOf('=');
      if (idx > 0)
      {
        values[trimmed[..idx].Trim()] = trimmed[(idx + 1)..].Trim();
      }
    }

    Assert.Equal("127.0.0.1", values["MINIO_API_BIND_ADDRESS"]);
    Assert.Equal("9000", values["MINIO_API_PORT"]);
    Assert.Equal("127.0.0.1", values["MINIO_CONSOLE_BIND_ADDRESS"]);
    Assert.Equal("9001", values["MINIO_CONSOLE_PORT"]);
    Assert.Equal("http://minio:9000", values["AUDIO_MINIO_INTERNAL_ENDPOINT"]);
    Assert.True(values.ContainsKey("AUDIO_MINIO_PUBLIC_ENDPOINT"));
    Assert.Equal(string.Empty, values["AUDIO_MINIO_ACCESS_KEY"]);
    Assert.Equal(string.Empty, values["AUDIO_MINIO_SECRET_KEY"]);
    Assert.Equal("liturg-audio", values["AUDIO_MINIO_BUCKET_NAME"]);
    Assert.Equal("15", values["AUDIO_MINIO_PRESIGNED_URL_TTL_MINUTES"]);
    Assert.Equal(string.Empty, values["AUDIO_ELEVENLABS_API_KEY"]);
    Assert.Equal(string.Empty, values["AUDIO_ELEVENLABS_VOICE_ID"]);
    Assert.Equal("eleven_multilingual_v2", values["AUDIO_ELEVENLABS_MODEL_ID"]);
    Assert.Equal("mp3_44100_64", values["AUDIO_ELEVENLABS_OUTPUT_FORMAT"]);
    Assert.Equal("15", values["AUDIO_LIMITS_MAX_ONDEMAND_GENERATIONS_PER_USER_PER_DAY"]);
    Assert.Equal("500000", values["AUDIO_LIMITS_MONTHLY_CHARACTER_BUDGET"]);
    Assert.Equal("true", values["AUDIO_DAILY_PREWARM_ENABLED"]);
    Assert.Equal("03:00", values["AUDIO_DAILY_PREWARM_RUN_AT_LOCAL_TIME"]);
  }

  /// <summary>
  /// Verifica que o <c>Liturg.ApiHost</c> compõe o módulo <c>Audio</c> via DI e mapeamento de endpoints.
  /// </summary>
  [Fact]
  public void ApiHost_must_compose_audio_module_infrastructure_and_endpoints()
  {
    var csprojPath = Path.Combine(RepositoryRoot, "src/Host/Liturg.ApiHost/Liturg.ApiHost.csproj");
    var programPath = Path.Combine(RepositoryRoot, "src/Host/Liturg.ApiHost/Program.cs");

    var csproj = File.ReadAllText(csprojPath);
    var program = File.ReadAllText(programPath);

    Assert.Contains("Liturg.Modules.Audio.Api.csproj", csproj);
    Assert.Contains("Liturg.Modules.Audio.Infrastructure.csproj", csproj);
    Assert.Contains("AddAudioInfrastructure(", program);
    Assert.Contains("MapAudioEndpoints(", program);
  }

  /// <summary>
  /// Verifica que o checklist de rollout, o pipeline de CI (9 scripts SQL + credenciais MinIO no compose) e o README estão atualizados (Fase 5).
  /// </summary>
  [Fact]
  public void Audio_rollout_checklist_ci_workflow_and_readme_must_be_complete()
  {
    var checklistPath = Path.Combine(RepositoryRoot, "docs/audio/rollout-checklist.md");
    Assert.True(File.Exists(checklistPath), $"Checklist de rollout de áudio ausente: {checklistPath}");

    var checklist = File.ReadAllText(checklistPath);
    Assert.Contains("09-audio.idempotent.sql", checklist);
    Assert.Contains("liturg-audio", checklist);
    Assert.Contains("upload-voice-sample", checklist);
    Assert.Contains("prewarm-bible-audio", checklist);
    Assert.Contains("CORS", checklist);
    Assert.Contains("Rollback", checklist);

    var ciPath = Path.Combine(RepositoryRoot, ".github/workflows/ci-tests.yml");
    var ci = File.ReadAllText(ciPath);
    Assert.Contains("09-audio.idempotent.sql", ci);
    Assert.Contains("AUDIO_MINIO_ACCESS_KEY", ci);
    Assert.Contains("AUDIO_MINIO_SECRET_KEY", ci);

    var readmePath = Path.Combine(RepositoryRoot, "README.md");
    var readme = File.ReadAllText(readmePath);
    Assert.Contains("Liturg.Modules.Audio", readme);
    Assert.Contains("/api/v1/audio/liturgia/{data}", readme);
    Assert.Contains("/api/v1/backoffice/audio/metricas", readme);
    Assert.Contains("docs/audio/rollout-checklist.md", readme);
    Assert.Contains("0055", readme);
    Assert.Contains("0056", readme);
    Assert.Contains("0057", readme);
  }

  private static string FindRepositoryRoot()
  {
    var directory = new DirectoryInfo(AppContext.BaseDirectory);

    while (directory is not null)
    {
      if (File.Exists(Path.Combine(directory.FullName, "Liturg.slnx")))
      {
        return directory.FullName;
      }

      directory = directory.Parent;
    }

    throw new InvalidOperationException("Não foi possível localizar a raiz do repositório (Liturg.slnx).");
  }
}
