using System.Text.Json.Serialization;

namespace Liturg.Modules.Liturgy.Infrastructure;

internal sealed class LiturgyApiResponseDto
{
  [JsonPropertyName("liturgia")]
  public string? Liturgia { get; init; }

  [JsonPropertyName("cor")]
  public string? Cor { get; init; }

  [JsonPropertyName("oracoes")]
  public LiturgyApiOracoesDto? Oracoes { get; init; }

  [JsonPropertyName("leituras")]
  public LiturgyApiLeiturasDto? Leituras { get; init; }

  [JsonPropertyName("antifonas")]
  public LiturgyApiAntifonasDto? Antifonas { get; init; }
}

internal sealed class LiturgyApiOracoesDto
{
  [JsonPropertyName("coleta")]
  public string? Coleta { get; init; }

  [JsonPropertyName("oferendas")]
  public string? Oferendas { get; init; }

  [JsonPropertyName("comunhao")]
  public string? Comunhao { get; init; }
}

internal sealed class LiturgyApiAntifonasDto
{
  [JsonPropertyName("entrada")]
  public string? Entrada { get; init; }

  [JsonPropertyName("comunhao")]
  public string? Comunhao { get; init; }
}

internal sealed class LiturgyApiLeiturasDto
{
  [JsonPropertyName("primeiraLeitura")]
  public List<LiturgyApiReadingItemDto>? PrimeiraLeitura { get; init; }

  [JsonPropertyName("salmo")]
  public List<LiturgyApiPsalmItemDto>? Salmo { get; init; }

  [JsonPropertyName("segundaLeitura")]
  public List<LiturgyApiReadingItemDto>? SegundaLeitura { get; init; }

  [JsonPropertyName("evangelho")]
  public List<LiturgyApiReadingItemDto>? Evangelho { get; init; }
}

internal sealed class LiturgyApiReadingItemDto
{
  [JsonPropertyName("referencia")]
  public string? Referencia { get; init; }

  [JsonPropertyName("titulo")]
  public string? Titulo { get; init; }

  [JsonPropertyName("texto")]
  public string? Texto { get; init; }
}

internal sealed class LiturgyApiPsalmItemDto
{
  [JsonPropertyName("referencia")]
  public string? Referencia { get; init; }

  [JsonPropertyName("refrao")]
  public string? Refrao { get; init; }

  [JsonPropertyName("texto")]
  public string? Texto { get; init; }
}