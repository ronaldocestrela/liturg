namespace Liturg.Modules.Liturgy.Infrastructure.Persistence;

/// <summary>
/// Linha de cache da liturgia já resolvida por data.
/// </summary>
public sealed class LiturgyDayCacheEntry
{
  /// <summary>
  /// Chave <c>yyyy-MM-dd</c>.
  /// </summary>
  public string DateKey { get; set; } = string.Empty;

  /// <summary>
  /// Documento JSON do agregado <see cref="Domain.DailyLiturgy"/>.
  /// </summary>
  public string PayloadJson { get; set; } = string.Empty;

  /// <summary>
  /// Momento UTC da gravação.
  /// </summary>
  public DateTimeOffset StoredAtUtc { get; set; }
}