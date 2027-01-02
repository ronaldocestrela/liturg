using Liturg.Modules.Audio.Domain;
using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Application.Contracts;

/// <summary>
/// Leitura individual da Liturgia da Palavra pronta para normalização e síntese em áudio.
/// </summary>
/// <param name="Section">Seção litúrgica correspondente (<c>FirstReading</c>, <c>SecondReading</c> ou <c>Gospel</c>).</param>
/// <param name="Reference">Referência bíblica da leitura (ex.: <c>1Cor 13,1-13</c>).</param>
/// <param name="Title">Título editorial da leitura.</param>
/// <param name="Text">Texto integral da leitura.</param>
public sealed record LiturgyReadingAudioInput(
  LiturgyAudioSectionKind Section,
  string Reference,
  string Title,
  string Text);

/// <summary>
/// Salmo Responsorial da Liturgia da Palavra pronto para normalização e síntese em áudio.
/// </summary>
/// <param name="Reference">Referência do salmo (ex.: <c>Sl 22(23)</c>).</param>
/// <param name="Refrain">Refrão responsorial.</param>
/// <param name="Text">Estrofes do salmo.</param>
public sealed record LiturgyPsalmAudioInput(
  string Reference,
  string Refrain,
  string Text);

/// <summary>
/// Projeção enxuta das seções da Liturgia da Palavra de uma data (sem acoplamento ao módulo <c>Liturgy</c>).
/// </summary>
/// <param name="Date">Data litúrgica.</param>
/// <param name="CelebrationTitle">Título da celebração do dia.</param>
/// <param name="FirstReading">Primeira Leitura.</param>
/// <param name="Psalm">Salmo Responsorial.</param>
/// <param name="SecondReading">Segunda Leitura (quando prevista).</param>
/// <param name="Gospel">Proclamação do Santo Evangelho.</param>
/// <param name="IsLiveOrigin">Indica se os textos vieram da liturgia ao vivo (<c>AoVivo</c>) e não do catálogo offline de fallback.</param>
public sealed record LiturgyWordAudioSource(
  DateOnly Date,
  string CelebrationTitle,
  LiturgyReadingAudioInput FirstReading,
  LiturgyPsalmAudioInput Psalm,
  LiturgyReadingAudioInput? SecondReading,
  LiturgyReadingAudioInput Gospel,
  bool IsLiveOrigin = true);

/// <summary>
/// Projeção enxuta de um capítulo bíblico canônico pronto para normalização e síntese em áudio.
/// </summary>
/// <param name="CanonicalIndex">Índice canônico global do capítulo (1 a 1.301).</param>
/// <param name="BookAbbreviation">Abreviação canônica CNBB do livro (ex.: <c>Gn</c>, <c>Sl</c>, <c>Jo</c>).</param>
/// <param name="BookName">Nome canônico do livro em Português.</param>
/// <param name="ChapterNumber">Número do capítulo dentro do livro.</param>
/// <param name="Verses">Textos dos versículos em ordem crescente.</param>
public sealed record BibleChapterAudioSource(
  int CanonicalIndex,
  string BookAbbreviation,
  string BookName,
  int ChapterNumber,
  IReadOnlyList<string> Verses);

/// <summary>
/// Projeção enxuta dos capítulos de um dia específico do Desafio da Bíblia em 1 Ano de um usuário.
/// </summary>
/// <param name="DayNumber">Número do dia no cronograma do ciclo ativo.</param>
/// <param name="ScheduledDate">Data prevista para leitura desse dia.</param>
/// <param name="Chapters">Capítulos do dia em ordem canônica.</param>
public sealed record BibleDayAudioSource(
  int DayNumber,
  DateOnly ScheduledDate,
  IReadOnlyList<BibleChapterAudioSource> Chapters);

