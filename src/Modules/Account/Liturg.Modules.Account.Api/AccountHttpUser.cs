using System.Security.Claims;

namespace Liturg.Modules.Account.Api;

/// <summary>
/// Extrai usuário autenticado do HttpContext.
/// </summary>
public static class AccountHttpUser
{
  /// <summary>
  /// Obtém id do usuário ou null.
  /// </summary>
  public static Guid? TryGetUserId(ClaimsPrincipal user)
  {
    var subject = user.FindFirstValue(ClaimTypes.NameIdentifier)
      ?? user.FindFirstValue("sub");
    return Guid.TryParse(subject, out var id) ? id : null;
  }
}