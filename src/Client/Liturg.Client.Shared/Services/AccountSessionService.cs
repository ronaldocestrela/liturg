using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.SharedKernel;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Orquestra login, cadastro, logout e restauração de sessão de conta.
/// </summary>
public sealed class AccountSessionService(
  IAccountSessionStore store,
  AccountApiClient api,
  AccountSyncService sync,
  IExternalAuthProviderClient externalAuth)
{
  private static readonly HashSet<string> SupportedProviders =
    new(["google", "microsoft", "apple"], StringComparer.OrdinalIgnoreCase);

  private IReadOnlyList<ExternalProviderOptionJson>? _cachedProviders;
  /// <summary>
  /// Evento disparado após alteração do estado de sessão.
  /// </summary>
  public event Action? Changed;

  /// <summary>
  /// Indica usuário autenticado.
  /// </summary>
  public bool IsAuthenticated => store.IsAuthenticated;

  /// <summary>
  /// E-mail da conta.
  /// </summary>
  public string? Email => store.Email;

  /// <summary>
  /// Nome exibido.
  /// </summary>
  public string? DisplayName => store.DisplayName;

  /// <summary>
  /// Restaura sessão salva localmente e sincroniza favoritos quando autenticado.
  /// </summary>
  public async Task InitializeAsync()
  {
    await store.LoadAsync();
    if (store.IsAuthenticated)
    {
      try
      {
        await sync.TrySyncFavoritesAsync(CancellationToken.None);
        await sync.TrySyncCompletionsAsync(CancellationToken.None);
      }
      catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
      {
        // Em modo offline, mantém a sessão local sem interromper a inicialização da UI.
      }
    }

    Changed?.Invoke();
  }

  /// <summary>
  /// Realiza cadastro de nova conta com e-mail, senha e nome de exibição.
  /// </summary>
  /// <param name="email">Endereço de e-mail da conta.</param>
  /// <param name="password">Senha escolhida pelo usuário.</param>
  /// <param name="displayName">Nome de exibição na conta.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result"/> indicando sucesso ou falha previsível.</returns>
  public async Task<Result> RegisterAsync(string email, string password, string displayName, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(displayName)
        || string.IsNullOrWhiteSpace(email)
        || string.IsNullOrWhiteSpace(password))
    {
      return Result.Failure(new Error(
        "account.validation",
        "Preencha nome, e-mail e senha para criar sua conta.",
        ErrorType.Validation));
    }

    var sessionResult = await api.RegisterAsync(email.Trim(), password, displayName.Trim(), ct);
    return await ApplySessionAsync(sessionResult, ct);
  }

  /// <summary>
  /// Realiza entrada por e-mail e senha.
  /// </summary>
  /// <param name="email">Endereço de e-mail cadastrado.</param>
  /// <param name="password">Senha da conta.</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result"/> indicando sucesso ou falha previsível.</returns>
  public async Task<Result> SignInAsync(string email, string password, CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
    {
      return Result.Failure(new Error(
        "account.validation",
        "Informe seu e-mail e sua senha para entrar.",
        ErrorType.Validation));
    }

    var sessionResult = await api.SignInAsync(email.Trim(), password, ct);
    return await ApplySessionAsync(sessionResult, ct);
  }

  /// <summary>
  /// Realiza entrada ou criação automática de conta via provedor social (Google, Microsoft ou Apple).
  /// </summary>
  /// <param name="provider">Identificador do provedor (<c>google</c>, <c>microsoft</c> ou <c>apple</c>).</param>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>Um <see cref="Result"/> indicando sucesso ou falha previsível.</returns>
  public async Task<Result> SignInWithExternalAsync(string provider, CancellationToken ct)
  {
    var normalized = provider?.Trim().ToLowerInvariant() ?? string.Empty;
    if (!SupportedProviders.Contains(normalized))
    {
      return Result.Failure(new Error(
        "account.provider_unknown",
        "Provedor de entrada não suportado.",
        ErrorType.Validation));
    }

    var providersResult = await ResolveProvidersAsync(ct);
    if (providersResult.IsFailure)
    {
      return Result.Failure(providersResult.Error);
    }

    var option = providersResult.Value.FirstOrDefault(p =>
      string.Equals(p.Provider, normalized, StringComparison.OrdinalIgnoreCase));

    if (option is null || !option.Enabled || string.IsNullOrWhiteSpace(option.ClientId))
    {
      return Result.Failure(new Error(
        "account.provider_unavailable",
        "Entrada social indisponível no momento.",
        ErrorType.ExternalFailure));
    }

    var tokenResult = await externalAuth.AcquireIdTokenAsync(normalized, option.ClientId, ct);
    if (tokenResult.IsFailure)
    {
      return Result.Failure(tokenResult.Error);
    }

    var sessionResult = await api.SignInExternalAsync(normalized, tokenResult.Value, ct);
    return await ApplySessionAsync(sessionResult, ct);
  }

  private async Task<Result<IReadOnlyList<ExternalProviderOptionJson>>> ResolveProvidersAsync(CancellationToken ct)
  {
    if (_cachedProviders is not null)
    {
      return Result.Success(_cachedProviders);
    }

    var loaded = await api.GetExternalProvidersAsync(ct);
    if (loaded.IsSuccess)
    {
      _cachedProviders = loaded.Value;
    }

    return loaded;
  }

  /// <summary>
  /// Encerra sessão localmente.
  /// </summary>
  public async Task SignOutAsync()
  {
    await store.ClearAsync();
    Changed?.Invoke();
  }

  private async Task<Result> ApplySessionAsync(Result<SessionJson> sessionResult, CancellationToken ct)
  {
    if (sessionResult.IsFailure)
    {
      return Result.Failure(sessionResult.Error);
    }

    var session = sessionResult.Value;
    await store.SaveSessionAsync(
      session.AccessToken,
      session.RefreshToken,
      session.Email,
      session.DisplayName);

    try
    {
      await sync.TrySyncFavoritesAsync(ct);
      await sync.TrySyncCompletionsAsync(ct);
    }
    catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
    {
      // A sessão já foi autenticada; a sincronização de favoritos será retomada na próxima conexão.
    }

    Changed?.Invoke();
    return Result.Success();
  }
}
