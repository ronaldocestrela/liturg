using Testcontainers.MsSql;

namespace Liturg.Tests.Integration.Infrastructure;

/// <summary>
/// SQL Server efêmero compartilhado pelos testes de integração da Fase 5.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
  private MsSqlContainer? _container;

  /// <summary>
  /// String de conexão do container em execução.
  /// </summary>
  public string ConnectionString => _container?.GetConnectionString()
    ?? throw new InvalidOperationException("Container SQL ainda não iniciou.");

  /// <inheritdoc />
  public async Task InitializeAsync()
  {
    _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-CU14-ubuntu-22.04").Build();
    await _container.StartAsync();
  }

  /// <inheritdoc />
  public async Task DisposeAsync()
  {
    if (_container is not null)
    {
      await _container.DisposeAsync();
    }
  }
}