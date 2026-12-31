namespace Liturg.Client.Shared.Services;

/// <summary>
/// Política determinística de rotas permitidas e bloqueadas para exibição de anúncios Google AdSense (ADR-0058).
/// Segue abordagem fail-closed: somente rotas de conteúdo editorial explicitamente autorizadas retornam <c>true</c>.
/// </summary>
public static class AdRoutePolicy
{
  /// <summary>
  /// Verifica se a rota ou URI informada está autorizada a exibir blocos de anúncio.
  /// </summary>
  /// <param name="pathOrUri">Caminho relativo (ex.: <c>/oracoes</c>) ou URI absoluta.</param>
  /// <returns><c>true</c> apenas para rotas de leitura/catálogo permitidas; <c>false</c> para rotas bloqueadas ou desconhecidas.</returns>
  public static bool IsRouteAllowed(string? pathOrUri)
  {
    var normalized = NormalizePath(pathOrUri);
    if (normalized is null)
    {
      return false;
    }

    if (normalized is "/" or "/liturgia" or "/oracoes" or "/tercos" or "/biblia")
    {
      return true;
    }

    // Permite /liturgia/{date} (1 segmento não vazio)
    if (HasSingleSubSegment(normalized, "/liturgia/"))
    {
      return true;
    }

    // Permite /oracoes/{id} (1 segmento não vazio)
    if (HasSingleSubSegment(normalized, "/oracoes/"))
    {
      return true;
    }

    // Bloqueia explicitamente /tercos/{tipo} (player interativo), /assistente, /conta,
    // /login, /configuracoes, /ajustes, /Error, /not-found, /preview, /privacidade, /termos, /sobre, /contato e demais rotas.
    return false;
  }

  /// <summary>
  /// Normaliza uma URI ou caminho relativo para formato <c>/segmento</c> sem query string, fragmento ou barra final.
  /// </summary>
  /// <param name="pathOrUri">Caminho ou URI.</param>
  /// <returns>Caminho normalizado em minúsculas ou <c>null</c> se vazio.</returns>
  public static string? NormalizePath(string? pathOrUri)
  {
    if (string.IsNullOrWhiteSpace(pathOrUri))
    {
      return null;
    }

    var raw = pathOrUri.Trim();
    if (Uri.TryCreate(raw, UriKind.Absolute, out var absoluteUri))
    {
      raw = absoluteUri.AbsolutePath;
    }
    else
    {
      var queryIndex = raw.IndexOfAny(['?', '#']);
      if (queryIndex >= 0)
      {
        raw = raw[..queryIndex];
      }
    }

    if (!raw.StartsWith('/'))
    {
      raw = "/" + raw;
    }

    var trimmed = raw.TrimEnd('/');
    return trimmed.Length == 0 ? "/" : trimmed.ToLowerInvariant();
  }

  private static bool HasSingleSubSegment(string normalizedPath, string prefix)
  {
    if (!normalizedPath.StartsWith(prefix, StringComparison.Ordinal))
    {
      return false;
    }

    var remainder = normalizedPath[prefix.Length..];
    return remainder.Length > 0 && !remainder.Contains('/');
  }
}
