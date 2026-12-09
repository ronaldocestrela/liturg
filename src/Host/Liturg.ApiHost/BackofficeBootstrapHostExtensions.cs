using Liturg.Modules.Account.Application;
using Liturg.Modules.Backoffice.Application;
using Liturg.Modules.Backoffice.Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace Liturg.ApiHost;

/// <summary>
/// Extensão de inicialização responsável pelo bootstrap idempotente do primeiro administrador do Backoffice (ADR-0042).
/// </summary>
public static class BackofficeBootstrapHostExtensions
{
  /// <summary>
  /// Executa o bootstrap seguro do primeiro administrador quando <c>Backoffice:BootstrapAdmin:Email</c> estiver configurado.
  /// </summary>
  /// <param name="app">Aplicação ASP.NET Core configurada.</param>
  public static async Task SeedBackofficeBootstrapAdminAsync(this WebApplication app)
  {
    await using var scope = app.Services.CreateAsyncScope();
    var options = scope.ServiceProvider.GetRequiredService<IOptions<BackofficeBootstrapAdminOptions>>().Value;
    if (string.IsNullOrWhiteSpace(options.Email))
    {
      return;
    }

    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("BackofficeBootstrap");
    var bootstrap = scope.ServiceProvider.GetRequiredService<BootstrapBackofficeAdmin>();
    var result = await bootstrap.ExecuteAsync(
      options.Email,
      options.Password,
      options.DisplayName,
      CancellationToken.None);

    if (result.IsFailure)
    {
      logger.LogWarning(
        "Bootstrap de administrador do Backoffice não concluído ({Code}): {Message}",
        result.Error.Code,
        result.Error.Message);
      return;
    }

    if (result.Value.Outcome is BootstrapAdminOutcome.Created or BootstrapAdminOutcome.Promoted)
    {
      logger.LogInformation(
        "Bootstrap de administrador do Backoffice concluído com desfecho {Outcome} para {Email}.",
        result.Value.Outcome,
        result.Value.Operator?.Email);
    }
  }
}