/// <summary>
/// Porta cross-module somente leitura para obter as seções da Liturgia da Palavra a partir do módulo <c>Liturgy</c>.
/// </summary>
public interface ILiturgyAudioSource
{
  /// <summary>
  /// Obtém as seções da Liturgia da Palavra para a data informada.
  /// </summary>
  /// <param name="date">Data litúrgica desejada.</param>
  /// <param name="forceRefresh">Quando <c>true</c>, ignora o cache local da liturgia e tenta atualização ao vivo.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com as seções da Liturgia da Palavra.</returns>
  Task<Result<LiturgyWordAudioSource>> GetLiturgyWordAsync(
    DateOnly date,
    bool forceRefresh = false,
    CancellationToken cancellationToken = default);
}

/// <summary>
/// Porta cross-module somente leitura para obter capítulos bíblicos e dias do Desafio Bíblico a partir do módulo <c>Bible</c>.
/// </summary>
public interface IBibleAudioSource
{
  /// <summary>
  /// Obtém os metadados e versículos de um capítulo canônico pelo índice global (1 a 1.301).
  /// </summary>
  /// <param name="canonicalIndex">Índice canônico do capítulo.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com o capítulo bíblico ou erro previsível.</returns>
  Task<Result<BibleChapterAudioSource>> GetChapterAsync(
    int canonicalIndex,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Obtém os capítulos ordenados de um dia específico do ciclo ativo do Desafio Bíblico do usuário.
  /// </summary>
  /// <param name="userId">Identificador do usuário assinante.</param>
  /// <param name="dayNumber">Número do dia no cronograma ativo.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com os capítulos do dia ou erro previsível.</returns>
  Task<Result<BibleDayAudioSource>> GetUserDayAsync(
    Guid userId,
    int dayNumber,
    CancellationToken cancellationToken = default);

  /// <summary>
  /// Resolve os índices canônicos dos capítulos de um intervalo de dias do cronograma padrão de 365 dias.
  /// </summary>
  /// <param name="fromDay">Dia inicial inclusivo (1 a 365).</param>
  /// <param name="toDay">Dia final inclusivo (1 a 365).</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com a lista ordenada de índices canônicos.</returns>
  Task<Result<IReadOnlyList<int>>> GetStandardPlanChaptersForDaysAsync(
    int fromDay,
    int toDay,
    CancellationToken cancellationToken = default);
}

/// <summary>
/// Configurações somente leitura de síntese TTS, Presigned URLs e guardrails expostas à camada Application.
/// </summary>
public interface IAudioSynthesisSettings
{
  /// <summary>
  /// Identificador da voz principal configurada no provedor TTS.
  /// </summary>
  string VoiceId { get; }

  /// <summary>
  /// Identificador do modelo TTS configurado (ex.: <c>eleven_multilingual_v2</c> ou <c>eleven_flash_v2_5</c>).
  /// </summary>
  string ModelId { get; }

  /// <summary>
  /// Formato de saída MP3 configurado (ex.: <c>mp3_44100_64</c>).
  /// </summary>
  string OutputFormat { get; }

  /// <summary>
  /// Validade padrão das Presigned GET URLs emitidas pela API.
  /// </summary>
  TimeSpan PresignedUrlTtl { get; }

  /// <summary>
  /// Máximo diário de novas gerações sob demanda (cache miss) por usuário assinante.
  /// </summary>
  int MaxOnDemandGenerationsPerUserPerDay { get; }

  /// <summary>
  /// Orçamento mensal global de caracteres sintetizados (circuit breaker).
  /// </summary>
  long MonthlyCharacterBudget { get; }

  /// <summary>
  /// Custo estimado em USD por 1.000 caracteres sintetizados (usado no ledger e no <c>--dry-run</c>).
  /// </summary>
  decimal EstimatedUsdPer1000Characters { get; }
}

/// <summary>
/// Contrato de estimativa pura de duração (em segundos) de um buffer MP3.
/// </summary>
public interface IMp3DurationCalculator
{
  /// <summary>
  /// Estima a duração em segundos inteiros de um arquivo MP3.
  /// </summary>
  /// <param name="mp3Bytes">Bytes do arquivo MP3.</param>
  /// <returns>Duração estimada em segundos, ou <c>null</c> quando não determinável.</returns>
  int? EstimateDurationSeconds(ReadOnlySpan<byte> mp3Bytes);
}
