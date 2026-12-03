# Roteiro — desempenho do PWA

Este documento ordena as melhorias de carregamento do `Liturg.Web` / `Liturg.Web.Client`. A Fase 7 já entrega o PWA; o que falta é peso de mídia, casca em cache e liturgia ao vivo persistida no navegador.

Medição de partida (arquivos em `src/Client/Liturg.UI.Razor/wwwroot`):

| Arquivo | Tamanho | Pixels | Onde aparece |
| --- | --- | --- | --- |
| `herois/liturgia.jpg` | 1,0 MB | 1376×768 | banner da liturgia (~308 px de altura) |
| `herois/tercos.jpg` | 827 KB | 1376×768 | banner do hub de terços |
| `herois/oracoes.jpg` | 904 KB | 1376×768 | banner das orações |
| `marca/logo.jpg` | 619 KB | 1024×1024 | ícone do `manifest.webmanifest` e `/preview` |
| `fonts/cormorant_garamond.woff2` | ~38 KB | — | títulos |
| `fonts/plus_jakarta_sans.woff2` | ~27 KB | — | texto |

As três fotos somam cerca de 2,8 MB. No telefone o banner cabe em ~400 px de largura.

## Restrições já decididas

- **ADR-0014.** Páginas do app continuam em Interactive WebAssembly **sem prerender**. A primeira pintura não vem de HTML gerado pelo componente WASM. O ganho de primeira tela é um shell estático no host (`App.razor`), visível antes do runtime subir.
- **ADR-0015.** O service worker pré-cacheia a **casca** (HTML, CSS, fontes, ícones, script do Blazor). Resposta da API **não** é fonte ao vivo dentro do Cache Storage. A liturgia ao vivo já exibida fica no cliente, no mesmo contrato `ILiturgyDayCache` que o mobile usa com SQLite (`SqliteLiturgyDayCache`).
- **ADR-0011.** O documento gravado no cliente é o JSON já resolvido da liturgia do dia.

Mudar prerender ou passar a tratar resposta de API como cache do service worker exige ADR novo antes do código.

## Como executar

Cada fase é independente, salvo a dependência indicada na tabela. Critério de pronto é observável no navegador (aba Rede, Application → Cache Storage, e uma visita com a rede desligada). Não é obrigatório TDD para compressão de imagem; cache, navegação e service worker seguem o ciclo do `agents.md` quando houver regra testável.

## Mapa

| Fase | Nome | Depende de | Resultado visível |
| --- | --- | --- | --- |
| 1 | Imagens no tamanho da tela | — | Banner da home abaixo de 100 KB; ícone do PWA em PNG 192 e 512 |
| 2 | Casca no service worker | 1 | Segunda abertura usa cache; offline abre o shell |
| 3 | Liturgia ao vivo no `localStorage` | — | Volta ao mesmo dia sem esperar a API; aba não refaz o GET |
| 4 | Shell estático antes do WASM | 2 | HTML inicial já mostra marca e “Preparando a Liturgia do Dia…” |
| 5 | Pacote WASM menor | — | Publish sem dados de cultura extras |
| 6 | JSON da API mais leve na rede | — | Resposta da liturgia comprimida e reutilizável por algumas horas |
| 7 | Fontes | — | WOFF2 com preload da fonte de texto |

As fases 1, 3, 5, 6 e 7 podem andar em paralelo. A fase 4 fica melhor depois da 2, para o shell estático entrar no pré-cache.

---

## Fase 1 — Imagens no tamanho da tela

Objetivo: o banner deixa de ser o maior download da primeira tela.

### Fazer

- Exportar cada herói em WebP (e AVIF se o pipeline de estáticos aceitar os dois), lado maior ≤ 800 px, qualidade em torno de 70. Meta: **cada arquivo abaixo de 100 KB**. Manter o JPG só se algum alvo antigo exigir; o CSS/markup aponta para o formato leve.
- Trocar o `background-image` de `.hero-banner-liturgia`, `.hero-banner-tercos` e `.hero-banner-oracoes` em `src/Client/Liturg.UI.Razor/wwwroot/liturg.css` por imagem no componente (`HeroBanner.razor` ou o banner de cada screen). Assim só a tela aberta baixa o arquivo dela, com largura explícita para não deslocar o layout (`min-height` que já existe: 308 / 296 / 232).
- Gerar ícones PNG **192×192** e **512×512** a partir de `marca/logo.jpg`, mais uma versão `purpose: "maskable"` com margem de segurança. Atualizar `src/Client/Liturg.Web/wwwroot/manifest.webmanifest`. O logo de 619 KB sai do manifest.
- Em `/preview` (`Home.razor`), o `<img>` de 64×64 passa a usar o PNG de 192, não o JPEG de 1024.

