using Android.App;
using Android.Content;
using Android.Content.PM;

namespace Liturg.Mobile;

/// <summary>
/// Activity de retorno para autenticação OIDC via <see cref="Microsoft.Maui.Authentication.WebAuthenticator"/> no Android.
/// </summary>
[Activity(NoHistory = true, LaunchMode = LaunchMode.SingleTop, Exported = true)]
[IntentFilter(
  [Intent.ActionView],
  Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable],
  DataScheme = "liturg",
  DataHost = "auth")]
public sealed class WebAuthenticatorCallbackActivity : Microsoft.Maui.Authentication.WebAuthenticatorCallbackActivity
{
}
