using Bunit;
using Liturg.Client.Shared.Abstractions;
using Liturg.Client.Shared.Components;
using Liturg.Client.Shared.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Liturg.Tests.Ui;

/// <summary>
/// Testes de componente bUnit para <see cref="AdSlot"/> cobrindo todas as regras da Política Google AdSense 10502938 (ADR-0058).
/// </summary>
public sealed class AdSlotTests : BunitContext
{
  [Fact]
  public void Nao_renderiza_quando_assinante_pago()
  {
    var service = new FakeAdService { IsPremiumUser = true };
    Services.AddSingleton<IAdService>(service);
    Services.GetRequiredService<NavigationManager>().NavigateTo("https://liturg.app/liturgia");

    var cut = Render<AdSlot>(p => p
      .Add(c => c.SlotKey, AdSlotKeys.LiturgyFooter)
      .Add(c => c.IsContentLoaded, true)
      .Add(c => c.HasContent, true));

    Assert.Empty(cut.Markup.Trim());
    Assert.Empty(service.RequestedSlots);
  }

  [Fact]
  public void Nao_renderiza_quando_offline_no_navegador_ou_na_pagina()
  {
    var service = new FakeAdService { IsOnline = false };
    Services.AddSingleton<IAdService>(service);
    Services.GetRequiredService<NavigationManager>().NavigateTo("https://liturg.app/liturgia");

    var cutOfflineNav = Render<AdSlot>(p => p
      .Add(c => c.SlotKey, AdSlotKeys.LiturgyFooter)
      .Add(c => c.IsContentLoaded, true)
      .Add(c => c.HasContent, true));

    Assert.Empty(cutOfflineNav.Markup.Trim());

    service.IsOnline = true;
    var cutOfflinePage = Render<AdSlot>(p => p
      .Add(c => c.SlotKey, AdSlotKeys.LiturgyFooter)
      .Add(c => c.IsContentLoaded, true)
      .Add(c => c.HasContent, true)
      .Add(c => c.IsOffline, true));

    Assert.Empty(cutOfflinePage.Markup.Trim());
    Assert.Empty(service.RequestedSlots);
  }

  [Fact]
  public void Nao_renderiza_durante_loading_ou_sem_conteudo()
  {
    var service = new FakeAdService();
    Services.AddSingleton<IAdService>(service);
    Services.GetRequiredService<NavigationManager>().NavigateTo("https://liturg.app/oracoes");

    var cutLoading = Render<AdSlot>(p => p
      .Add(c => c.SlotKey, AdSlotKeys.PrayersListFooter)
      .Add(c => c.IsContentLoaded, false)
      .Add(c => c.HasContent, true));

    var cutEmpty = Render<AdSlot>(p => p
      .Add(c => c.SlotKey, AdSlotKeys.PrayersListFooter)
      .Add(c => c.IsContentLoaded, true)
      .Add(c => c.HasContent, false));

    Assert.Empty(cutLoading.Markup.Trim());
    Assert.Empty(cutEmpty.Markup.Trim());
    Assert.Empty(service.RequestedSlots);
  }

  [Fact]
  public void Nao_renderiza_quando_host_mobile_ou_ssr()
  {
    var service = new FakeAdService { IsWebHost = false };
    Services.AddSingleton<IAdService>(service);
    Services.GetRequiredService<NavigationManager>().NavigateTo("https://liturg.app/oracoes");

    var cut = Render<AdSlot>(p => p
      .Add(c => c.SlotKey, AdSlotKeys.PrayersListFooter)
      .Add(c => c.IsContentLoaded, true)
      .Add(c => c.HasContent, true));

    Assert.Empty(cut.Markup.Trim());
    Assert.Empty(service.RequestedSlots);
  }

