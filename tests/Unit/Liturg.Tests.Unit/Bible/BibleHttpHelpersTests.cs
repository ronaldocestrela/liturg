using System.Security.Claims;
using Liturg.Modules.Bible.Api;
using Microsoft.Extensions.Primitives;

namespace Liturg.Tests.Unit.Bible;

/// <summary>
/// Testes unitários dos auxiliares HTTP (<see cref="BibleHttpCache"/> e <see cref="BibleHttpUser"/>) da camada Api do módulo <c>Bible</c>.
/// </summary>
public sealed class BibleHttpHelpersTests
{
  [Fact]
  public void BuildETag_formats_strong_quoted_etag()
  {
    var etag = BibleHttpCache.BuildETag("abcdef123456");
    Assert.Equal("\"abcdef123456\"", etag);
  }

  [Theory]
  [InlineData("\"abcdef123456\"", true)]
  [InlineData("W/\"abcdef123456\"", true)]
  [InlineData("*", true)]
  [InlineData("\"other\", \"abcdef123456\"", true)]
  [InlineData("\"different\"", false)]
  [InlineData("", false)]
  public void MatchesIfNoneMatch_evaluates_strong_weak_and_wildcard_etags(string headerValue, bool expected)
  {
    var etag = BibleHttpCache.BuildETag("abcdef123456");
    var matches = BibleHttpCache.MatchesIfNoneMatch(new StringValues(headerValue), etag);
    Assert.Equal(expected, matches);
  }

  [Fact]
  public void TryGetUserId_extracts_valid_guid_and_rejects_empty_or_invalid()
  {
    var expectedId = Guid.NewGuid();
    var withSub = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", expectedId.ToString())]));
    var withNameId = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, expectedId.ToString())]));
    var withEmptyGuid = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", Guid.Empty.ToString())]));
    var withInvalid = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "nao-e-guid")]));

    Assert.Equal(expectedId, BibleHttpUser.TryGetUserId(withSub));
    Assert.Equal(expectedId, BibleHttpUser.TryGetUserId(withNameId));
    Assert.Null(BibleHttpUser.TryGetUserId(withEmptyGuid));
    Assert.Null(BibleHttpUser.TryGetUserId(withInvalid));
    Assert.Null(BibleHttpUser.TryGetUserId(null));
  }
}
