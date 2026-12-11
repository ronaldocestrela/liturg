# ADR-0039: Interface compartilhada do Assistente, navegação principal e transporte SSE nos clientes

## Status

Aceito

## Contexto

Com os módulos de backend `Liturg.Modules.Subscriptions` (ADR-0034) e `Liturg.Modules.Assistant` (ADRs 0032, 0033, 0035 e 0038) implementados e expostos via HTTP/SSE no `Liturg.ApiHost`, a Fase 4 entrega a experiência do **Assistente Bíblico e Catequético** nos clientes **Web/PWA (`Liturg.Web` / `Liturg.Web.Client`)** e **.NET MAUI Blazor Hybrid (`Liturg.Mobile`)**.

Três restrições técnicas e de produto exigem decisão arquitetural explícita:

1. **Acesso na navegação principal:** o aplicativo possuía quatro destinos na barra inferior e no trilho lateral (`Liturgia`, `Terços`, `Orações` e `Conta`). O Assistente precisa ser acessível diretamente a partir do shell principal sem comprometer a sobriedade visual nem a ergonomia abaixo de `600px`.
2. **Conflito de timeout HTTP entre Liturgia offline-first e streaming SSE:** os hosts clientes configuram o `HttpClient` padrão com `Timeout = TimeSpan.FromSeconds(6)` para acionar rapidamente o fallback do catálogo local embutido da Liturgia quando a API externa demora ou falha. Já o endpoint SSE `POST /api/v1/assistant/sessions/{id}/messages/stream` transmite tokens incrementalmente por dezenas de segundos; reutilizar o mesmo `HttpClient` de 6 segundos interromperia respostas legítimas no meio da geração.
3. **Diferenças de plataforma em compras e streaming:** no Blazor WebAssembly é necessário habilitar `SetBrowserResponseStreamingEnabled(true)` em cada requisição SSE para evitar buffering integral pelo navegador (ADR-0035), além de redirecionar para checkout web e sincronizar o recibo no retorno; no `.NET MAUI` (Android/iOS) o fluxo de compra precisa permanecer atrás de uma abstração compatível com Google Play Billing e StoreKit sem acoplar a biblioteca compartilhada a SDKs nativos.

## Decisão

1. **Quinto destino `Assistente` na navegação principal (`/assistente`):**
   - O enum `NavigationDestination` e o componente `LiturgNavigation` passam a expor cinco destinos em ordem: `Liturgia` (`/liturgia`), `Terços` (`/tercos`), `Orações` (`/oracoes`), `Assistente` (`/assistente`) e `Conta` (`/conta`).
   - A rota `/assistente` é registrada como interna (`noindex, nofollow`) em `PageMetadataResolver` e preserva a navegação principal visível em `AppShellNavigation`.
2. **`HttpClient` dedicado para streaming SSE (`AssistantStreamHttpClient`):**
   - Os clientes mantêm intacto o `HttpClient` padrão de 6 segundos para Liturgia, Terços, Orações e Conta.
   - As chamadas de streaming do Assistente utilizam um wrapper tipado `AssistantStreamHttpClient` com `Timeout = Timeout.InfiniteTimeSpan`, controlado cooperativamente por `CancellationToken` (incluindo cancelamento pelo botão *Parar* na UI).
   - A habilitação de streaming no navegador é isolada pela interface `IAssistantStreamRequestConfigurator`: `Liturg.Web.Client` aplica `SetBrowserResponseStreamingEnabled(true)` e `Liturg.Mobile` / testes utilizam implementação no-op.
3. **Abstração de compra por plataforma (`ISubscriptionPurchaseClient`):**
   - `Liturg.Client.Shared` define `ISubscriptionPurchaseClient` retornando `Result<SubscriptionPurchaseOutcome>` (redirecionamento externo, recibo para validação ou falha previsível).
   - `Liturg.Web.Client` implementa `WebSubscriptionPurchaseClient` usando `Subscriptions:WebCheckoutUrl` (ex.: Stripe Payment Link) e sincroniza automaticamente `session_id` no retorno (`/assistente?checkout=sucesso&session_id=...`) via `POST /assinaturas/recibos/verificar`.
   - `Liturg.Mobile` implementa `MauiSubscriptionPurchaseClient` identificando o provedor nativo (`google-play` no Android / `apple-app-store` no iOS) atrás de uma ponte extensível (`INativeStoreBillingBridge`), enviando recibos obtidos ao mesmo endpoint de verificação do servidor.
4. **Separação estrita de apresentação, estado e modo offline:**
   - `Liturg.UI.Razor` hospeda exclusivamente componentes puros (`AssistantScreen`, `AssistantPaywall`, `AssistantMessageBubble`, `AssistantCitationList`, `AssistantSessionDrawer`) estilizados com os tokens *Pergaminho* e *Vigília*.
   - `SubscriptionStateService` e `AssistantChatService` em `Liturg.Client.Shared` tratam toda falha de rede, `401`, `403` e `429` via `Result<T>`; qualquer `403 Forbidden` do backend reverte imediatamente a UI para o paywall (ADR-0034), e a ausência de rede exibe aviso informativo claro sem afetar o funcionamento offline de Liturgia, Terços e Orações.

## Consequências

- **Zero regressão no offline-first:** o timeout curto de 6 segundos continua protegendo a Liturgia Diária, enquanto o streaming SSE flui sem interrupções artificiais.
- **Reuso total entre Web e MAUI:** tanto o parser SSE (`System.Net.ServerSentEvents.SseParser`) quanto toda a interface do Assistente são compartilhados sem duplicação entre `Liturg.Web.Client` e `Liturg.Mobile`.
- **Evolução segura dos gateways de pagamento:** conectar um endpoint de criação de sessão Stripe ou bindings nativos de Google Play Billing / StoreKit exige alterar apenas as implementações de `ISubscriptionPurchaseClient` / `INativeStoreBillingBridge`, sem tocar na UI ou nos serviços compartilhados.
- **Manutenção dos testes de navegação:** testes que verificavam 4 destinos fixos em `LiturgNavigation` passam a validar os 5 destinos oficiais.