### Pronto quando

- Na home, a aba Rede mostra um herói &lt; 100 KB e não baixa `tercos` nem `oracoes`.
- O manifest lista 192, 512 e maskable, todos PNG, nenhum acima de ~50 KB.
- Visual do banner (véu, recorte, cantos) permanece o de `liturg.css`.

---

## Fase 2 — Casca no service worker

Objetivo: cumprir o pré-cache da casca previsto no ADR-0015. O worker atual (`service-worker.js`) só guarda `manifest.webmanifest` e `register-service-worker.js`, navegação é só rede, e o `fetch` não grava a resposta.

Arquivo: `src/Client/Liturg.Web/wwwroot/service-worker.js`. Registro continua em `register-service-worker.js`, no `window.load`, para não competir com a primeira pintura.

### Fazer

- Subir a versão do cache (`liturg-shell-v3` ou superior) a cada publish que mude a casca. No `activate`, apagar caches com outro nome (isso já existe).
- Pré-cache no `install`: manifest, CSS de `Liturg.UI.Razor` e `app.css`, fontes, ícones da fase 1, `cookie-notice.js`, `liturgInterop.js` e o script do Blazor que o host emite. Com `MapStaticAssets`, usar as URLs com fingerprint que o HTML realmente pede — um pré-cache com o caminho sem hash não acerta o arquivo servido.
- Navegação (`mode === 'navigate'`): rede primeiro; se falhar, responder o HTML da casca já em cache (offline abre o app em vez de erro do navegador).
- Demais GET da mesma origem: stale-while-revalidate **gravando** `cache.put` depois do `fetch`. Não interceptar POST nem outro origin (analytics).
- Não colocar respostas de `/liturgia`, `/tercos` ou `/oracoes` neste cache. Isso continua no cliente (fase 3).

### Pronto quando

- Segunda visita, com cache quente, não baixa de novo CSS, fontes e ícones (servidos pelo Cache Storage ou pelo cache HTTP imutável do fingerprint).
- DevTools → Offline: abrir `/` mostra a casca, não a página de erro do navegador.
- Publicar uma versão nova troca o nome do cache e remove o anterior.

---

## Fase 3 — Liturgia ao vivo no navegador

Objetivo: o web deixa de usar `NullLiturgyDayCache` e para de pedir de novo o mesmo dia.

Hoje `Liturg.Web.Client/Program.cs` e `Liturg.Web/Program.cs` registram `NullLiturgyDayCache`. `LiturgContentService` já grava e lê `ILiturgyDayCache`; no web os dois métodos não fazem nada. Se a API passar de 6 s, a UI espera o timeout antes do `FallbackLiturgyCatalog`.

### Fazer

- Nova classe no `Liturg.Web.Client` (espelho de `SqliteLiturgyDayCache`): serializar `LiturgyDayJson` no `localStorage`, chave por `yyyy-MM-dd`, só origem ao vivo. Registrar no `Program.cs` do client no lugar do null. O host pode continuar com null: sem prerender, quem lê liturgia é o WASM.
- `LiturgyPageView`: guardar o `LiturgyLoadResult` do dia. `SelectTabAsync` só troca `_tabId` e remapeia a tela; não chama `GetLiturgyAsync` de novo.
- `NavigateDayAsync` / `GoTodayAsync`: uma carga só. Hoje `LoadAsync` corre e `NavigateTo` dispara `OnParametersSetAsync`, que carrega outra vez.
- Ordem na abertura de um dia já visto: pintar o cache na hora; em seguida atualizar pela API sem bloquear a primeira pintura. `refresh: true` (botão atualizar) continua indo à rede e substituindo o cache.

### Pronto quando

- Teste do store: gravar e ler o JSON do dia; outra data não vaza.
- Trocar aba da liturgia não gera segundo GET na rede.
- Com a API desligada, um dia já aberto reaparece sem esperar os 6 s. Dia nunca aberto cai no catálogo offline, como hoje.

---

## Fase 4 — Shell estático antes do WASM

Objetivo: a primeira resposta HTML já comunica o app, sem ligar prerender (ADR-0014).

As rotas (`LiturgyPage.razor` e as demais) seguem com `InteractiveWebAssemblyRenderMode(prerender: false)`. O vazio atual é o placeholder do componente interativo dentro de `App.razor`.

### Fazer

- Em `src/Client/Liturg.Web/Components/App.razor`, um bloco estático (marca, fundo `#FAF6EE`, frase “Preparando a Liturgia do Dia…”) que o componente WASM substitui ao montar. Não depende de `localStorage`, sessão nem catálogo Domain — o host não referencia Domain.
- Incluir esse shell no pré-cache da fase 2.
- `<link rel="preload">` da fonte de texto (fase 7) e do herói da liturgia (fase 1), só esses dois.

