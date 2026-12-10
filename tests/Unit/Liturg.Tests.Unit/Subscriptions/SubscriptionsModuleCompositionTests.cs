using System.Xml.Linq;
using Liturg.Modules.Subscriptions.Application;
using Liturg.Modules.Subscriptions.Domain;
using Liturg.Modules.Subscriptions.Infrastructure;
using Liturg.Modules.Subscriptions.Infrastructure.Providers.Stripe;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Unit.Subscriptions;

/// <summary>
/// Verifica a composição inicial e metadados estruturais do módulo Subscriptions.
/// </summary>
public sealed class SubscriptionsModuleCompositionTests
{
  /// <summary>
  /// Garante que o registro de infraestrutura do módulo retorna a coleção de serviços sem falhar.
  /// </summary>
  [Fact]
  public void AddSubscriptionsInfrastructure_registers_cleanly()
  {
    var services = new ServiceCollection();
    var configuration = new ConfigurationBuilder().Build();

    var returned = services.AddSubscriptionsInfrastructure(configuration);

    Assert.Same(services, returned);
    Assert.Equal("subscriptions", SubscriptionsModule.SchemaName);
    Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(StripeClientFactory));
    Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IBillingCustomerRepository));
    Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IPaymentPlanCatalog));
    Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IPaymentCheckoutGateway));
    Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(ListSubscriptionPlansQuery));
    Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(CreateSubscriptionCheckoutCommand));
  }

  /// <summary>
  /// Garante que o SDK Stripe.net permaneça encapsulado exclusivamente na camada Infrastructure (ADR-0049 / ADR-0050).
  /// </summary>
  [Fact]
  public void Subscriptions_non_infrastructure_projects_must_not_reference_stripe_sdk()
  {
    var root = FindRepositoryRoot();
    string[] protectedProjects =
    [
      "src/Modules/Subscriptions/Liturg.Modules.Subscriptions.Domain/Liturg.Modules.Subscriptions.Domain.csproj",
      "src/Modules/Subscriptions/Liturg.Modules.Subscriptions.Application/Liturg.Modules.Subscriptions.Application.csproj",
      "src/Modules/Subscriptions/Liturg.Modules.Subscriptions.Api/Liturg.Modules.Subscriptions.Api.csproj"
    ];

    var violations = new List<string>();
    foreach (var relativePath in protectedProjects)
    {
      var fullPath = Path.Combine(root, relativePath);
      Assert.True(File.Exists(fullPath), $"Csproj ausente: {fullPath}");

      var document = XDocument.Load(fullPath);
      XNamespace msbuild = document.Root?.Name.Namespace ?? XNamespace.None;

      foreach (var pkg in document.Descendants(msbuild + "PackageReference"))
      {
        var include = pkg.Attribute("Include")?.Value ?? string.Empty;
        if (include.StartsWith("Stripe", StringComparison.OrdinalIgnoreCase))
        {
          violations.Add($"{relativePath}: referência proibida ao pacote '{include}'.");
        }
      }
    }

    Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
  }

  private static string FindRepositoryRoot()
  {
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
      if (File.Exists(Path.Combine(directory.FullName, "Liturg.slnx")))
      {
        return directory.FullName;
      }

      directory = directory.Parent;
    }

    throw new InvalidOperationException("Não foi possível localizar a raiz do repositório (Liturg.slnx).");
  }
}
