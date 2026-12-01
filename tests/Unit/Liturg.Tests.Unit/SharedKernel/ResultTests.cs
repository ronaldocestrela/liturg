using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.SharedKernel;

/// <summary>
/// Cobre sucesso e falha de <see cref="Result"/> e <see cref="Result{T}"/>.
/// </summary>
public sealed class ResultTests
{
  private static readonly Error SampleError = new("sample.code", "Mensagem de exemplo.", ErrorType.Validation);

  [Fact]
  public void Success_result_has_no_error()
  {
    var result = Result.Success();

    Assert.True(result.IsSuccess);
    Assert.False(result.IsFailure);
  }

  [Fact]
  public void Failure_result_exposes_error()
  {
    var result = Result.Failure(SampleError);

    Assert.True(result.IsFailure);
    Assert.Equal(SampleError, result.Error);
  }

  [Fact]
  public void Accessing_error_on_success_throws()
  {
    var result = Result.Success();

    Assert.Throws<InvalidOperationException>(() => _ = result.Error);
  }

  [Fact]
  public void Success_generic_result_returns_value()
  {
    var result = Result.Success(42);

    Assert.True(result.IsSuccess);
    Assert.Equal(42, result.Value);
  }

  [Fact]
  public void Failure_generic_result_exposes_error()
  {
    var result = Result.Failure<int>(SampleError);

    Assert.True(result.IsFailure);
    Assert.Equal(SampleError, result.Error);
  }

  [Fact]
  public void Accessing_value_on_failure_throws()
  {
    var result = Result.Failure<int>(SampleError);

    Assert.Throws<InvalidOperationException>(() => _ = result.Value);
  }

  [Fact]
  public void Accessing_error_on_success_generic_throws()
  {
    var result = Result.Success("ok");

    Assert.Throws<InvalidOperationException>(() => _ = result.Error);
  }
}