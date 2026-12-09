using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.ApiContracts;
using Liturg.SharedKernel;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Orquestra login, cadastro, logout e restauração de sessão de conta.
/// </summary>
public sealed class AccountSessionService : IDisposable
{
  private static readonly HashSet<string> SupportedProviders =
    new(["google", "microsoft", "apple"], StringComparer.OrdinalIgnoreCase);

  private readonly IAccountSessionStore _store;
  private readonly AccountApiClient _api;
  private readonly AccountSyncService _sync;
  private readonly IExternalAuthProviderClient _externalAuth;
  private readonly AccountSessionRefresher? _refresher;
  private IReadOnlyList<ExternalProviderOptionJson>? _cachedProviders;
  private Task? _initializeTask;

  /// <summary>
  /// Inicializa o serviço de sessão de conta.
  /// </summary>
  public AccountSessionService(
    IAccountSessionStore store,
    AccountApiClient api,
    AccountSyncService sync,
    IExternalAuthProviderClient externalAuth,
    AccountSessionRefresher? refresher = null)
  {
    _store = store;
    _api = api;
    _sync = sync;
    _externalAuth = externalAuth;
    _refresher = refresher;

    if (_refresher is not null)
    {
      _refresher.SessionExpired += OnSessionExpired;
    }
  }
  /// <summary>
  /// Evento disparado após alteração do estado de sessão.
  /// </summary>
  public event Action? Changed;

  /// <summary>
  /// Indica usuário autenticado.
  /// </summary>
  public bool IsAuthenticated => _store.IsAuthenticated;

  /// <summary>
  /// E-mail da conta.
  /// </summary>
  public string? Email => _store.Email;

  /// <summary>
  /// Nome exibido.
  /// </summary>
  public string? DisplayName => _store.DisplayName;

  /// <summary>
  /// Indica se a inicialização local da sessão já foi concluída.
  /// </summary>
  public bool IsInitialized { get; private set; }

  /// <summary>
  /// Restaura sessão salva localmente e atualiza para os dados mais recentes da conta quando autenticado.
  /// Chamadas concorrentes ou subsequentes compartilham a mesma operação de inicialização.
  /// </summary>
  public Task InitializeAsync()
  {
    return _initializeTask ??= InitializeCoreAsync();
  }

  private async Task InitializeCoreAsync()
  {
    try
    {
      await _store.LoadAsync();
      if (_store.IsAuthenticated)
      {
        // Em modo offline ou falha de rede, mantém a sessão e os dados locais sem interromper a UI.
        await _sync.SyncLatestOnSessionAsync(CancellationToken.None);
      }

      IsInitialized = true;
      Changed?.Invoke();
    }
    catch
    {
      _initializeTask = null;
      throw;
    }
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

    var sessionResult = await _api.RegisterAsync(email.Trim(), password, displayName.Trim(), ct);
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

    var sessionResult = await _api.SignInAsync(email.Trim(), password, ct);
    return await ApplySessionAsync(sessionResult, ct);
  }

  /// <summary>
  /// Obtém a lista de provedores de login social habilitados e configurados no servidor.
  /// </summary>
  /// <param name="ct">Token de cancelamento.</param>
  /// <returns>
  /// Um <see cref="Result{T}"/> com os identificadores dos provedores ativos (<c>google</c>, <c>microsoft</c>, <c>apple</c>),
  /// ou falha previsível caso o servidor esteja inacessível.
  /// </returns>
  public async Task<Result<IReadOnlyList<string>>> GetEnabledExternalProvidersAsync(CancellationToken ct)
  {
    var providersResult = await ResolveProvidersAsync(ct);
    if (providersResult.IsFailure)
    {
      return Result.Failure<IReadOnlyList<string>>(providersResult.Error);
    }

    var enabled = providersResult.Value
      .Where(p => p.Enabled
        && !string.IsNullOrWhiteSpace(p.ClientId)
        && SupportedProviders.Contains(p.Provider))
      .Select(p => p.Provider.Trim().ToLowerInvariant())
      .Distinct(StringComparer.OrdinalIgnoreCase)
      .ToArray();

    return Result.Success<IReadOnlyList<string>>(enabled);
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

    var tokenResult = await _externalAuth.AcquireIdTokenAsync(normalized, option.ClientId, ct);
    if (tokenResult.IsFailure)
    {
      return Result.Failure(tokenResult.Error);
    }

    var sessionResult = await _api.SignInExternalAsync(normalized, tokenResult.Value, ct);
    return await ApplySessionAsync(sessionResult, ct);
  }

  private async Task<Result<IReadOnlyList<ExternalProviderOptionJson>>> ResolveProvidersAsync(CancellationToken ct)
  {
    if (_cachedProviders is not null)
    {
      return Result.Success(_cachedProviders);
    }

    var loaded = await _api.GetExternalProvidersAsync(ct);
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
    await _store.ClearAsync();
    Changed?.Invoke();
  }

  private async Task<Result> ApplySessionAsync(Result<SessionJson> sessionResult, CancellationToken ct)
  {
    if (sessionResult.IsFailure)
    {
      return Result.Failure(sessionResult.Error);
    }

    var session = sessionResult.Value;
    await _store.SaveSessionAsync(
      session.AccessToken,
      session.RefreshToken,
      session.Email,
      session.DisplayName);

    // A sessão já foi autenticada; atualiza para os dados mais recentes (em offline, retoma depois).
    await _sync.SyncLatestOnSessionAsync(ct);

    Changed?.Invoke();
    return Result.Success();
  }

  private void OnSessionExpired() => Changed?.Invoke();

  /// <inheritdoc />
  public void Dispose()
  {
    if (_refresher is not null)
    {
      _refresher.SessionExpired -= OnSessionExpired;
    }
  }
}
