namespace Liturg.Tests.Integration.Infrastructure;

/// <summary>
/// Coleção xUnit com um único SQL Server para todos os testes de integração do host.
/// </summary>
[CollectionDefinition(nameof(SqlIntegrationCollection))]
public sealed class SqlIntegrationCollection : ICollectionFixture<SqlServerFixture>;