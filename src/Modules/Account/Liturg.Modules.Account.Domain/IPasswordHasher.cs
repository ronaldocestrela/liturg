namespace Liturg.Modules.Account.Domain;

/// <summary>
/// Hash e verificação de senha.
/// </summary>
public interface IPasswordHasher
{
  /// <summary>
  /// Gera hash para armazenamento.
  /// </summary>
  string Hash(string password);

  /// <summary>
  /// Verifica senha contra hash.
  /// </summary>
  bool Verify(string password, string hash);
}