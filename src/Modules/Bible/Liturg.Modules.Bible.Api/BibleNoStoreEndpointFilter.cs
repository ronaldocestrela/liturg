using Microsoft.AspNetCore.Http;

namespace Liturg.Modules.Bible.Api;

/// <summary>
/// Filtro de endpoint que aplica <c>Cache-Control: no-store</c> em todas as rotas de progresso pessoal do desafio bíblico.
/// </summary>
internal static class BibleNoStoreEndpointFilter
{
  /// <summary>
  /// Define o header <c>Cache-Control: no-store</c> antes de executar o endpoint.
  /// </summary>
  /// <param name="context">Contexto de invocação do endpoint.</param>
  /// <param name="next">Próximo delegate na cadeia de execução.</param>
  /// <returns>Resultado produzido pelo endpoint.</returns>
  public static ValueTask<object?> InvokeAsync(
    EndpointFilterInvocationContext context,
    EndpointFilterDelegate next)
  {
    context.HttpContext.Response.Headers.CacheControl = BibleHttpCache.NoStore;
    return next(context);
  }
}
