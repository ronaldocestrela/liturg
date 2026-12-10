using Liturg.Backoffice.Services;

namespace Liturg.Tests.Unit.Backoffice;

/// <summary>
/// Testes unitários das regras de RBAC visual (<see cref="BackofficePermissions"/>) e formatação (<see cref="BackofficeFormatters"/>).
/// </summary>
public sealed class BackofficePermissionsAndFormattersTests
{
  [Fact]
  public void Matriz_RBAC_respeita_papeis_Analyst_Support_e_Admin()
  {
    Assert.True(BackofficePermissions.CanRead("Analyst"));
    Assert.True(BackofficePermissions.IsReadOnly("Analyst"));
    Assert.False(BackofficePermissions.CanPerformSupportActions("Analyst"));
    Assert.False(BackofficePermissions.CanPerformAdminActions("Analyst"));

    Assert.True(BackofficePermissions.CanRead("Support"));
    Assert.False(BackofficePermissions.IsReadOnly("Support"));
    Assert.True(BackofficePermissions.CanPerformSupportActions("Support"));
    Assert.False(BackofficePermissions.CanPerformAdminActions("Support"));

    Assert.True(BackofficePermissions.CanRead("Admin"));
    Assert.True(BackofficePermissions.CanPerformSupportActions("Admin"));
    Assert.True(BackofficePermissions.CanPerformAdminActions("Admin"));
  }

  [Fact]
  public void Impede_auto_suspensao_e_auto_alteracao_de_papel()
  {
    var actorId = Guid.NewGuid();
    var otherId = Guid.NewGuid();

    Assert.False(BackofficePermissions.CanSuspendUser("Admin", actorId, actorId, "Active"));
    Assert.True(BackofficePermissions.CanSuspendUser("Admin", actorId, otherId, "Active"));
    Assert.False(BackofficePermissions.CanSuspendUser("Admin", actorId, otherId, "Suspended"));

    Assert.False(BackofficePermissions.CanChangeUserRole("Admin", actorId, actorId));
    Assert.True(BackofficePermissions.CanChangeUserRole("Admin", actorId, otherId));
    Assert.False(BackofficePermissions.CanChangeUserRole("Support", actorId, otherId));

    Assert.True(BackofficePermissions.CanReconcileSubscription("Support", "Stripe"));
    Assert.True(BackofficePermissions.CanReconcileSubscription("Admin", "Stripe"));
    Assert.False(BackofficePermissions.CanReconcileSubscription("Analyst", "Stripe"));
    Assert.False(BackofficePermissions.CanReconcileSubscription("Admin", "Manual"));
    Assert.False(BackofficePermissions.CanReconcileSubscription("Admin", null));
  }

  [Fact]
  public void Validacao_de_motivo_exige_texto_nao_vazio_ate_500_caracteres()
  {
    Assert.False(BackofficePermissions.IsValidReason(null));
    Assert.False(BackofficePermissions.IsValidReason("   "));
    Assert.True(BackofficePermissions.IsValidReason("Solicitação do titular via chamado #412."));
    Assert.True(BackofficePermissions.IsValidReason(new string('a', 500)));
    Assert.False(BackofficePermissions.IsValidReason(new string('a', 501)));
  }

  [Fact]
  public void Formatadores_de_custos_tokens_latencia_e_percentuais_retornam_valores_legiveis()
  {
    Assert.Equal("$0.0425", BackofficeFormatters.FormatUsd(0.0425m));
    Assert.Equal("$18.50", BackofficeFormatters.FormatUsd(18.50m));
    Assert.Equal("$0.00", BackofficeFormatters.FormatUsd(0m));
    Assert.Equal("1.234.567", BackofficeFormatters.FormatInteger(1_234_567));
    Assert.Equal("420 ms", BackofficeFormatters.FormatMilliseconds(420));
    Assert.Equal("—", BackofficeFormatters.FormatMilliseconds(null));
    Assert.Equal("12,5%", BackofficeFormatters.FormatRatePercent(0.125));
    Assert.Equal("84,2%", BackofficeFormatters.FormatPercent(84.2));
  }
}
