using Liturg.Modules.Liturgy.Application;

namespace Liturg.Modules.Liturgy.Infrastructure;

/// <summary>
/// Mapeia o JSON da API pública para <see cref="LiveLiturgyPayload"/>.
/// </summary>
internal static class LiturgyApiMapper
{
  /// <summary>
  /// Converte a resposta da API em payload de aplicação.
  /// </summary>
  public static LiveLiturgyPayload ToPayload(LiturgyApiResponseDto dto)
  {
    var first = dto.Leituras?.PrimeiraLeitura?.FirstOrDefault();
    var psalm = dto.Leituras?.Salmo?.FirstOrDefault();
    var second = dto.Leituras?.SegundaLeitura?.FirstOrDefault();
    var gospel = dto.Leituras?.Evangelho?.FirstOrDefault();

    return new LiveLiturgyPayload(
      dto.Liturgia,
      dto.Cor,
      ToReading(first),
      ToPsalm(psalm),
      ToReading(second),
      ToReading(gospel),
      new LiveLiturgyMassPrayers(
        dto.Antifonas?.Entrada,
        dto.Oracoes?.Coleta,
        dto.Oracoes?.Oferendas,
        dto.Antifonas?.Comunhao,
        dto.Oracoes?.Comunhao));
  }

  private static LiveLiturgyReading? ToReading(LiturgyApiReadingItemDto? item) =>
    item is null
      ? null
      : new LiveLiturgyReading(item.Referencia, item.Titulo, item.Texto);

  private static LiveLiturgyPsalm? ToPsalm(LiturgyApiPsalmItemDto? item) =>
    item is null
      ? null
      : new LiveLiturgyPsalm(item.Referencia, item.Refrao, item.Texto);
}