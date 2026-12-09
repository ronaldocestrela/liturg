using Liturg.Backoffice.Contracts;
using Microsoft.JSInterop;

namespace Liturg.Backoffice.Services;

/// <summary>
/// Abstração para iniciar download de arquivos binários/CSV no navegador do operador.
/// </summary>
public interface IBackofficeFileDownloadService
{
  /// <summary>
  /// Dispara o download de um arquivo CSV exportado pelo Backoffice.
  /// </summary>
  Task DownloadAsync(BackofficeCsvExportFile file, CancellationToken ct = default);
}

/// <summary>
/// Implementação de <see cref="IBackofficeFileDownloadService"/> via Blob JavaScript.
/// </summary>
public sealed class BrowserFileDownloadService : IBackofficeFileDownloadService
{
  private readonly IJSRuntime _js;

  /// <summary>
  /// Inicializa o serviço de download via JS interop.
  /// </summary>
  public BrowserFileDownloadService(IJSRuntime js)
  {
    ArgumentNullException.ThrowIfNull(js);
    _js = js;
  }

  /// <inheritdoc />
  public async Task DownloadAsync(BackofficeCsvExportFile file, CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(file);

    var base64 = Convert.ToBase64String(file.Content);
    await _js.InvokeVoidAsync(
      "liturgBackoffice.downloadBase64File",
      ct,
      file.FileName,
      file.ContentType,
      base64);
  }
}