  [Fact]
  public void Nao_renderiza_sem_consentimento_lgpd_ou_sem_slot_id_configurado()
  {
    var service = new FakeAdService { HasAnalyticsConsent = false };
    Services.AddSingleton<IAdService>(service);
    Services.GetRequiredService<NavigationManager>().NavigateTo("https://liturg.app/tercos");

    var cutNoConsent = Render<AdSlot>(p => p
      .Add(c => c.SlotKey, AdSlotKeys.RosaryHubFooter)
      .Add(c => c.IsContentLoaded, true)
      .Add(c => c.HasContent, true));

    Assert.Empty(cutNoConsent.Markup.Trim());

    service.HasAnalyticsConsent = true;
    service.SlotId = null;
    var cutNoSlotId = Render<AdSlot>(p => p
      .Add(c => c.SlotKey, AdSlotKeys.RosaryHubFooter)
      .Add(c => c.IsContentLoaded, true)
      .Add(c => c.HasContent, true));

    Assert.Empty(cutNoSlotId.Markup.Trim());
    Assert.Empty(service.RequestedSlots);
  }

  [Theory]
  [InlineData("https://liturg.app/conta")]
  [InlineData("https://liturg.app/login")]
  [InlineData("https://liturg.app/ajustes")]
  [InlineData("https://liturg.app/erro")]
  [InlineData("https://liturg.app/not-found")]
  [InlineData("https://liturg.app/tercos/santo-terco")]
  [InlineData("https://liturg.app/assistente")]
  [InlineData("https://liturg.app/sobre")]
  [InlineData("https://liturg.app/contato")]
  public void Nao_renderiza_em_rotas_bloqueadas(string uri)
  {
    var service = new FakeAdService();
    Services.AddSingleton<IAdService>(service);
    Services.GetRequiredService<NavigationManager>().NavigateTo(uri);

    var cut = Render<AdSlot>(p => p
      .Add(c => c.SlotKey, AdSlotKeys.LiturgyFooter)
      .Add(c => c.IsContentLoaded, true)
      .Add(c => c.HasContent, true));

    Assert.Empty(cut.Markup.Trim());
    Assert.Empty(service.RequestedSlots);
  }

  [Fact]
  public void Renderiza_corretamente_quando_todas_condicoes_sao_satisfeitas()
  {
    var service = new FakeAdService();
    Services.AddSingleton<IAdService>(service);
    Services.GetRequiredService<NavigationManager>().NavigateTo("https://liturg.app/oracoes/pai-nosso");

    var cut = Render<AdSlot>(p => p
      .Add(c => c.SlotKey, AdSlotKeys.PrayerDetailFooter)
      .Add(c => c.IsContentLoaded, true)
      .Add(c => c.HasContent, true));

    var aside = cut.Find("aside.liturg-ad-slot");
    var ins = cut.Find("ins.adsbygoogle");

    Assert.Equal("Publicidade", aside.GetAttribute("aria-label"));
    Assert.Equal("ca-pub-6538169713515319", ins.GetAttribute("data-ad-client"));
    Assert.Equal("9988776655", ins.GetAttribute("data-ad-slot"));
    Assert.Contains("Publicidade", cut.Markup, StringComparison.Ordinal);
    Assert.Single(service.RequestedSlots);
  }

  private sealed class FakeAdService : IAdService
  {
    public bool IsWebHost { get; set; } = true;
    public bool IsOnline { get; set; } = true;
    public bool HasAnalyticsConsent { get; set; } = true;
    public bool IsPremiumUser { get; set; }
    public string? PublisherId { get; set; } = "ca-pub-6538169713515319";
    public string? SlotId { get; set; } = "9988776655";
    public bool CanShowWebAds => IsWebHost && HasAnalyticsConsent && !IsPremiumUser && IsOnline;
    public List<string> RequestedSlots { get; } = [];

    public event Action? Changed
    {
      add { }
      remove { }
    }

    public string? ResolveSlotId(string slotKey) => SlotId;

    public bool CanRenderSlot(AdSlotEvaluationRequest request) =>
      AdEligibilityEvaluator.CanRenderSlot(
        IsWebHost,
        HasAnalyticsConsent,
        IsPremiumUser,
        IsOnline,
        PublisherId,
        ResolveSlotId(request.SlotKey),
        request);

    public Task RefreshStateAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task RequestSlotRenderAsync(string slotElementId, CancellationToken cancellationToken = default)
    {
      RequestedSlots.Add(slotElementId);
      return Task.CompletedTask;
    }
  }
}