### Pronto quando

- Desabilitar o cache e limitar a rede: o HTML da primeira resposta já mostra a frase e o fundo, antes de `blazor.web.js` terminar.
- Conteúdo da liturgia (texto das leituras) continua vindo do WASM, online ou do cache da fase 3.

---

## Fase 5 — Pacote WASM menor

Objetivo: tirar dados de cultura que o app não usa. AOT fica de fora: aumenta o download e este app é limitado pela rede, não pela CPU.

### Fazer

- No `Liturg.Web.Client.csproj`, em publish: `<InvariantGlobalization>true</InvariantGlobalization>`.
- Confirmar no output do publish que o pacote de globalização ICU não vai junto.
- Smoke manual: data `yyyy-MM-dd`, rótulos em pt-BR que vêm de `LiturgicalDateText` (strings próprias, não do ICU) e ordenação da busca de orações.

### Pronto quando

- O tamanho publicado do framework WASM cai em relação ao publish atual (anotar os dois números no PR).
- Busca de orações e rótulos de data seguem iguais no navegador.

### Medição (Release, local)

- `_framework` **antes** (`InvariantGlobalization` desligado): **17 MB** (inclui `icudt_*.dat` e variantes `.br`/`.gz`).
- `_framework` **depois** (ADR-0021): **10 MB**, **0** arquivos `icudt*`.

---

## Fase 6 — JSON da API mais leve na rede

Objetivo: a liturgia do dia trafega comprimida e o navegador pode reutilizar a resposta por pouco tempo. Isso não substitui a fase 3: Cache-Control é transporte; a fonte offline do cliente continua o `localStorage`.

### Fazer

- Em `src/Host/Liturg.ApiHost/Program.cs`, `AddResponseCompression` com Brotli (e gzip) para JSON.
- No GET `liturgia/{data}`, `Cache-Control` curto (por exemplo `public, max-age=300`) quando a origem é ao vivo. `?atualizar=true` segue sem cache, para o botão atualizar.
- Não cachear rotas autenticadas de conta.

### Pronto quando

- A resposta da liturgia traz `content-encoding: br` e o header de cache só no GET sem `atualizar=true`.
- O botão atualizar ainda busca de novo na API.

### Medição (Development, local — ADR-0022)

- **Testes de integração:** `LiturgyTransportTests` e `AccountTransportTests` — **8** cenários verdes (compressão Brotli, `max-age=300` / `no-store`, conta sem cache).
- **`GET /liturgia/{data}`** com `Accept-Encoding: br`: `Content-Encoding: br`, `Cache-Control: public, max-age=300`.
- **`GET ...?atualizar=true`:** `Cache-Control: no-store` (sem `max-age`).
- **`POST /conta/cadastro`:** `Cache-Control: no-store`.
- **PWA** (`/liturgia`): carregamento normal pede `?atualizar=false`; o botão **Atualizar** dispara outro GET com `?atualizar=true` (URL distinta da resposta cacheável).

---

## Fase 7 — Fontes

Objetivo: menos bytes no primeiro texto, sem trocar a família.

### Fazer

- Converter `plus_jakarta_sans.ttf` e `cormorant_garamond.ttf` para WOFF2 (subset latino, pesos que `liturg.css` realmente usa: Jakarta 400–700, Cormorant nos títulos).
- Atualizar os `@font-face` em `liturg.css`. Manter `font-display: swap`.
- Preload só da Plus Jakarta no `App.razor` (fase 4). Cormorant carrega com o CSS dos títulos.

### Pronto quando

- As duas famílias continuam as da identidade visual.
- Soma dos WOFF2 menor que a soma atual dos TTF (~104 KB).

### Medição (ADR-0023)

- **TTF antes:** `plus_jakarta_sans.ttf` 29 468 B + `cormorant_garamond.ttf` 76 648 B = **106 116 B**.
- **WOFF2 depois:** Jakarta **27 348 B** + Cormorant **37 640 B** = **64 988 B** (~39% menor).
- **Testes:** `LiturgPwaFontAssetTests`, `ShellPrecacheTests`, `LiturgWebHostTests` (preload `font/woff2`, sem `.ttf` no HTML).
- **PWA:** preload só da Jakarta com URL fingerprint; Cormorant na primeira pintura de título; pré-cache inclui ambos os `.woff2` com hash.

---

## Fora deste roteiro

- `RunAOTCompilation` no WASM.
- Prerender das páginas de liturgia, terço e orações.
- Guardar resposta da API no Cache Storage do service worker como fonte ao vivo.
- Bootstrap do template MAUI (`Liturg.Mobile/wwwroot/lib/bootstrap`) — não entra no PWA.
