using Liturg.Modules.Backoffice.Domain;
using Liturg.SharedKernel;

namespace Liturg.Tests.Unit.Backoffice;

public sealed class AdminAuditLogTests
{
  private static readonly DateTimeOffset FixedNow = new(2026, 12, 9, 14, 0, 0, TimeSpan.Zero);

  [Fact]
  public void Create_fails_when_reason_is_missing()
  {
    var result = AdminAuditLog.Create(
      FixedNow,
      Guid.NewGuid(),
      "admin@liturg.app",
      "user.suspend",
      "User",
      Guid.NewGuid().ToString(),
      "   ");

    Assert.True(result.IsFailure);
    Assert.Equal(BackofficeErrors.AuditReasonRequired.Code, result.Error.Code);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
  }

  [Fact]
  public void Create_fails_when_reason_exceeds_max_length()
  {
    var longReason = new string('a', AdminAuditLog.MaxReasonLength + 1);

    var result = AdminAuditLog.Create(
      FixedNow,
      Guid.NewGuid(),
      "admin@liturg.app",
      "user.suspend",
      "User",
      Guid.NewGuid().ToString(),
      longReason);

    Assert.True(result.IsFailure);
    Assert.Equal(BackofficeErrors.AuditReasonTooLong.Code, result.Error.Code);
    Assert.Equal(ErrorType.Validation, result.Error.ErrorType);
  }

  [Theory]
  [InlineData(null, "User", "123", "backoffice.audit_action_required")]
  [InlineData("user.suspend", "", "123", "backoffice.audit_target_required")]
  [InlineData("user.suspend", "User", " ", "backoffice.audit_target_required")]
  public void Create_fails_when_action_or_target_missing(
    string? action,
    string? targetType,
    string? targetId,
    string expectedCode)
  {
    var result = AdminAuditLog.Create(
      FixedNow,
      Guid.NewGuid(),
      "admin@liturg.app",
      action,
      targetType,
      targetId,
      "Motivo válido");

    Assert.True(result.IsFailure);
    Assert.Equal(expectedCode, result.Error.Code);
  }

  [Fact]
  public void Create_succeeds_and_trims_fields()
  {
    var actorId = Guid.NewGuid();
    var targetId = Guid.NewGuid().ToString();

    var result = AdminAuditLog.Create(
      FixedNow,
      actorId,
      " admin@liturg.app ",
      " user.suspend ",
      " User ",
      $" {targetId} ",
      " Violação dos termos ",
      " {\"k\":1} ",
      " 127.0.0.1 ");

    Assert.True(result.IsSuccess);
    Assert.NotEqual(Guid.Empty, result.Value.Id);
    Assert.Equal(FixedNow, result.Value.OccurredAtUtc);
    Assert.Equal(actorId, result.Value.ActorUserId);
    Assert.Equal("admin@liturg.app", result.Value.ActorEmail);
    Assert.Equal("user.suspend", result.Value.Action);
    Assert.Equal("User", result.Value.TargetType);
    Assert.Equal(targetId, result.Value.TargetId);
    Assert.Equal("Violação dos termos", result.Value.Reason);
    Assert.Equal("{\"k\":1}", result.Value.MetadataJson);
    Assert.Equal("127.0.0.1", result.Value.IpAddress);
  }
}
