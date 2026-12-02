# ADR-0014: Host Liturg.Web e cliente Liturg.Web.Client (WebAssembly)

## Status

Aceito

## Contexto

A Fase 7 exige PWA com liturgia, terços e orações no navegador, inclusive sem rede (service worker e catálogo embutido no cliente). O `Liturg.Web` atual (Fase 6) usa apenas `AddRazorComponents` sem interatividade no navegador: não há `HttpClient`, rotas de produto nem execução da UI no cliente. Blazor Server com circuito SignalR não atende o modo offline, porque a perda de rede encerra o circuito e impede o terço.

O `agents.md` lista `Liturg.Web` como cliente Blazor Web/PWA, sem um segundo projeto explícito na árvore de pastas.

## Decisão

- **`Liturg.Web`** permanece o **host ASP.NET Core** que entrega HTML, arquivos estáticos, manifesto PWA e service worker. Não referencia Domain dos módulos.
- **`Liturg.Web.Client`** (`src/Client/Liturg.Web.Client`, `Microsoft.NET.Sdk.BlazorWebAssembly`) concentra rotas, `HttpClient` para o `Liturg.ApiHost`, mapeamento para modelos da UI, fallback offline e persistência em `localStorage`.
- Renderização: **Interactive WebAssembly** para as páginas do app, **sem prerender** no conteúdo que depende de WASM (evita mismatch e garante que a lógica offline rode no navegador).
- A rota **`/preview`** no host preserva a amostra estática da Fase 6; **`/`** passa a ser o app real servido pelo client WASM.
- O diagrama obrigatório em `agents.md` inclui `Liturg.Web.Client` sob `Client/`.

## Consequências

- `Liturg.slnx` ganha o projeto `Liturg.Web.Client`; o host referencia o client como assembly adicional do WASM.
- CORS e portas do `Liturg.ApiHost` continuam alinhados à ADR-0012 (`localhost:5148` / `7066` para o Web).
- Fase 8 (MAUI) reutiliza `Liturg.UI.Razor`; o client Web não antecipa SQLite nem háptica.