using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.SharedKernel;

/// <summary>
/// Trava o mapa HTTP definido no ADR-0006.
/// </summary>
public sealed class ErrorHttpStatusTests
{
  [Theory]
  [InlineData(ErrorType.Validation, 400)]
  [InlineData(ErrorType.Unauthorized, 401)]
  [InlineData(ErrorType.Forbidden, 403)]
  [InlineData(ErrorType.NotFound, 404)]
  [InlineData(ErrorType.Conflict, 422)]
  [InlineData(ErrorType.ExternalFailure, 400)]
  [InlineData(ErrorType.RateLimit, 429)]
  public void From_error_type_returns_expected_status(ErrorType errorType, int expectedStatus)
  {
    Assert.Equal(expectedStatus, ErrorHttpStatus.From(errorType));
  }

  [Fact]
  public void From_success_result_returns_200()
  {
    Assert.Equal(200, ErrorHttpStatus.From(Result.Success()));
    Assert.Equal(200, ErrorHttpStatus.From(Result.Success(1)));
  }

  [Fact]
  public void From_failure_result_returns_mapped_status()
  {
    var error = new Error("rate", "Limite.", ErrorType.RateLimit);
    Assert.Equal(429, ErrorHttpStatus.From(Result.Failure(error)));
    Assert.Equal(429, ErrorHttpStatus.From(Result.Failure<int>(error)));
  }
}