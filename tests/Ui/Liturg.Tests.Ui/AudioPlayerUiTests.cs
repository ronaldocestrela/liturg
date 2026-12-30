using Bunit;
using Liturg.SharedKernel;
using Liturg.UI.Razor.Components;
using Liturg.UI.Razor.Models;
using Liturg.UI.Razor.Screens;
using Liturg.UI.Razor.Theme;
using Xunit;

namespace Liturg.Tests.Ui;

/// <summary>
/// Testes de componentes Blazor (bUnit) para o player de narração em áudio (<c>AudioMiniPlayer</c>),
/// paywall de conversão com amostra gratuita (<c>AudioPaywallModal</c>) e integrações nas telas de
/// Liturgia Diária e Desafio Bíblico nos temas Pergaminho e Vigília (Fase 3 / ADR-0057).
/// </summary>
public sealed class AudioPlayerUiTests : BunitContext
{
  [Fact]
  public void AudioMiniPlayer_renderiza_controles_playlist_velocidade_e_salto_15s()
  {
    var toggled = false;
    var skippedDelta = 0.0;
    var nextClicked = false;
    var prevClicked = false;
    var rateClicked = false;
    var closed = false;

    var model = new AudioMiniPlayerModel(
      Title: "Evangelho (Lc 2,22-35)",
      Subtitle: "Oitava do Natal",
      CurrentTrackNumber: 2,
      TotalTracks: 4,
      IsPlaying: true,
      IsBuffering: false,
      PositionSeconds: 45,
      DurationSeconds: 180,
      PlaybackRate: 1.25,
      CanGoPrevious: true,
      CanGoNext: true,
      IsSampleMode: false);

    var cut = Render<AudioMiniPlayer>(p => p
      .Add(x => x.Model, model)
      .Add(x => x.OnTogglePlayPause, () => toggled = true)
      .Add(x => x.OnSkipRelative, d => skippedDelta = d)
      .Add(x => x.OnNext, () => nextClicked = true)
      .Add(x => x.OnPrevious, () => prevClicked = true)
      .Add(x => x.OnCycleRate, () => rateClicked = true)
      .Add(x => x.OnClose, () => closed = true));

    Assert.Equal("Evangelho (Lc 2,22-35)", cut.Find("[data-audio-track-title]").TextContent.Trim());
    Assert.Contains("2 DE 4", cut.Find("[data-audio-queue-label]").TextContent);
    Assert.Equal("1.25x", cut.Find("[data-audio-action='rate']").TextContent.Trim());
    Assert.Equal("0:45", cut.Find("[data-audio-position]").TextContent.Trim());
    Assert.Equal("3:00", cut.Find("[data-audio-duration]").TextContent.Trim());

    cut.Find("[data-audio-action='toggle-play']").Click();
    Assert.True(toggled);

    cut.Find("[data-audio-action='skip-back']").Click();
    Assert.Equal(-15, skippedDelta);

    cut.Find("[data-audio-action='skip-forward']").Click();
    Assert.Equal(15, skippedDelta);

    cut.Find("[data-audio-action='next']").Click();
    Assert.True(nextClicked);

    cut.Find("[data-audio-action='previous']").Click();
    Assert.True(prevClicked);

    cut.Find("[data-audio-action='rate']").Click();
    Assert.True(rateClicked);

    cut.Find("[data-audio-action='close']").Click();
    Assert.True(closed);
  }

