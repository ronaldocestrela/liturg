using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Domain.Entities;

/// <summary>
/// Evento imutável (append-only) de consumo, cache hit e custo estimado de síntese TTS no ledger <c>audio.TtsUsageEvents</c> (ADR-0056).
/// </summary>
public sealed class TtsUsageEvent
{
  private TtsUsageEvent()
  {
    ResourceKey = string.Empty;
    Provider = string.Empty;
    ModelId = string.Empty;
    VoiceId = string.Empty;
  }

  /// <summary>
  /// Identificador único do evento de uso.
  /// </summary>
  public Guid Id { get; private set; }

  /// <summary>
  /// Identificador do assinante que disparou a operação, ou <c>null</c> para jobs/CLI.
  /// </summary>
  public Guid? UserId { get; private set; }

  /// <summary>
  /// Origem operacional do evento (Job diário, Sob demanda, CLI ou Backoffice).
  /// </summary>
  public TtsTriggerSource TriggerSource { get; private set; }

  /// <summary>
  /// Chave canônica do recurso de áudio atendido ou sintetizado.
  /// </summary>
  public string ResourceKey { get; private set; }

  /// <summary>
  /// Nome do provedor TTS associado ao evento (ex.: <c>ElevenLabs</c>).
  /// </summary>
  public string Provider { get; private set; }

  /// <summary>
  /// Identificador do modelo TTS utilizado.
  /// </summary>
  public string ModelId { get; private set; }

  /// <summary>
  /// Identificador da voz utilizada.
  /// </summary>
  public string VoiceId { get; private set; }

  /// <summary>
  /// Quantidade de caracteres sintetizados (ou 0 quando atendido em cache hit).
  /// </summary>
  public int CharacterCount { get; private set; }

  /// <summary>
  /// Custo estimado em USD (precisão de até 6 casas decimais).
  /// </summary>
  public decimal EstimatedCostUsd { get; private set; }

  /// <summary>
  /// Indica se a requisição foi atendida integralmente pelo cache global sem chamar o provedor TTS.
  /// </summary>
  public bool CacheHit { get; private set; }

  /// <summary>
  /// Instante UTC de criação do evento.
  /// </summary>
  public DateTimeOffset CreatedAtUtc { get; private set; }

  /// <summary>
  /// Cria um novo evento imutável de uso/custo TTS validando invariantes de domínio.
  /// </summary>
  /// <param name="userId">Usuário associado ou <c>null</c> para processos de sistema.</param>
  /// <param name="triggerSource">Origem do disparo.</param>
  /// <param name="resourceKey">Chave do recurso narrado.</param>
  /// <param name="provider">Nome do provedor TTS.</param>
  /// <param name="modelId">Modelo TTS.</param>
  /// <param name="voiceId">Voz TTS.</param>
  /// <param name="characterCount">Quantidade de caracteres contabilizados.</param>
  /// <param name="estimatedCostUsd">Custo estimado em USD.</param>
  /// <param name="cacheHit">Indica se houve acerto de cache global.</param>
  /// <param name="createdAtUtc">Instante UTC do evento.</param>
  /// <returns><see cref="Result{T}"/> com o evento criado ou erro de validação.</returns>
  public static Result<TtsUsageEvent> Create(
    Guid? userId,
    TtsTriggerSource triggerSource,
    string resourceKey,
    string provider,
    string modelId,
    string voiceId,
    int characterCount,
    decimal estimatedCostUsd,
    bool cacheHit,
    DateTimeOffset createdAtUtc)
  {
    if (string.IsNullOrWhiteSpace(resourceKey) || resourceKey.Trim().Length > 160)
    {
      return Result.Failure<TtsUsageEvent>(AudioErrors.InvalidResourceKey);
    }

    if (string.IsNullOrWhiteSpace(provider)
      || string.IsNullOrWhiteSpace(modelId)
      || string.IsNullOrWhiteSpace(voiceId))
    {
      return Result.Failure<TtsUsageEvent>(AudioErrors.InvalidSynthesisIdentity);
    }

    if (characterCount < 0 || estimatedCostUsd < 0m)
    {
      return Result.Failure<TtsUsageEvent>(AudioErrors.InvalidUsageMetrics);
    }

    var usageEvent = new TtsUsageEvent
    {
      Id = Guid.NewGuid(),
      UserId = userId,
      TriggerSource = triggerSource,
      ResourceKey = resourceKey.Trim(),
      Provider = provider.Trim(),
      ModelId = modelId.Trim(),
      VoiceId = voiceId.Trim(),
      CharacterCount = characterCount,
      EstimatedCostUsd = decimal.Round(estimatedCostUsd, 6, MidpointRounding.AwayFromZero),
      CacheHit = cacheHit,
      CreatedAtUtc = createdAtUtc
    };

    return Result.Success(usageEvent);
  }
}
