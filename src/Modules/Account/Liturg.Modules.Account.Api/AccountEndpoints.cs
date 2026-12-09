using Liturg.Modules.Account.Application;
using Liturg.Modules.Account.Domain;
using Liturg.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;

namespace Liturg.Modules.Account.Api;

/// <summary>
/// Endpoints Minimal API do módulo Account.
/// </summary>
public static class AccountEndpoints
{
  /// <summary>
  /// Registra rotas de conta e sincronização.
  /// </summary>
  public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
  {
    var conta = endpoints
      .MapGroup("/conta")
      .AddEndpointFilter(AccountNoStoreEndpointFilter.InvokeAsync);

    conta.MapPost(
        "/cadastro",
        async (RegisterRequest body, RegisterAccount useCase, CancellationToken ct) =>
        {
          var result = await useCase.ExecuteAsync(body.Email, body.Password, body.DisplayName, ct);
          return result.IsSuccess
            ? Results.Ok(ToSession(result.Value))
            : ToProblem(result);
        })
      .WithName("CadastroConta")
      .WithSummary("Cria conta com e-mail e senha")
      .Produces<SessionResponseContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
      .RequireRateLimiting("credencial");

    conta.MapPost(
        "/entrar",
        async (SignInRequest body, SignInWithPassword useCase, CancellationToken ct) =>
        {
          var result = await useCase.ExecuteAsync(body.Email, body.Password, ct);
          return result.IsSuccess ? Results.Ok(ToSession(result.Value)) : ToProblem(result);
        })
      .WithName("EntrarConta")
      .WithSummary("Entra com e-mail e senha")
      .Produces<SessionResponseContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .RequireRateLimiting("credencial");

    conta.MapPost(
        "/atualizar-token",
        async (RefreshRequest body, RefreshSession useCase, CancellationToken ct) =>
        {
          var result = await useCase.ExecuteAsync(body.RefreshToken, ct);
          return result.IsSuccess ? Results.Ok(ToSession(result.Value)) : ToProblem(result);
        })
      .WithName("AtualizarTokenConta")
      .WithSummary("Renova access token com refresh")
      .Produces<SessionResponseContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .RequireRateLimiting("credencial");

    conta.MapGet(
        "/provedores",
        (IConfiguration configuration) =>
        {
          var providers = new[]
          {
            ReadProviderOption(configuration, "google", "Google"),
            ReadProviderOption(configuration, "microsoft", "Microsoft"),
            ReadProviderOption(configuration, "apple", "Apple")
          };
          return Results.Ok(new ExternalProvidersResponse(providers));
        })
      .WithName("ListarProvedoresConta")
      .WithSummary("Lista provedores de login social configurados")
      .WithDescription("Retorna disponibilidade e Client ID público para Google, Microsoft e Apple, sem expor segredos.")
      .Produces<ExternalProvidersResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status429TooManyRequests)
      .RequireRateLimiting("anonimo");