  [Fact]
  public void AudioMiniPlayer_renderiza_em_Pergaminho_e_Vigilia_com_selo_de_amostra()
  {
    var sampleModel = new AudioMiniPlayerModel(
      Title: "Amostra LITURG",
      Subtitle: "Amostra gratuita (~15s)",
      CurrentTrackNumber: 1,
      TotalTracks: 1,
      IsPlaying: false,
      IsBuffering: false,
      PositionSeconds: 0,
      DurationSeconds: 15,
      PlaybackRate: 1.0,
      CanGoPrevious: false,
      CanGoNext: false,
      IsSampleMode: true);

    foreach (var appearance in new[] { LiturgAppearance.Pergaminho, LiturgAppearance.Vigilia })
    {
      var cut = Render<LiturgTheme>(p => p
        .Add(t => t.Appearance, appearance)
        .AddChildContent<AudioMiniPlayer>(mp => mp.Add(x => x.Model, sampleModel)));

      Assert.NotNull(cut.Find("[data-audio-sample-badge]"));
      Assert.Empty(cut.FindAll("[data-audio-action='next']"));
      var expectedClass = appearance == LiturgAppearance.Pergaminho
        ? "liturg-aparencia-pergaminho"
        : "liturg-aparencia-vigilia";
      Assert.Contains(expectedClass, cut.Markup);
    }
  }

  [Fact]
  public void AudioPaywallModal_exibe_cadeado_amostra_15s_e_cta_de_assinatura()
  {
    var sampleToggled = false;
    var subscribeClicked = false;
    var closed = false;

    var model = new AudioPaywallModalModel(
      IsOpen: true,
      ContextTitle: "Narração da Liturgia da Palavra",
      IsAuthenticated: true,
      IsLoadingSample: false,
      IsPlayingSample: false,
      SamplePositionSeconds: 0,
      SampleDurationSeconds: 15);

    var cut = Render<AudioPaywallModal>(p => p
      .Add(x => x.Model, model)
      .Add(x => x.OnToggleSample, () => sampleToggled = true)
      .Add(x => x.OnSubscribe, () => subscribeClicked = true)
      .Add(x => x.OnClose, () => closed = true));

    Assert.Contains("EXCLUSIVO PARA ASSINANTES", cut.Markup);
    Assert.Contains("Ouvir amostra (15s)", cut.Find("[data-audio-paywall-action='play-sample']").TextContent);
    Assert.Contains("Assinar para ouvir completo", cut.Find("[data-audio-paywall-action='subscribe']").TextContent);

    cut.Find("[data-audio-paywall-action='play-sample']").Click();
    Assert.True(sampleToggled);

    cut.Find("[data-audio-paywall-action='subscribe']").Click();
    Assert.True(subscribeClicked);

    cut.Find("[data-audio-paywall-action='dismiss']").Click();
    Assert.True(closed);
  }

  [Fact]
  public void LiturgyScreen_exibe_botao_bloqueado_para_gratuito_e_indicador_para_assinante()
  {
    var liturgyModel = new LiturgyScreenModel(
      DateKicker: "QUARTA-FEIRA • 30 DE DEZEMBRO",
      CelebrationTitle: "6º Dia na Oitava do Natal",
      Origin: ContentOriginKind.AoVivo,
      LiturgicalColor: LiturgicalColor.FromRaw("Branco"),
      Tabs:
      [
        new LiturgyTabModel("primeira", "1ª Leitura", true),
        new LiturgyTabModel("salmo", "Salmo", false),
        new LiturgyTabModel("evangelho", "Evangelho", false)
      ],
      Reading: new ReadingBlockModel("1ª LEITURA • 1Jo 2,12-17", "Leitura da Carta", "Texto da leitura."),
      Acclamation: new AcclamationModel("Palavra do Senhor.", "Graças a Deus."),
      Meditation: string.Empty,
      TodayRosaryMysteryTitle: "Mistérios Gloriosos",
      IsSelectedDateToday: true);

    var freeClicked = false;
    var freeCut = Render<LiturgyScreen>(p => p
      .Add(x => x.Model, liturgyModel)
      .Add(x => x.AudioAction, new LiturgyAudioActionModel(false, false, null, null, false))
      .Add(x => x.OnPlayLiturgyAudio, () => freeClicked = true));

    var freeBtn = freeCut.Find("[data-liturgy-audio-action='play-all']");
    Assert.Contains("Exclusivo Assinantes", freeBtn.TextContent);
    freeBtn.Click();
    Assert.True(freeClicked);

    string? selectedSection = null;
    var paidCut = Render<LiturgyScreen>(p => p
      .Add(x => x.Model, liturgyModel)
      .Add(x => x.AudioAction, new LiturgyAudioActionModel(true, false, null, "FirstReading", true))
      .Add(x => x.OnPlayLiturgyAudio, () => { })
      .Add(x => x.OnPlaySectionAudio, sec => selectedSection = sec));

    Assert.Contains("Pausar Liturgia da Palavra", paidCut.Find("[data-liturgy-audio-action='play-all']").TextContent);
    Assert.Equal("true", paidCut.Find("[data-tab-id='primeira']").GetAttribute("data-tab-narrating"));

    paidCut.Find("[data-liturgy-audio-action='play-section']").Click();
    Assert.Equal("FirstReading", selectedSection);
  }

