using Liturg.SharedKernel;

namespace Liturg.Modules.Audio.Domain.Contracts;

/// <summary>
/// Requisição de síntese de voz enviada ao provedor TTS configurado.
/// </summary>
/// <param name="NormalizedText">Texto já normalizado pelo <c>LiturgicalTextNormalizer</c>.</param>
/// <param name="VoiceId">Identificador opcional da voz (usa a voz padrão configurada quando omitido).</param>
/// <param name="ModelId">Identificador opcional do modelo TTS (usa o modelo padrão configurado quando omitido).</param>
/// <param name="OutputFormat">Formato de saída opcional (padrão <c>mp3_44100_64</c>).</param>
public sealed record TtsSynthesisRequest(
  string NormalizedText,
  string? VoiceId = null,
  string? ModelId = null,
  string? OutputFormat = null);

/// <summary>
/// Resultado binário e metadados produzidos pela síntese de voz TTS.
/// </summary>
/// <param name="AudioBytes">Conteúdo binário do arquivo MP3 gerado.</param>
/// <param name="MimeType">Tipo MIME do áudio gerado (ex.: <c>audio/mpeg</c>).</param>
/// <param name="DurationSeconds">Duração estimada em segundos inteiros, quando determinável.</param>
/// <param name="FileSizeBytes">Tamanho do arquivo em bytes.</param>
/// <param name="CharacterCount">Quantidade de caracteres sintetizados.</param>
/// <param name="ProviderName">Nome do provedor que realizou a síntese (ex.: <c>ElevenLabs</c>).</param>
/// <param name="VoiceId">Voz efetivamente utilizada.</param>
/// <param name="ModelId">Modelo efetivamente utilizado.</param>
public sealed record TtsSynthesisResult(
  byte[] AudioBytes,
  string MimeType,
  int? DurationSeconds,
  long FileSizeBytes,
  int CharacterCount,
  string ProviderName,
  string VoiceId,
  string ModelId);

/// <summary>
/// Abstração de motor Text-to-Speech utilizada pelo módulo <c>Audio</c> (ADR-0055).
/// </summary>
public interface ITextToSpeechProvider
{
  /// <summary>
  /// Nome canônico do provedor TTS (ex.: <c>ElevenLabs</c>).
  /// </summary>
  string ProviderName { get; }

  /// <summary>
  /// Sintetiza o texto normalizado em áudio MP3.
  /// </summary>
  /// <param name="request">Parâmetros da síntese.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns><see cref="Result{T}"/> com o áudio gerado e seus metadados, ou erro tipado.</returns>
  Task<Result<TtsSynthesisResult>> SynthesizeAsync(
    TtsSynthesisRequest request,
    CancellationToken cancellationToken = default);
}
