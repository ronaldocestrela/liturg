# ADR-0024: Meta tags de SEO e compartilhamento social no SSR sem prerender WASM

## Status

Aceito

## Contexto

As rotas do aplicativo Web/PWA (`Liturg.Web.Client`) usam `InteractiveWebAssemblyRenderMode(prerender: false)` conforme a [ADR-0014](0014-web-pwa-host-e-client-wasm.md), garantindo casca estática instantânea (`#liturg-boot`) e execução offline-first no navegador.

Por consequência, componentes `<PageTitle>` e `<HeadContent>` declarados dentro das páginas WASM não são emitidos na primeira resposta HTML do servidor. Crawlers sociais (WhatsApp, Telegram, Facebook, X/Twitter, LinkedIn, iMessage) e indexadores que não executam WebAssembly recebiam um `<head>` sem `<title>`, `description`, `canonical`, Open Graph ou Twitter Cards.

Além disso, o host `Liturg.Web` não deve referenciar diretamente projetos `Domain` nem depender de chamadas HTTP externas para montar o HTML inicial, sob risco de aumentar a latência do primeiro byte (TTFB) ou quebrar o boot offline.

## Decisão

1. **Resolução centralizada em `Liturg.Client.Shared`:** `PageMetadataResolver` e `SitemapBuilder` residem em `Liturg.Client.Shared` (que já referencia os domínios offline por ADR-0015), mantendo `Liturg.Web.csproj` sem referências diretas aos projetos `Domain`.
2. **Emissão SSR em `App.razor`:** O componente raiz `App.razor` lê `HttpContext.Request.Path` e a query string `conjunto`, resolve `PageMetadata` de forma síncrona e determinística a partir dos catálogos locais (`PrayerCatalog`, `RosaryDefinitions`, `LiturgicalDateText`), e renderiza `<title>`, `description`, `robots`, `canonical`, Open Graph (`og:*`), Twitter Cards (`twitter:*`), tags PWA/mobile e JSON-LD (`WebApplication` ou `Article`) já no primeiro HTML.
3. **URL absoluta configurável:** O host lê `Site:PublicUrl` (injetado via `Site__PublicUrl: ${WEB_PUBLIC_URL}` no `docker-compose.prod.yml`), com fallback seguro para `Scheme://Host` do `HttpContext` (com `ForwardedHeaders`).
4. **Sincronização SPA:** Na navegação client-side no WASM, `AppShell.razor` invoca `window.liturgMeta.update(title, description, canonical)` (em `liturgInterop.js`) para manter `document.title`, `meta[name="description"]` e `link[rel="canonical"]` sincronizados sem afetar o cliente `.NET MAUI`.
5. **Capa social dedicada e indexação:** `og-cover.jpg` (JPEG) é servido na raiz sem entrar no pré-cache do service worker (`ShellPrecache.cs`), acompanhado por `robots.txt` (bloqueando `/preview`, `/Error` e `/not-found`) e `/sitemap.xml` dinâmico.

## Consequências

- Todos os crawlers sociais e mecanismos de busca recebem metadados completos e específicos por rota no primeiro byte HTML, sem alterar `prerender: false` nem o boot offline.
- Páginas internas e de erro (`/preview`, `/not-found`, `/Error`) emitem `robots: noindex, nofollow` e título único sem duplicação.
- O peso do pré-cache PWA não aumenta, pois `og-cover.jpg` fica fora de `ShellPrecache.cs`.
- Cobertura garantida por testes unitários (`PageMetadataResolverTests`) e testes de contrato HTTP (`LiturgWebHostTests`).