  [Fact]
  public void BibleChallengeScreen_exibe_ouvir_dia_ouvir_capitulo_e_mensagem_de_primeira_geracao()
  {
    var dayClicked = false;
    (int CanonicalIndex, string ChapterTitle)? chapterClicked = null;

    var model = new BibleChallengeScreenModel(
      CompletedChapters: 3,
      TotalChapters: 1301,
      CompletionPercentage: 0.2,
      CurrentStreakDays: 1,
      PaceStatus: BiblePaceStatusKind.EmDia,
      PaceStatusLabel: "Em dia",
      TargetEndDateText: "30 de dezembro de 2027",
      Origin: ContentOriginKind.AoVivo,
      SelectedTab: BibleChallengeTabKind.Hoje,
      TodayDayNumber: 1,
      ViewingDayNumber: 1,
      ViewingDayTitle: "Dia 1 · Gn 1",
      ViewingDayDateText: "30 de dezembro de 2026",
      IsViewingDayCompleted: false,
      IsLoadingReading: false,
      IsBusyAction: false,
      Chapters:
      [
        new BibleDayChapterViewModel(
          CanonicalIndex: 1,
          BookOrder: 1,
          BookAbbreviation: "Gn",
          BookName: "Gênesis",
          ChapterNumber: 1,
          VerseCount: 1,
          TranslationName: "Ave Maria",
          IsCompleted: false,
          Verses: [new BibleVerseViewModel(1, "No princípio, Deus criou o céu e a terra.")])
      ],
      StandaloneChapter: null,
      ScheduleFilter: BibleScheduleFilterKind.Todos,
      IsLoadingSchedule: false,
      ScheduleDays: [],
      Testaments: [],
      Books: [],
      CycleHistory: [],
      RecalculateModal: new BibleRecalculateModalModel(false),
      IsRestartModalOpen: false,
      RestartStartDate: new DateOnly(2026, 12, 30));

    var cut = Render<BibleChallengeScreen>(p => p
      .Add(x => x.Model, model)
      .Add(x => x.AudioAction, new BibleAudioActionModel(true, false, null, null, false))
      .Add(x => x.OnPlayViewingDayAudio, () => dayClicked = true)
      .Add(x => x.OnPlayChapterAudio, payload => chapterClicked = payload));

    Assert.Contains("Ouvir leitura de hoje", cut.Find("[data-bible-audio-action='play-day']").TextContent);
    cut.Find("[data-bible-audio-action='play-day']").Click();
    Assert.True(dayClicked);

    cut.Find("[data-bible-audio-chapter='1']").Click();
    Assert.Equal((1, "Gênesis 1"), chapterClicked);

    var loadingCut = Render<BibleChallengeScreen>(p => p
      .Add(x => x.Model, model)
      .Add(x => x.AudioAction, new BibleAudioActionModel(true, true, "Preparando narração de Gênesis 1 pela primeira vez…", null, false))
      .Add(x => x.OnPlayViewingDayAudio, () => { }));

    Assert.Contains("Preparando narração de Gênesis 1 pela primeira vez", loadingCut.Find("[data-bible-audio-action='play-day']").TextContent);
  }

