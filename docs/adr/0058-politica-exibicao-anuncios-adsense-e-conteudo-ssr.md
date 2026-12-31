# ADR-0058: Política de Exibição de Anúncios Google AdSense (10502938) e Conteúdo SSR Semântico

## Status

Aceito

## Contexto

O host Web (`Liturg.Web`) injetava anteriormente o script global do Google AdSense (`adsbygoogle.js` — Auto Ads) diretamente no `<head>` em todas as rotas após consentimento de cookies. Somado ao `InteractiveWebAssemblyRenderMode(prerender: false)` adotado na [ADR-0014](0014-web-pwa-host-e-client-wasm.md) e [ADR-0024](0024-meta-tags-seo-ssr-sem-prerender.md), isso gerava dois riscos críticos frente à **Política Google Publisher 10502938** (*Google-served ads on screens without publisher-content*):

1. Crawlers que analisam o primeiro HTML recebiam apenas o indicador de boot (`#liturg-boot`) sem conteúdo editorial visível.
2. O script global do AdSense podia carregar em rotas sem conteúdo editorial (`/conta`, `/Error`, `/not-found`, `/preview`), durante carregamentos assíncronos ou em modo offline.

Além disso, a arquitetura do LITURG exige isolamento estrito entre Web (Google AdSense) e Mobile `.NET MAUI` (AdMob nativo futuro, nunca AdSense em `BlazorWebView`), respeito integral à supressão para assinantes pagos ([ADR-0040](0040-guardrails-observabilidade-custos-e-rollout-assistente.md)) e separação visual pura de `Liturg.UI.Razor` ([ADR-0013](0013-biblioteca-visual-sem-modulos.md)).

## Decisão

1. **Migração de Auto Ads global para slots explícitos (`IAdService` + `AdSlot`):**
   - Criado o contrato `IAdService`, `AdSenseOptions`, `AdSlotKeys`, `AdRoutePolicy` e `AdEligibilityEvaluator` em `Liturg.Client.Shared`.
   - `Liturg.UI.Razor/Components/AdSlotFrame.razor` encapsula exclusivamente a marcação visual e acessibilidade (rótulo `"Publicidade"`, borda via tokens `--liturg-border`, margem vertical `>= 24px`, sem `position: fixed`).
   - `Liturg.Client.Shared/Components/AdSlot.razor` só renderiza o slot quando **todas** as condições são satisfeitas: `IsWebHost`, consentimento LGPD (`liturg.cookieConsent === "analytics"`), `!IsPremiumUser`, `IsOnline` (navegador e página), `IsContentLoaded`, `HasContent`, rota permitida em `AdRoutePolicy` e `PublisherId`/`SlotId` configurados. Caso contrário, não emite HTML nem espaço reservado.
   - O script `adsbygoogle.js` deixa de ser injetado globalmente no `<head>` e em `cookie-notice.js`, passando a ser carregado sob demanda via `window.liturgAds.requestSlot(publisherId, slotElementId)`.

2. **Matriz de rotas permitidas (fail-closed):**
   - Permitidas: `/`, `/liturgia`, `/liturgia/{Date}`, `/oracoes`, `/oracoes/{Id}`, `/tercos`, `/biblia`.
   - Bloqueadas: `/tercos/{Tipo}` (player interativo com botões de 56 dp), `/assistente`, `/conta`, `/Error`, `/not-found`, `/preview`, `/privacidade`, `/termos`, `/sobre`, `/contato` e rotas desconhecidas.

3. **Isolamento Mobile e `app-ads.txt`:**
   - `Liturg.Mobile` e `Liturg.Web` (SSR) registram `NullAdService` (`IsWebHost = false`, `CanShowWebAds = false`), garantindo que `BlazorWebView` nunca carregue AdSense.
   - Publicado `Liturg.Web/wwwroot/app-ads.txt` em complemento ao `ads.txt`.

4. **Conteúdo SSR semântico complementar à ADR-0024:**
   - Criado `SsrContentFallbackResolver` em `Liturg.Client.Shared` usando exclusivamente catálogos locais embutidos (`PrayerCatalog`, `RosaryDefinitions`), sem chamadas HTTP externas.
   - `App.razor` renderiza `#liturg-ssr-shell` com conteúdo editorial real e links institucionais no primeiro HTML para rotas públicas, ocultado automaticamente via CSS quando `.app-shell` ou `.liturg-host-page` é montado.

5. **Páginas institucionais completas:**
   - Adicionadas as rotas `/sobre` e `/contato` em SSR (`Liturg.Web`) e Shared (`Liturg.Client.Shared`), incluídas em `PageMetadataResolver` e `SitemapBuilder`, além de rodapé institucional discreto na Web em `AppShell.razor`.

## Consequências

- Conformidade estrutural e testável (xUnit, bUnit e testes HTTP de integração) com a Política 10502938 e LGPD.
- Zero impacto no TTFB e no funcionamento offline-first do PWA.
- Slots permanecem inativos (fail-closed) até que os `data-ad-slot` reais sejam preenchidos via configuração/variáveis de ambiente (`AdSense__Slots__*`).
