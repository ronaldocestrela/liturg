# ADR-0016: Mobile com biblioteca compartilhada, SQLite e selo do cache ao vivo

## Status

Aceito

## Contexto

A Fase 7 concentra rotas, HTTP, mapeamento e fallback nos catálogos de Domain em `Liturg.Web.Client` (WASM). A Fase 8 exige o mesmo fluxo em MAUI Blazor Hybrid, com SQLite para preferências, progresso do terço e cache da liturgia já exibida, háptica e compartilhamento nativo (ADR-0015 deixava a persistência mobile para esta fase).

Duplicar a orquestração em `Liturg.Mobile` criaria duas fontes de verdade. SQLite nativo não pode entrar no assembly WASM do navegador.

## Decisão

- **`Liturg.Client.Shared`**: biblioteca Razor (`Microsoft.NET.Sdk.Razor`) com páginas, layout, `LiturgApiClient`, `LiturgContentService`, contratos JSON, mapeadores e abstrações de persistência. Referencia apenas `Liturg.UI.Razor`, `Liturg.SharedKernel` e os três projetos **Domain** (mesma fronteira de ADR-0015).
- **`Liturg.Client.Device`**: implementações SQLite com `Microsoft.Data.Sqlite` (sem EF). Referenciado por `Liturg.Mobile` e testes; **não** referenciado por `Liturg.Web.Client`.
- **`Liturg.Web.Client`**: host WASM, `localStorage`, compartilhamento via JS e cache de liturgia ao vivo em `LocalStorageLiturgyDayCache` (**substitui** a decisão de cache nulo; ver ADR-0020).
- **Ordem da liturgia** em `GetLiturgyAsync`: (1) HTTP ao `Liturg.ApiHost` (6s); sucesso grava cache com origem `AoVivo` e selo **CNBB • Atualizado**. (2) Falha de rede: se o cache tiver a data com origem ao vivo, reexibe com o mesmo selo. (3) Sem registro ao vivo: `FallbackLiturgyCatalog` com **Modo offline**. Primeira abertura sem rede usa só o catálogo. A página pode pintar o cache antes do HTTP (**ADR-0020**).
- **Identificador do app**: `app.liturg` (`ApplicationId`). Título visível **LITURG** (ADR-0001). Ícone e splash com fundo `#5A1422`.
- **TLS**: Release valida certificados normalmente. Bypass ou `ServerCertificateCustomValidationCallback` somente entre `#if DEBUG` e `#endif`. Em Debug, Android pode usar `http://10.0.2.2:5001`; iOS simulador, `http://127.0.0.1:5001`.
- **Háptica**: ao avançar conta no terço; padrão ligada; desligável nos ajustes; exposta via abstração de host — Web não declara suporte.

## Consequências

- `Liturg.slnx` inclui `Liturg.Client.Shared` e `Liturg.Client.Device`.
- `ClientUiBoundaryTests` e `TlsValidationGuardTests` passam a cobrir os novos projetos cliente.
- Critério 8.5: em modo avião, data **não** gravada abre com **Modo offline**; data já exibida da fonte ao vivo conserva **CNBB • Atualizado** no cache local.
- Publicação nas lojas permanece fora do roteiro inicial.