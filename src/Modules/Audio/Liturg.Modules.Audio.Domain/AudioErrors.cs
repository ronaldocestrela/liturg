using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Domain;

/// <summary>
/// Catálogo canônico de erros previsíveis do módulo de Narração em Áudio (ADR-0001, ADR-0055 e ADR-0056).
/// </summary>
public static class AudioErrors
{
  /// <summary>
  /// Chave de recurso litúrgico ou bíblico ausente ou fora do padrão esperado.
  /// </summary>
  public static readonly Error InvalidResourceKey = new(
    "audio.invalid_resource_key",
    "A chave do recurso de áudio deve ser informada e respeitar o limite máximo permitido.",
    ErrorType.Validation);

  /// <summary>
  /// Hash determinístico de conteúdo ausente ou com formato inválido.
  /// </summary>
  public static readonly Error InvalidContentHash = new(
    "audio.invalid_content_hash",
    "O hash determinístico de conteúdo (SHA-256) é obrigatório e deve ter 64 caracteres hexadecimais.",
    ErrorType.Validation);

  /// <summary>
  /// Identificador de voz, modelo TTS ou versão do normalizador inválido.
  /// </summary>
  public static readonly Error InvalidSynthesisIdentity = new(
    "audio.invalid_synthesis_identity",
    "Identificador de voz, modelo TTS e versão do normalizador são obrigatórios.",
    ErrorType.Validation);

  /// <summary>
  /// Chave de objeto no armazenamento S3/MinIO inválida.
  /// </summary>
  public static readonly Error InvalidObjectKey = new(
    "audio.invalid_object_key",
    "A chave do objeto no armazenamento de áudio é obrigatória.",
    ErrorType.Validation);

  /// <summary>
  /// Texto ou entrada bíblica/litúrgica inválida para normalização de narração.
  /// </summary>
  public static readonly Error InvalidNarrationInput = new(
    "audio.invalid_narration_input",
    "O texto informado para normalização de áudio não pode estar vazio ou sem conteúdo narrável.",
    ErrorType.Validation);

  /// <summary>
  /// Livro bíblico não reconhecido no cânon católico de 73 livros.
  /// </summary>
  public static readonly Error UnknownBibleBook = new(
    "audio.unknown_bible_book",
    "O livro bíblico informado não pertence ao cânon católico de 73 livros.",
    ErrorType.Validation);

  /// <summary>
  /// Número de capítulo inválido para narração bíblica.
  /// </summary>
  public static readonly Error InvalidChapterNumber = new(
    "audio.invalid_chapter_number",
    "O número do capítulo bíblico deve ser maior que zero.",
    ErrorType.Validation);

  /// <summary>
  /// Dados métricos de faixa ou uso inválidos (tamanho, contagem de caracteres, duração ou custo).
  /// </summary>
  public static readonly Error InvalidUsageMetrics = new(
    "audio.invalid_usage_metrics",
    "As métricas de caracteres, tamanho em bytes, duração ou custo estimado não podem ser negativas.",
    ErrorType.Validation);

  /// <summary>
  /// Transição de estado inválida para uma faixa <see cref="Entities.AudioTrack"/>.
  /// </summary>
  public static readonly Error InvalidTrackTransition = new(
    "audio.invalid_track_transition",
    "A transição de estado solicitada para a faixa de áudio não é permitida.",
    ErrorType.Conflict);

  /// <summary>
  /// Faixa de áudio não localizada no catálogo persistido.
  /// </summary>
  public static readonly Error TrackNotFound = new(
    "audio.track_not_found",
    "A faixa de áudio solicitada não foi encontrada.",
    ErrorType.NotFound);

  /// <summary>
  /// Objeto de áudio não encontrado no bucket S3/MinIO.
  /// </summary>
  public static readonly Error ObjectNotFound = new(
    "audio.object_not_found",
    "O arquivo de áudio solicitado não foi encontrado no armazenamento.",
    ErrorType.NotFound);

  /// <summary>
  /// Provedor TTS (ElevenLabs) não configurado com credenciais e voz válidas.
  /// </summary>
  public static readonly Error ProviderNotConfigured = new(
    "audio.tts_provider_not_configured",
    "O provedor de síntese de voz (TTS) não está configurado neste ambiente.",
    ErrorType.ExternalFailure);

  /// <summary>
  /// Armazenamento S3/MinIO não configurado com endpoint, bucket e credenciais válidas.
  /// </summary>
  public static readonly Error StorageNotConfigured = new(
    "audio.storage_not_configured",
    "O armazenamento de áudio (MinIO/S3) não está configurado neste ambiente.",
    ErrorType.ExternalFailure);

  /// <summary>
  /// Timeout ao aguardar aquisição do lock distribuído single-flight para geração de áudio.
  /// </summary>
  public static readonly Error LockTimeout = new(
    "audio.generation_lock_timeout",
    "Outra geração para a mesma faixa de áudio está em andamento. Tente novamente em instantes.",
    ErrorType.Conflict);

