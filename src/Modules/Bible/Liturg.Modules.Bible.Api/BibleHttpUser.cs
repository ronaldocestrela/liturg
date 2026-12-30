using System.Security.Claims;

namespace Liturg.Modules.Bible.Api;

/// <summary>
/// Auxiliar para extração do identificador do usuário autenticado a partir das claims do <see cref="ClaimsPrincipal"/>.
/// </summary>
public static class BibleHttpUser
{
  /// <summary>
  /// Tenta extrair o <see cref="Guid"/> válido do usuário autenticado a partir das claims <c>NameIdentifier</c> ou <c>sub</c>.
  /// </summary>
  /// <param name="user">Principal autenticado da requisição HTTP.</param>
  /// <returns>O <see cref="Guid"/> do usuário quando válido e não vazio; caso contrário, <c>null</c>.</returns>
  public static Guid? TryGetUserId(ClaimsPrincipal? user)
  {
    if (user is null)
    {
      return null;
    }

    var subject = user.FindFirstValue(ClaimTypes.NameIdentifier)
      ?? user.FindFirstValue("sub");

    return Guid.TryParse(subject, out var id) && id != Guid.Empty ? id : null;
  }
}
