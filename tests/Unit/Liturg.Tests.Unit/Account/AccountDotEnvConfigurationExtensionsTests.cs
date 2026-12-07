using Liturg.Modules.Account.Infrastructure.Identity;
using Microsoft.Extensions.Configuration;

namespace Liturg.Tests.Unit.Account;

/// <summary>
/// Testes unitários do carregamento de credenciais sensíveis de login social a partir de arquivo .env.
/// </summary>
public sealed class AccountDotEnvConfigurationExtensionsTests
{
  /// <summary>
  /// Mapeia variáveis GOOGLE_*, MICROSOFT_* e APPLE_* do arquivo .env para Account:External:*.
  /// </summary>
  [Fact]
  public void Parse_mapeia_credenciais_sociais_e_ignora_comentarios()
  {
    const string content = """
      # Comentário de configuração
      GOOGLE_AUTH_ENABLED=true
      GOOGLE_CLIENT_ID="google-id-123"
      GOOGLE_CLIENT_SECRET='google-secret-abc'

      MICROSOFT_AUTH_ENABLED=true
      MICROSOFT_CLIENT_ID=ms-id-456
      MICROSOFT_CLIENT_SECRET=ms-secret-def
      MICROSOFT_TENANT_ID=common

      APPLE_AUTH_ENABLED=true
      APPLE_CLIENT_ID=br.com.liturg.web
      APPLE_CLIENT_SECRET=apple-secret-ghi
      APPLE_TEAM_ID=TEAM123456
      APPLE_KEY_ID=KEY789012
      """;

    var values = AccountDotEnvConfigurationExtensions.ParseToAccountSettings(content);
    var config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    Assert.Equal("true", config["Account:External:Google:Enabled"]);
    Assert.Equal("google-id-123", config["Account:External:Google:ClientId"]);
    Assert.Equal("google-secret-abc", config["Account:External:Google:ClientSecret"]);

    Assert.Equal("true", config["Account:External:Microsoft:Enabled"]);
    Assert.Equal("ms-id-456", config["Account:External:Microsoft:ClientId"]);
    Assert.Equal("ms-secret-def", config["Account:External:Microsoft:ClientSecret"]);
    Assert.Equal("common", config["Account:External:Microsoft:TenantId"]);

    Assert.Equal("true", config["Account:External:Apple:Enabled"]);
    Assert.Equal("br.com.liturg.web", config["Account:External:Apple:ClientId"]);
    Assert.Equal("apple-secret-ghi", config["Account:External:Apple:ClientSecret"]);
    Assert.Equal("TEAM123456", config["Account:External:Apple:TeamId"]);
    Assert.Equal("KEY789012", config["Account:External:Apple:KeyId"]);
  }

  /// <summary>
  /// Chaves vazias no .env não sobrescrevem valores já definidos na configuração.
  /// </summary>
  [Fact]
  public void Parse_ignora_valores_vazios_para_chaves_sensiveis()
  {
    const string content = """
      GOOGLE_AUTH_ENABLED=false
      GOOGLE_CLIENT_ID=
      GOOGLE_CLIENT_SECRET=
      JWT_SIGNING_KEY=
      """;

    var values = AccountDotEnvConfigurationExtensions.ParseToAccountSettings(content);

    Assert.Equal("false", values["Account:External:Google:Enabled"]);
    Assert.False(values.ContainsKey("Account:External:Google:ClientId"));
    Assert.False(values.ContainsKey("Account:External:Google:ClientSecret"));
    Assert.False(values.ContainsKey("Account:Jwt:SigningKey"));
  }
}