  [Fact]
  public void Mobile_offline_download_exibe_botoes_apenas_quando_SupportsOfflineDownload_ativo()
  {
    var liturgyModel = new LiturgyScreenModel(
      DateKicker: "QUARTA-FEIRA • 30 DE DEZEMBRO",
      CelebrationTitle: "6º Dia na Oitava do Natal",
      Origin: ContentOriginKind.AoVivo,
      LiturgicalColor: LiturgicalColor.FromRaw("Branco"),
      Tabs: [new LiturgyTabModel("primeira", "1ª Leitura", true)],
      Reading: new ReadingBlockModel("1ª LEITURA", "Leitura", "Texto."),
      Acclamation: null,
      Meditation: string.Empty,
      TodayRosaryMysteryTitle: "Mistérios Gloriosos",
      IsSelectedDateToday: true);

    // Web/PWA (SupportsOfflineDownload = false): não renderiza botão de download offline.
    var webCut = Render<LiturgyScreen>(p => p
      .Add(x => x.Model, liturgyModel)
      .Add(x => x.AudioAction, new LiturgyAudioActionModel(true, false, null, null, false, SupportsOfflineDownload: false))
      .Add(x => x.OnPlayLiturgyAudio, () => { })
      .Add(x => x.OnDownloadLiturgyAudio, () => { }));

    Assert.Empty(webCut.FindAll("[data-liturgy-audio-action='download-offline']"));

    // Mobile (SupportsOfflineDownload = true): renderiza e aciona callback de download offline.
    var downloadClicked = false;
    var mobileCut = Render<LiturgyScreen>(p => p
      .Add(x => x.Model, liturgyModel)
      .Add(x => x.AudioAction, new LiturgyAudioActionModel(true, false, null, null, false, SupportsOfflineDownload: true))
      .Add(x => x.OnPlayLiturgyAudio, () => { })
      .Add(x => x.OnDownloadLiturgyAudio, () => downloadClicked = true));

    var downloadBtn = mobileCut.Find("[data-liturgy-audio-action='download-offline']");
    Assert.Contains("Baixar para ouvir offline", downloadBtn.TextContent);
    downloadBtn.Click();
    Assert.True(downloadClicked);
  }

  [Fact]
  public void AccountScreen_exibe_secao_audios_offline_apenas_no_Mobile_com_espaco_e_limpeza()
  {
    // Web/PWA (OfflineAudio = null): não renderiza a seção de áudios offline.
    var webAccount = Render<AccountScreen>(p => p
      .Add(x => x.Model, new AccountScreenModel(IsAuthenticated: true, DisplayName: "Maria", Email: "maria@liturg.app")));
    Assert.Empty(webAccount.FindAll("[data-account-offline-audio]"));

    // Mobile (IsSupported = true): exibe espaço ocupado e dispara limpeza.
    var cleared = false;
    var mobileAccount = Render<AccountScreen>(p => p
      .Add(x => x.Model, new AccountScreenModel(
        IsAuthenticated: true,
        DisplayName: "Maria",
        Email: "maria@liturg.app",
        OfflineAudio: new AccountOfflineAudioModel(IsSupported: true, TrackCount: 4, FormattedSize: "14,2 MB")))
      .Add(x => x.OnClearOfflineAudio, () => cleared = true));

    Assert.Equal("14,2 MB", mobileAccount.Find("[data-offline-audio-size]").TextContent.Trim());
    Assert.Contains("4 faixas baixadas", mobileAccount.Find("[data-offline-audio-count]").TextContent);

    mobileAccount.Find("[data-account-action='clear-offline-audio']").Click();
    Assert.True(cleared);
  }
}
