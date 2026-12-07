using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Liturg.Modules.Account.Domain;
using Liturg.Modules.Account.Infrastructure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace Liturg.Tests.Unit.Account;

/// <summary>
/// Testes unitários da verificação de tokens OIDC externos (Google, Microsoft e Apple).
/// </summary>
public sealed class ConfiguredExternalIdentityVerifierTests
{
  /// <summary>
  /// Provedor desabilitado retorna erro previsível de indisponibilidade.
  /// </summary>
  [Fact]
  public async Task Provedor_desabilitado_retorna_provider_unavailable()
  {
    var config = BuildConfig(new Dictionary<string, string?>
    {
      ["Account:External:Google:Enabled"] = "false"
    });
    var verifier = new ConfiguredExternalIdentityVerifier(config, new FakeHostEnvironment("Production"));

    var result = await verifier.VerifyAsync(ExternalProvider.Google, "qualquer-token", CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal(AccountErrors.ProviderUnavailable.Code, result.Error.Code);
  }

  /// <summary>
  /// Prefixo test: é aceito fora de produção quando provedor está habilitado.
  /// </summary>
  [Fact]
  public async Task Token_de_teste_e_aceito_em_desenvolvimento()
  {
    var config = BuildConfig(new Dictionary<string, string?>
    {
      ["Account:External:Google:Enabled"] = "true"
    });
    var verifier = new ConfiguredExternalIdentityVerifier(config, new FakeHostEnvironment("Development"));

    var result = await verifier.VerifyAsync(
      ExternalProvider.Google,
      "test:devoto@liturg.test|Devoto Teste|sub-123",
      CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.Equal("devoto@liturg.test", result.Value.Email);
    Assert.Equal("Devoto Teste", result.Value.DisplayName);
    Assert.Equal("sub-123", result.Value.Subject);
  }

  /// <summary>
  /// Prefixo test: é rejeitado em ambiente de produção.
  /// </summary>
  [Fact]
  public async Task Token_de_teste_e_rejeitado_em_producao()
  {
    var config = BuildConfig(new Dictionary<string, string?>
    {
      ["Account:External:Google:Enabled"] = "true",
      ["Account:External:Google:ClientId"] = "google-client-id"
    });
    var verifier = new ConfiguredExternalIdentityVerifier(config, new FakeHostEnvironment("Production"));

    var result = await verifier.VerifyAsync(
      ExternalProvider.Google,
      "test:devoto@liturg.test|Devoto Teste|sub-123",
      CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal(AccountErrors.ProviderTokenInvalid.Code, result.Error.Code);
  }

  /// <summary>
  /// JWT RS256 válido do Google é verificado via JWKS e retorna claims normalizadas.
  /// </summary>
  [Fact]
  public async Task Jwt_valido_do_google_e_verificado_com_jwks()
  {
    using var rsa = RSA.Create(2048);
    var (jwksJson, signingKey) = CreateRsaJwk(rsa, "kid-google-1");
    var token = CreateSignedJwt(
      signingKey,
      issuer: "https://accounts.google.com",
      audience: "google-client-id",
      claims:
      [
        new Claim("sub", "google-sub-42"),
        new Claim("email", "maria@liturg.test"),
        new Claim("name", "Maria Clara")
      ]);

    var config = BuildConfig(new Dictionary<string, string?>
    {
      ["Account:External:Google:Enabled"] = "true",
      ["Account:External:Google:ClientId"] = "google-client-id"
    });
    var httpFactory = new StubHttpClientFactory(
      "https://accounts.google.com/.well-known/openid-configuration",
      "https://www.googleapis.com/oauth2/v3/certs",
      jwksJson);

    var verifier = new ConfiguredExternalIdentityVerifier(config, new FakeHostEnvironment("Production"), httpFactory);

    var result = await verifier.VerifyAsync(ExternalProvider.Google, token, CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.Equal("maria@liturg.test", result.Value.Email);
    Assert.Equal("Maria Clara", result.Value.DisplayName);
    Assert.Equal("google-sub-42", result.Value.Subject);
  }

  /// <summary>
  /// JWT RS256 multi-tenant da Microsoft é aceito quando o emissor segue o padrão Entra ID v2.
  /// </summary>
  [Fact]
  public async Task Jwt_valido_da_microsoft_multi_tenant_e_verificado()
  {
    using var rsa = RSA.Create(2048);
    var (jwksJson, signingKey) = CreateRsaJwk(rsa, "kid-ms-1");
    const string tenantId = "9188040d-6c67-4c5b-b112-36a304b66dad";
    var token = CreateSignedJwt(
      signingKey,
      issuer: $"https://login.microsoftonline.com/{tenantId}/v2.0",
      audience: "ms-client-id",
      claims:
      [
        new Claim("sub", "ms-sub-99"),
        new Claim("tid", tenantId),
        new Claim("preferred_username", "jose@liturg.test"),
        new Claim("name", "José")
      ]);

    var config = BuildConfig(new Dictionary<string, string?>
    {
      ["Account:External:Microsoft:Enabled"] = "true",
      ["Account:External:Microsoft:ClientId"] = "ms-client-id"
    });
    var httpFactory = new StubHttpClientFactory(
      "https://login.microsoftonline.com/common/v2.0/.well-known/openid-configuration",
      "https://login.microsoftonline.com/common/discovery/v2.0/keys",
      jwksJson);

    var verifier = new ConfiguredExternalIdentityVerifier(config, new FakeHostEnvironment("Production"), httpFactory);

    var result = await verifier.VerifyAsync(ExternalProvider.Microsoft, token, CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.Equal("jose@liturg.test", result.Value.Email);
    Assert.Equal("José", result.Value.DisplayName);
    Assert.Equal("ms-sub-99", result.Value.Subject);
  }

  /// <summary>
  /// JWT RS256 válido da Apple sem claim name usa prefixo do e-mail como nome de exibição.
  /// </summary>
  [Fact]
  public async Task Jwt_valido_da_apple_sem_nome_usa_prefixo_do_email()
  {
    using var rsa = RSA.Create(2048);
    var (jwksJson, signingKey) = CreateRsaJwk(rsa, "kid-apple-1");
    var token = CreateSignedJwt(
      signingKey,
      issuer: "https://appleid.apple.com",
      audience: "apple-service-id",
      claims:
      [
        new Claim("sub", "apple-sub-77"),
        new Claim("email", "teresa@liturg.test")
      ]);

    var config = BuildConfig(new Dictionary<string, string?>
    {
      ["Account:External:Apple:Enabled"] = "true",
      ["Account:External:Apple:ClientId"] = "apple-service-id"
    });
    var httpFactory = new StubHttpClientFactory(
      "https://appleid.apple.com/.well-known/openid-configuration",
      "https://appleid.apple.com/auth/keys",
      jwksJson);

    var verifier = new ConfiguredExternalIdentityVerifier(config, new FakeHostEnvironment("Production"), httpFactory);

    var result = await verifier.VerifyAsync(ExternalProvider.Apple, token, CancellationToken.None);

    Assert.True(result.IsSuccess);
    Assert.Equal("teresa@liturg.test", result.Value.Email);
    Assert.Equal("teresa", result.Value.DisplayName);
    Assert.Equal("apple-sub-77", result.Value.Subject);
  }

  /// <summary>
  /// JWT com audiência divergente é rejeitado como token inválido.
  /// </summary>
  [Fact]
  public async Task Jwt_com_audiencia_incorreta_retorna_provider_token_invalid()
  {
    using var rsa = RSA.Create(2048);
    var (jwksJson, signingKey) = CreateRsaJwk(rsa, "kid-google-2");
    var token = CreateSignedJwt(
      signingKey,
      issuer: "https://accounts.google.com",
      audience: "outro-client-id",
      claims:
      [
        new Claim("sub", "google-sub-42"),
        new Claim("email", "maria@liturg.test")
      ]);

    var config = BuildConfig(new Dictionary<string, string?>
    {
      ["Account:External:Google:Enabled"] = "true",
      ["Account:External:Google:ClientId"] = "google-client-id"
    });
    var httpFactory = new StubHttpClientFactory(
      "https://accounts.google.com/.well-known/openid-configuration",
      "https://www.googleapis.com/oauth2/v3/certs",
      jwksJson);

    var verifier = new ConfiguredExternalIdentityVerifier(config, new FakeHostEnvironment("Production"), httpFactory);

    var result = await verifier.VerifyAsync(ExternalProvider.Google, token, CancellationToken.None);

    Assert.True(result.IsFailure);
    Assert.Equal(AccountErrors.ProviderTokenInvalid.Code, result.Error.Code);
  }

  private static IConfiguration BuildConfig(IDictionary<string, string?> values) =>
    new ConfigurationBuilder().AddInMemoryCollection(values).Build();

  private static (string JwksJson, RsaSecurityKey SigningKey) CreateRsaJwk(RSA rsa, string kid)
  {
    var parameters = rsa.ExportParameters(includePrivateParameters: false);
    var signingKey = new RsaSecurityKey(rsa) { KeyId = kid };
    var jwk = new
    {
      keys = new[]
      {
        new
        {
          kty = "RSA",
          use = "sig",
          alg = "RS256",
          kid,
          n = Base64UrlEncoder.Encode(parameters.Modulus),
          e = Base64UrlEncoder.Encode(parameters.Exponent)
        }
      }
    };
    return (JsonSerializer.Serialize(jwk), signingKey);
  }

  private static string CreateSignedJwt(
    RsaSecurityKey signingKey,
    string issuer,
    string audience,
    IEnumerable<Claim> claims)
  {
    var creds = new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256);
    var now = DateTime.UtcNow;
    var jwt = new JwtSecurityToken(
      issuer: issuer,
      audience: audience,
      claims: claims,
      notBefore: now.AddMinutes(-1),
      expires: now.AddMinutes(10),
      signingCredentials: creds);
    return new JwtSecurityTokenHandler().WriteToken(jwt);
  }

  private sealed class FakeHostEnvironment(string environmentName) : IHostEnvironment
  {
    public string EnvironmentName { get; set; } = environmentName;
    public string ApplicationName { get; set; } = "Liturg.Tests";
    public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
  }

  private sealed class StubHttpClientFactory(string discoveryUrl, string jwksUrl, string jwksJson)
    : IHttpClientFactory
  {
    public HttpClient CreateClient(string name) =>
      new(new StubHandler(discoveryUrl, jwksUrl, jwksJson));

    private sealed class StubHandler(string discoveryUrl, string jwksUrl, string jwksJson) : HttpMessageHandler
    {
      protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
      {
        var uri = request.RequestUri?.ToString();
        if (string.Equals(uri, discoveryUrl, StringComparison.OrdinalIgnoreCase))
        {
          var doc = JsonSerializer.Serialize(new { jwks_uri = jwksUrl });
          return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
          {
            Content = new StringContent(doc, Encoding.UTF8, "application/json")
          });
        }

        if (string.Equals(uri, jwksUrl, StringComparison.OrdinalIgnoreCase))
        {
          return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
          {
            Content = new StringContent(jwksJson, Encoding.UTF8, "application/json")
          });
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
      }
    }
  }
}
