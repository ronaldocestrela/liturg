using Liturg.Modules.Liturgy.Domain;

namespace Liturg.Modules.Liturgy.Application;

/// <summary>
/// Obtém a liturgia de uma data com cache, fonte ao vivo e fallback para o catálogo.
/// </summary>
public sealed class GetLiturgyByDate
{
  private readonly ILiturgyRepository _catalog;
  private readonly ILiveLiturgyGateway _liveGateway;
  private readonly ILiturgyDayCache _cache;

  /// <summary>
  /// Cria o caso de uso com as portas informadas.
  /// </summary>
  public GetLiturgyByDate(
    ILiturgyRepository catalog,
    ILiveLiturgyGateway liveGateway,
    ILiturgyDayCache cache)
  {
    _catalog = catalog;
    _liveGateway = liveGateway;
    _cache = cache;
  }

  /// <summary>
  /// Resolve a liturgia do dia; falhas externas acionam o catálogo sem erro HTTP.
  /// </summary>
  /// <param name="date">Data litúrgica já validada.</param>
  /// <param name="forceRefresh">Quando verdadeiro, ignora o cache.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  public async Task<DailyLiturgy> ExecuteAsync(
    DateOnly date,
    bool forceRefresh,
    CancellationToken cancellationToken)
  {
    var dateKey = date.ToString("yyyy-MM-dd");
    var cached = await _cache.FindAsync(dateKey, cancellationToken);

    if (!forceRefresh && cached is not null)
    {
      return cached;
    }

    var catalog = _catalog.GetByDate(date);
    var liveResult = await _liveGateway.FetchAsync(date, cancellationToken);

    if (liveResult.IsFailure || !LiturgyLiveMerge.HasMandatoryReadings(liveResult.Value))
    {
      // Nunca sobrescreve uma liturgia AoVivo já cacheada com o catálogo offline em caso de falha transitória.
      if (cached is not null && cached.Origin == LiturgySource.AoVivo)
      {
        return cached;
      }

      await _cache.StoreAsync(dateKey, catalog, cancellationToken);
      return catalog;
    }

    var merged = LiturgyLiveMerge.Merge(date, catalog, liveResult.Value);
    await _cache.StoreAsync(dateKey, merged, cancellationToken);
    return merged;
  }

  /// <summary>
  /// Resolve a liturgia do dia já projetada no contrato público <see cref="LiturgyDayResponse"/>,
  /// permitindo consumo cross-module sem dependência de <c>Liturg.Modules.Liturgy.Domain</c>.
  /// </summary>
  /// <param name="date">Data litúrgica já validada.</param>
  /// <param name="forceRefresh">Quando verdadeiro, ignora o cache.</param>
  /// <param name="cancellationToken">Token de cancelamento.</param>
  /// <returns>Contrato público da liturgia do dia.</returns>
  public async Task<LiturgyDayResponse> ExecuteResponseAsync(
    DateOnly date,
    bool forceRefresh,
    CancellationToken cancellationToken)
  {
    var daily = await ExecuteAsync(date, forceRefresh, cancellationToken);
    return LiturgyDayResponseMapping.FromDomain(daily);
  }
}