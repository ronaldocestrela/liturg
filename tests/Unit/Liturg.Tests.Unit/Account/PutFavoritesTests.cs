using Liturg.Modules.Account.Application;
using Liturg.Modules.Account.Domain;
using Liturg.Modules.Account.Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace Liturg.Tests.Unit.Account;

/// <summary>
/// Caso de uso de favoritos.
/// </summary>
public sealed class PutFavoritesTests
{
  /// <summary>
  /// Grava quando versão coincide.
  /// </summary>
  [Fact]
  public async Task PutFavorites_grava_quando_versao_coincide()
  {
    var repo = new FakeAccountRepository();
    var register = new RegisterAccount(repo, new FakePasswordHasher(), new JwtTokenIssuer(Options.Create(new AccountJwtOptions())));
    var session = await register.ExecuteAsync("a@liturg.test", "senha1234", "Ana", CancellationToken.None);
    Assert.True(session.IsSuccess);

    var user = await repo.FindByEmailAsync("a@liturg.test", CancellationToken.None);
    Assert.NotNull(user);

    var put = new PutFavorites(repo);
    var write = await put.ExecuteAsync(user!.Id, 0, ["pai_nosso"], CancellationToken.None);
    Assert.True(write.IsSuccess);
    Assert.Equal(1, write.Value!.Version);
  }

  /// <summary>
  /// Conflito quando servidor mais novo.
  /// </summary>
  [Fact]
  public async Task PutFavorites_conflita_quando_servidor_mais_novo()
  {
    var repo = new FakeAccountRepository();
    var register = new RegisterAccount(repo, new FakePasswordHasher(), new JwtTokenIssuer(Options.Create(new AccountJwtOptions())));
    var session = await register.ExecuteAsync("b@liturg.test", "senha1234", "Bruno", CancellationToken.None);
    Assert.True(session.IsSuccess);
    var user = await repo.FindByEmailAsync("b@liturg.test", CancellationToken.None);
    Assert.NotNull(user);

    await repo.SaveFavoritesAsync(user!.Id, 2, ["salve_rainha"], CancellationToken.None);

    var put = new PutFavorites(repo);
    var write = await put.ExecuteAsync(user.Id, 0, ["pai_nosso"], CancellationToken.None);
    Assert.True(write.IsConflict);
  }

  private sealed class FakePasswordHasher : IPasswordHasher
  {
    public string Hash(string password) => $"hash:{password}";

    public bool Verify(string password, string hash) => hash == $"hash:{password}";
  }
}