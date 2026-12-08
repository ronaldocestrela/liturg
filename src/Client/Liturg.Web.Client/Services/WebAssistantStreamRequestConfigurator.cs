using Liturg.Client.Shared.Abstractions;
using Microsoft.AspNetCore.Components.WebAssembly.Http;

namespace Liturg.Web.Client.Services;

/// <summary>
/// Habilita streaming progressivo de respostas HTTP (<c>SetBrowserResponseStreamingEnabled(true)</c>)
/// no Blazor WebAssembly para consumo imediato de eventos SSE do Assistente (ADR-0035).
/// </summary>
public sealed class WebAssistantStreamRequestConfigurator : IAssistantStreamRequestConfigurator
{
  /// <inheritdoc />
  public void Configure(HttpRequestMessage request)
  {
    ArgumentNullException.ThrowIfNull(request);
    request.SetBrowserResponseStreamingEnabled(true);
  }
}