    conta.MapPost(
        "/entrar/{provedor}",
        async (
          string provedor,
          ExternalSignInRequest body,
          SignInWithExternal useCase,
          CancellationToken ct) =>
        {
          var providerResult = AccountProviderParser.Parse(provedor);
          if (providerResult.IsFailure)
          {
            return ToProblem(providerResult);
          }

          var result = await useCase.ExecuteAsync(providerResult.Value, body.IdToken, ct);
          return result.IsSuccess ? Results.Ok(ToSession(result.Value)) : ToProblem(result);
        })
      .WithName("EntrarContaProvedor")
      .WithSummary("Entra com Google, Microsoft ou Apple")
      .WithDescription("Valida o id token OIDC do provedor informado e retorna uma sessão JWT do LITURG.")
      .Produces<SessionResponseContract>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status403Forbidden)
      .ProducesProblem(StatusCodes.Status429TooManyRequests)
      .ProducesProblem(StatusCodes.Status502BadGateway)
      .RequireRateLimiting("credencial");

    var auth = conta.MapGroup("").RequireAuthorization().RequireRateLimiting("autenticado");

    auth.MapPost(
        "/sair",
        async (RefreshRequest body, SignOutAccount useCase, CancellationToken ct) =>
        {
          var result = await useCase.ExecuteAsync(body.RefreshToken, ct);
          return result.IsSuccess ? Results.NoContent() : ToProblem(result);
        })
      .WithName("SairConta")
      .WithSummary("Revoga refresh token")
      .Produces(StatusCodes.Status204NoContent);

    auth.MapPost(
        "/senha",
        async (
          SetPasswordRequest body,
          HttpContext http,
          SetPassword useCase,
          CancellationToken ct) =>
        {
          var userId = AccountHttpUser.TryGetUserId(http.User);
          if (userId is null)
          {
            return ToProblem(Result.Failure(AccountErrors.Unauthorized));
          }

          var result = await useCase.ExecuteAsync(userId.Value, body.Password, ct);
          return result.IsSuccess ? Results.NoContent() : ToProblem(result);
        })
      .WithName("DefinirSenhaConta")
      .WithSummary("Define ou altera senha")
      .Produces(StatusCodes.Status204NoContent)
      .ProducesProblem(StatusCodes.Status400BadRequest);

    auth.MapGet(
        "/favoritos",
        async (HttpContext http, GetFavorites useCase, CancellationToken ct) =>
        {
          var userId = RequireUser(http);
          if (userId is null)
          {
            return ToProblem(Result.Failure(AccountErrors.Unauthorized));
          }

          var snap = await useCase.ExecuteAsync(userId.Value, ct);
          return Results.Ok(new FavoritesResponse(snap.Version, snap.PrayerIds));
        })
      .WithName("ObterFavoritos")
      .WithSummary("Lista favoritos sincronizados")
      .Produces<FavoritesResponse>(StatusCodes.Status200OK);

    auth.MapPut(
        "/favoritos",
        async (FavoritesPutRequest body, HttpContext http, PutFavorites useCase, CancellationToken ct) =>
        {
          var userId = RequireUser(http);
          if (userId is null)
          {
            return ToProblem(Result.Failure(AccountErrors.Unauthorized));
          }

          var write = await useCase.ExecuteAsync(userId.Value, body.Version, body.PrayerIds, ct);
          return ToSyncResult(write, s => new FavoritesResponse(s.Version, s.PrayerIds));
        })
      .WithName("GravarFavoritos")
      .WithSummary("Grava favoritos com versão")
      .Produces<FavoritesResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    auth.MapGet(
        "/preferencias",
        async (HttpContext http, GetPreferences useCase, CancellationToken ct) =>
        {
          var userId = RequireUser(http);
          if (userId is null)
          {
            return ToProblem(Result.Failure(AccountErrors.Unauthorized));
          }

          var snap = await useCase.ExecuteAsync(userId.Value, ct);
          return Results.Ok(new PreferencesResponse(snap.Version, snap.Appearance, snap.ReadingScale));
        })
      .WithName("ObterPreferenciasConta")
      .WithSummary("Lê tema e escala sincronizados")
      .Produces<PreferencesResponse>(StatusCodes.Status200OK);

    auth.MapPut(
        "/preferencias",
        async (PreferencesPutRequest body, HttpContext http, PutPreferences useCase, CancellationToken ct) =>
        {
          var userId = RequireUser(http);
          if (userId is null)
          {
            return ToProblem(Result.Failure(AccountErrors.Unauthorized));
          }

          var write = await useCase.ExecuteAsync(
            userId.Value,
            body.Version,
            body.Appearance,
            body.ReadingScale,
            ct);
          return ToSyncResult(
            write,
            s => new PreferencesResponse(s.Version, s.Appearance, s.ReadingScale));
        })
      .WithName("GravarPreferenciasConta")
      .WithSummary("Grava tema e escala")
      .Produces<PreferencesResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    auth.MapGet(
        "/terco/{tipo}/{conjunto}/progresso",
        async (
          string tipo,
          string conjunto,
          HttpContext http,
          GetRosaryProgress useCase,
          CancellationToken ct) =>
        {
          var userId = RequireUser(http);
          if (userId is null)
          {
            return ToProblem(Result.Failure(AccountErrors.Unauthorized));
          }

          var snap = await useCase.ExecuteAsync(userId.Value, tipo, conjunto, ct);
          return Results.Ok(ToProgress(snap));
        })
      .WithName("ObterProgressoTerco")
      .WithSummary("Lê passo sincronizado do terço")
      .Produces<RosaryProgressResponse>(StatusCodes.Status200OK);

    auth.MapPut(
        "/terco/{tipo}/{conjunto}/progresso",
        async (
          string tipo,
          string conjunto,
          RosaryProgressPutRequest body,
          HttpContext http,
          PutRosaryProgress useCase,
          CancellationToken ct) =>
        {
          var userId = RequireUser(http);
          if (userId is null)
          {
            return ToProblem(Result.Failure(AccountErrors.Unauthorized));
          }

          var write = await useCase.ExecuteAsync(
            userId.Value,
            body.Version,
            tipo,
            conjunto,
            body.StepIndex,
            body.IsCompleted,
            ct);
          return ToSyncResult(write, ToProgress);
        })
      .WithName("GravarProgressoTerco")
      .WithSummary("Grava passo do terço com versão")
      .Produces<RosaryProgressResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    auth.MapGet(
        "/terco/conclusoes",
        async (HttpContext http, GetCompletions useCase, CancellationToken ct) =>
        {
          var userId = RequireUser(http);
          if (userId is null)
          {
            return ToProblem(Result.Failure(AccountErrors.Unauthorized));
          }

          var log = await useCase.ExecuteAsync(userId.Value, ct);
          return Results.Ok(ToCompletions(log));
        })
      .WithName("ObterConclusoesTerco")
      .WithSummary("Lista conclusões sincronizadas")
      .Produces<CompletionsResponse>(StatusCodes.Status200OK);

    auth.MapPost(
        "/terco/conclusoes",
        async (CompletionsPostRequest body, HttpContext http, AppendCompletions useCase, CancellationToken ct) =>
        {
          var userId = RequireUser(http);
          if (userId is null)
          {
            return ToProblem(Result.Failure(AccountErrors.Unauthorized));
          }

          var entries = body.Entries
            .Select(e => new RosaryCompletionEntry(e.Id, e.RosaryKind, e.MysterySet, e.CompletedAtUtc))
            .ToList();
          var write = await useCase.ExecuteAsync(userId.Value, body.Version, entries, ct);
          return ToSyncResult(write, ToCompletions);
        })
      .WithName("AcrescentarConclusoesTerco")
      .WithSummary("Mescla conclusões append-only")
      .Produces<CompletionsResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    auth.MapGet(
        "/atividades",
        async (HttpContext http, GetDevotionalActivities useCase, CancellationToken ct) =>
        {
          var userId = RequireUser(http);
          if (userId is null)
          {
            return ToProblem(Result.Failure(AccountErrors.Unauthorized));
          }

          var log = await useCase.ExecuteAsync(userId.Value, ct);
          return Results.Ok(ToActivities(log));
        })
      .WithName("ObterAtividadesDevocionais")
      .WithSummary("Lista atividades devocionais sincronizadas")
      .WithDescription("Retorna o log append-only versionado de leituras diárias realizadas e orações feitas.")
      .Produces<DevotionalActivitiesResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status401Unauthorized);

    auth.MapPost(
        "/atividades",
        async (
          DevotionalActivitiesPostRequest body,
          HttpContext http,
          AppendDevotionalActivities useCase,
          CancellationToken ct) =>
        {
          var userId = RequireUser(http);
          if (userId is null)
          {
            return ToProblem(Result.Failure(AccountErrors.Unauthorized));
          }

          var entries = body.Entries
            .Select(e => new DevotionalActivityEntry(
              e.Id,
              e.ActivityKind,
              e.ReferenceDate,
              e.ReferenceId,
              e.Title,
              e.CompletedAtUtc))
            .ToList();
          var write = await useCase.ExecuteAsync(userId.Value, body.Version, entries, ct);
          return ToSyncResult(write, ToActivities);
        })
      .WithName("AcrescentarAtividadesDevocionais")
      .WithSummary("Mescla atividades devocionais append-only")
      .WithDescription("Valida e mescla novas leituras diárias realizadas e orações feitas com controle de versão.")
      .Produces<DevotionalActivitiesResponse>(StatusCodes.Status200OK)
      .ProducesProblem(StatusCodes.Status400BadRequest)
      .ProducesProblem(StatusCodes.Status401Unauthorized)
      .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    return endpoints;
  }

  private static Guid? RequireUser(HttpContext http) => AccountHttpUser.TryGetUserId(http.User);

  private static ExternalProviderOptionContract ReadProviderOption(
    IConfiguration configuration,
    string providerKey,
    string sectionName)
  {
    var section = configuration.GetSection($"Account:External:{sectionName}");
    var enabled = section.GetValue("Enabled", false);
    var clientId = section["ClientId"]?.Trim();
    var hasClientId = !string.IsNullOrWhiteSpace(clientId);
    return new ExternalProviderOptionContract(
      providerKey,
      Enabled: enabled && hasClientId,
      ClientId: enabled && hasClientId ? clientId : null);
  }

  private static SessionResponseContract ToSession(SessionResponse response) =>
    new(
      response.AccessToken,
      response.RefreshToken,
      response.ExpiresInSeconds,
      response.Email,
      response.DisplayName);

  private static RosaryProgressResponse ToProgress(RosaryProgressSnapshot snap) =>
    new(snap.Version, snap.RosaryKind, snap.MysterySet, snap.StepIndex, snap.IsCompleted);

  private static CompletionsResponse ToCompletions(RosaryCompletionLog log) =>
    new(
      log.Version,
      log.Entries
        .Select(e => new CompletionEntryResponse(e.Id, e.RosaryKind, e.MysterySet, e.CompletedAtUtc))
        .ToList());

  private static DevotionalActivitiesResponse ToActivities(DevotionalActivityLog log) =>
    new(
      log.Version,
      log.Entries
        .Select(e => new DevotionalActivityEntryContract(
          e.Id,
          e.ActivityKind,
          e.ReferenceDate,
          e.ReferenceId,
          e.Title,
          e.CompletedAtUtc))
        .ToList());

  private static IResult ToSyncResult<TDomain, TContract>(
    SyncWriteResult<TDomain> write,
    Func<TDomain, TContract> map)
  {
    if (write.IsSuccess)
    {
      return Results.Ok(map(write.Value!));
    }

    if (write.IsConflict)
    {
      return Results.Problem(
        title: write.Error.Message,
        statusCode: StatusCodes.Status422UnprocessableEntity,
        extensions: new Dictionary<string, object?>
        {
          ["code"] = write.Error.Code,
          ["errorType"] = write.Error.ErrorType.ToString(),
          ["servidor"] = write.ServerCopy,
          ["cliente"] = write.ClientCopy
        });
    }

    return ToProblem(Result.Failure(write.Error));
  }

  private static IResult ToProblem(Result result)
  {
    var status = ErrorHttpStatus.From(result);
    return Results.Problem(
      title: result.Error.Message,
      statusCode: status,
      extensions: new Dictionary<string, object?>
      {
        ["code"] = result.Error.Code,
        ["errorType"] = result.Error.ErrorType.ToString()
      });
  }

  private static IResult ToProblem<T>(Result<T> result) => ToProblem(Result.Failure(result.Error));
}