  /// <summary>
  /// Data litúrgica inválida ou fora do formato ISO <c>yyyy-MM-dd</c>.
  /// </summary>
  public static readonly Error InvalidLiturgyDate = new(
    "audio.invalid_liturgy_date",
    "A data litúrgica informada é inválida. Utilize o formato AAAA-MM-DD.",
    ErrorType.Validation);

  /// <summary>
  /// Índice canônico de capítulo bíblico fora do intervalo válido (1 a 1.301).
  /// </summary>
  public static readonly Error InvalidBibleChapterIndex = new(
    "audio.invalid_bible_chapter_index",
    "O índice canônico do capítulo bíblico deve estar entre 1 e 1301.",
    ErrorType.Validation);

  /// <summary>
  /// Número de dia inválido para o cronograma do Desafio Bíblico.
  /// </summary>
  public static readonly Error InvalidBibleDayNumber = new(
    "audio.invalid_bible_day_number",
    "O número do dia do desafio bíblico deve ser maior que zero.",
    ErrorType.Validation);

  /// <summary>
  /// Limite diário de novas gerações sob demanda (cache miss) atingido pelo assinante (ADR-0056).
  /// </summary>
  public static readonly Error UserDailyQuotaExceeded = new(
    "audio.user_daily_quota_exceeded",
    "Você atingiu o limite diário de novas narrações geradas sob demanda. Faixas já disponíveis continuam liberadas normalmente.",
    ErrorType.RateLimit);

  /// <summary>
  /// Orçamento mensal global de caracteres TTS esgotado (circuit breaker do ADR-0056).
  /// </summary>
  public static readonly Error MonthlyBudgetExceeded = new(
    "audio.monthly_budget_exceeded",
    "A geração de novas narrações está temporariamente indisponível devido ao limite mensal de síntese. Faixas já em cache continuam disponíveis.",
    ErrorType.ExternalFailure);

  /// <summary>
  /// A liturgia ao vivo não está disponível no momento (apenas catálogo offline) e não há áudio em cache para a data.
  /// </summary>
  public static readonly Error LiturgyLiveUnavailable = new(
    "audio.liturgy_live_unavailable",
    "A liturgia ao vivo do dia está temporariamente indisponível para gerar a narração em áudio. Tente novamente em instantes.",
    ErrorType.ExternalFailure);

  /// <summary>
  /// Amostra fixa gratuita de voz ainda não foi publicada no catálogo.
  /// </summary>
  public static readonly Error FreeSampleNotConfigured = new(
    "audio.free_sample_not_configured",
    "A amostra gratuita de narração ainda não está disponível neste ambiente.",
    ErrorType.NotFound);

  /// <summary>
  /// Arquivo MP3 da amostra gratuita inválido ou vazio.
  /// </summary>
  public static readonly Error InvalidSampleFile = new(
    "audio.invalid_sample_file",
    "O arquivo de áudio MP3 informado para a amostra gratuita é inválido ou está vazio.",
    ErrorType.Validation);

  /// <summary>
  /// Cria um erro de falha externa detalhada do provedor TTS.
  /// </summary>
  /// <param name="detail">Descrição segura do problema ocorrido (sem expor segredos).</param>
  /// <returns>Instância de <see cref="Error"/> classificada como <see cref="ErrorType.ExternalFailure"/>.</returns>
  public static Error ProviderFailure(string detail) => new(
    "audio.tts_provider_failure",
    string.IsNullOrWhiteSpace(detail)
      ? "Falha ao sintetizar o áudio no provedor TTS."
      : $"Falha ao sintetizar o áudio no provedor TTS: {detail}",
    ErrorType.ExternalFailure);

  /// <summary>
  /// Cria um erro de falha externa detalhada no armazenamento S3/MinIO.
  /// </summary>
  /// <param name="detail">Descrição segura do problema ocorrido (sem expor credenciais).</param>
  /// <returns>Instância de <see cref="Error"/> classificada como <see cref="ErrorType.ExternalFailure"/>.</returns>
  public static Error StorageFailure(string detail) => new(
    "audio.storage_failure",
    string.IsNullOrWhiteSpace(detail)
      ? "Falha ao acessar o armazenamento de áudio."
      : $"Falha ao acessar o armazenamento de áudio: {detail}",
    ErrorType.ExternalFailure);

  /// <summary>
  /// Cria um erro de falha técnica ao gerenciar o lock distribuído de geração.
  /// </summary>
  /// <param name="detail">Descrição segura da falha técnica.</param>
  /// <returns>Instância de <see cref="Error"/> classificada como <see cref="ErrorType.ExternalFailure"/>.</returns>
  public static Error LockFailure(string detail) => new(
    "audio.generation_lock_failure",
    string.IsNullOrWhiteSpace(detail)
      ? "Não foi possível coordenar o lock distribuído de geração de áudio."
      : $"Não foi possível coordenar o lock distribuído de geração de áudio: {detail}",
    ErrorType.ExternalFailure);
}
