namespace Liturg.Modules.Liturgy.Application;

/// <summary>
/// Conteúdo bruto obtido da API pública antes da fusão com o catálogo.
/// </summary>
public sealed record LiveLiturgyPayload(
  string? CelebrationTitle,
  string? RawColor,
  LiveLiturgyReading? FirstReading,
  LiveLiturgyPsalm? Psalm,
  LiveLiturgyReading? SecondReading,
  LiveLiturgyReading? Gospel,
  LiveLiturgyMassPrayers? Prayers);

/// <summary>
/// Leitura retornada pela API ao vivo.
/// </summary>
public sealed record LiveLiturgyReading(string? Reference, string? Title, string? Text);

/// <summary>
/// Salmo retornado pela API ao vivo.
/// </summary>
public sealed record LiveLiturgyPsalm(string? Reference, string? Refrain, string? Text);

/// <summary>
/// Orações e antífonas retornadas pela API ao vivo.
/// </summary>
public sealed record LiveLiturgyMassPrayers(
  string? EntranceAntiphon,
  string? Collect,
  string? Offerings,
  string? CommunionAntiphon,
  string? AfterCommunion);