namespace Liturg.Modules.Audio.Domain;

/// <summary>
/// Escopo funcional da faixa de áudio armazenada globalmente no módulo <c>Audio</c> (ADR-0055).
/// </summary>
public enum AudioTrackScope
{
  /// <summary>
  /// Seção individual da Liturgia da Palavra (<c>FirstReading</c>, <c>Psalm</c>, <c>SecondReading</c> ou <c>Gospel</c>).
  /// </summary>
  LiturgySection = 1,

  /// <summary>
  /// Capítulo canônico completo do Desafio da Bíblia em 1 Ano.
  /// </summary>
  BibleChapter = 2,

  /// <summary>
  /// Amostra fixa gratuita (~15s) utilizada para conversão no paywall.
  /// </summary>
  FreeSample = 3
}

/// <summary>
/// Estado do ciclo de vida de uma faixa de áudio no catálogo persistido.
/// </summary>
public enum AudioTrackStatus
{
  /// <summary>
  /// Síntese em andamento sob lock distribuído single-flight.
  /// </summary>
  Generating = 1,

  /// <summary>
  /// Arquivo MP3 enviado ao MinIO e disponível para emissão de Presigned URL.
  /// </summary>
  Ready = 2,

  /// <summary>
  /// Falha registrada na última tentativa de síntese ou upload.
  /// </summary>
  Failed = 3
}

/// <summary>
/// Origem operacional de um evento de uso/geração registrado no ledger <c>audio.TtsUsageEvents</c> (ADR-0056).
/// </summary>
public enum TtsTriggerSource
{
  /// <summary>
  /// Pré-geração diária automática da Liturgia da Palavra na madrugada.
  /// </summary>
  DailyJob = 1,

  /// <summary>
  /// Solicitação sob demanda iniciada por um assinante autenticado.
  /// </summary>
  OnDemand = 2,

  /// <summary>
  /// Pré-aquecimento em lote disparado pela ferramenta CLI <c>Liturg.KnowledgeIngestor</c>.
  /// </summary>
  CliPrewarm = 3,

  /// <summary>
  /// Re-geração manual solicitada por um operador do Backoffice.
  /// </summary>
  BackofficeRegenerate = 4
}

/// <summary>
/// Seções narradas da Liturgia da Palavra (ADR-0055).
/// </summary>
public enum LiturgyAudioSectionKind
{
  /// <summary>
  /// Primeira Leitura da Missa.
  /// </summary>
  FirstReading = 1,

  /// <summary>
  /// Salmo Responsorial.
  /// </summary>
  Psalm = 2,

  /// <summary>
  /// Segunda Leitura (quando prevista para a celebração).
  /// </summary>
  SecondReading = 3,

  /// <summary>
  /// Proclamação do Santo Evangelho.
  /// </summary>
  Gospel = 4
}
