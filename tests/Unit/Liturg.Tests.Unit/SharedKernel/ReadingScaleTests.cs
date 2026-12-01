using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.SharedKernel;

/// <summary>
/// Escalas de leitura permitidas pelo produto.
/// </summary>
public sealed class ReadingScaleTests
{
  [Fact]
  public void Create_accepts_one_point_three_zero_same_as_one_point_three()
  {
    var fromThirty = ReadingScale.Create(1.30m);
    var fromThree = ReadingScale.Create(1.3m);

    Assert.True(fromThirty.IsSuccess);
    Assert.True(fromThree.IsSuccess);
    Assert.Equal(1.3m, fromThirty.Value.Factor);
  }

  [Theory]
  [InlineData(0.92)]
  [InlineData(1.0)]
  [InlineData(1.15)]
  [InlineData(1.3)]
  public void Create_accepts_allowed_scales(decimal factor)
  {
    var result = ReadingScale.Create(factor);

    Assert.True(result.IsSuccess);
    Assert.Equal(factor, result.Value.Factor);
  }

  [Fact]
  public void Create_rejects_out_of_list_scale()
  {
    var result = ReadingScale.Create(1.2m);

    Assert.True(result.IsFailure);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
    Assert.Equal("reading_scale.not_allowed", result.Error.Code);
    Assert.Contains("0,92", result.Error.Message);
    Assert.Throws<InvalidOperationException>(() => _ = result.Value);
  }
}