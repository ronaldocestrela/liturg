# LITURG

Aplicativo católico de **liturgia diária**, **terços guiados** e **orações tradicionais**, em .NET 10. A leitura básica funciona sem login; conta e sincronização estão entregues na Fase 9.

**Fontes de verdade**

- [agents.md](agents.md) — arquitetura, regras de engenharia e identidade visual
- [initial_roadmap.md](initial_roadmap.md) — fases de implementação
- [first_version/](first_version/) — protótipo Android (referência de comportamento e conteúdo; fora da solution)

## Stack

| Camada | Tecnologia |
| --- | --- |
| Backend | Monólito modular (Liturgy, Rosary, Prayers, **Account**), Minimal APIs, C# / .NET 10 (`Liturg.slnx`) |
| Host | `Liturg.ApiHost` — OpenAPI nativo, **Scalar**, rate limit, CORS, health |
| Frontend | `Liturg.UI.Razor`, `Liturg.Client.Shared`, host `Liturg.Web` + WASM `Liturg.Web.Client`, MAUI `Liturg.Mobile` + SQLite (`Liturg.Client.Device`) |
| Persistência | SQL Server + EF Core, schemas `liturgy`, `rosary`, `prayers`, `account` |
| Testes | xUnit (unit, integração com Testcontainers), bUnit (biblioteca `Liturg.UI.Razor`) |

Clientes falam com o backend **somente por HTTP**; projetos de UI não referenciam Infrastructure nem EF Core.

## Estrutura da solution

```text
src/
  BuildingBlocks/Liturg.SharedKernel/
  Modules/{Liturgy,Rosary,Prayers,Account}/   # Domain, Application, Infrastructure, Api
  Host/Liturg.ApiHost/
  Client/{Liturg.UI.Razor, Liturg.Client.Shared, Liturg.Client.Device, Liturg.Web, Liturg.Web.Client, Liturg.Mobile}/
tests/
  Unit/, Integration/, Ui/
docs/adr/
```

## Progresso do roteiro

| Fase | Nome | Status |
| --- | --- | --- |
| 0 | Fundação da solution | **Concluída** |
| 1 | SharedKernel | **Concluída** |
| 2 | Módulo Liturgy | **Concluída** |
| 3 | Módulo Rosary | **Concluída** |
| 4 | Módulo Prayers | **Concluída** |
| 5 | ApiHost (Scalar, rate limit, SQL) | **Concluída** |
| 6 | Biblioteca visual (`Liturg.UI.Razor`) | **Concluída** |
| 7 | Web/PWA (`Liturg.Web` + `Liturg.Web.Client`) | **Concluída** |
| 8 | Mobile MAUI (`Liturg.Mobile`) | **Concluída** |
| 9 | Conta e sincronização | **Concluída** |

As fases 0–9 foram entregues em TDD, com `Result<T>` para falhas previsíveis e ADRs antes das decisões relevantes.

---

## Fase 0 — Fundação (feito)

- Solution `Liturg.slnx` com módulos **Liturgy**, **Rosary** e **Prayers** (quatro projetos cada), host, clientes e projetos de teste.
- Grafo de referências conforme `agents.md` (Api não referencia Infrastructure de outros módulos; host compõe tudo).
- `Directory.Build.props` / `Directory.Build.targets` (nullable, avisos como erro em `src`, XML em contratos públicos).
- Teste de arquitetura `ClientUiBoundaryTests` impede UI de puxar Infrastructure / EF Core.
- ADRs 0001–0005 (nome **LITURG**, monólito modular, fallback de liturgia, catálogos versionados, clientes só HTTP).

## Fase 1 — SharedKernel (feito)

Em `Liturg.SharedKernel`:

- `Result`, `Result<T>`, `Error`, `ErrorType` e `ErrorHttpStatus` (mapa HTTP padronizado; ver ADR-0006).
- `IClock`, `LiturgicalDateText` (rótulos em pt-BR), `LiturgicalColor.FromRaw`, `ReadingScale`.
- Testes unitários para resultado, cores, datas, escalas e mapa HTTP.

## Fase 2 — Módulo Liturgy (feito)

### Domínio

- Agregado `DailyLiturgy`, origem `AoVivo` / `CatalogoOffline`.
- `ApproximateLiturgicalSeason` (rótulo do fallback; não é calendário oficial CNBB — ADR-0007).
- `FallbackLiturgyCatalog` — sete modelos semanais portados do protótipo Kotlin (`first_version`).
- `LiturgySections` (abas: 2ª leitura só quando existe).
- `ILiturgyRepository`.

### Aplicação e infraestrutura

- Caso de uso `GetLiturgyByDate`: cache da liturgia já resolvida, API pública com timeout 6s, fallback automático (ADR-0003, 0008, 0011).
- `LiturgyApiClient` → `https://liturgia.up.railway.app/v2/?dia&mes&ano`.
- Catálogo embutido; no host o cache persiste em `liturgy.DayCache` (JSON).

### API

```http
GET /liturgia/{data}?atualizar=false
```

- `data` obrigatória em `yyyy-MM-dd`.
- `atualizar=true` ignora o cache.
- Sucesso **200** com campo `origin` (`AoVivo` ou `CatalogoOffline`); falha de rede ou corpo incompleto **não** vira 5xx — devolve o catálogo.
- Parâmetros inválidos → `ProblemDetails` 400.

ADRs: [0007](docs/adr/0007-tempo-liturgico-aproximado-fallback.md), [0008](docs/adr/0008-modulo-liturgy-catalogo-portas-cache.md).

## Fase 3 — Módulo Rosary (feito)

### Domínio

- Três terços: Santo Terço, Divina Misericórdia, São José; quatro conjuntos de mistérios marianos.
- `MysterySetForDate` — Gozosos seg/sáb, Dolorosos ter/sex, Gloriosos qua/dom, Luminosos qui.
- `RosaryScript` — roteiros portados do protótipo (73 / 60 / 63 passos), textos e mistérios em records C# (ADR-0009).
- `RosaryProgress` — avanço, conclusão e índice inválido com `Result` (sem endpoint; persistência nas fases 7–8).
- `IRosaryCatalog` e `EmbeddedRosaryCatalog`.

### API

```http
GET /tercos/misterios/{data}
GET /tercos/{tipo}/roteiro?data=yyyy-MM-dd&conjunto=GOZOSOS
```

- `tipo`: `SANTO_TERCO`, `DIVINA_MISERICORDIA`, `SAO_JOSE`.
- `conjunto` opcional (`GOZOSOS`, `DOLOROSOS`, `GLORIOSOS`, `LUMINOSOS`); sem ele, `data` é obrigatória no Santo Terço.
- Misericórdia e São José rejeitam `conjunto` com **400**.

ADR: [0009](docs/adr/0009-modulo-rosary-catalogo-e-roteiro.md).

## Fase 4 — Módulo Prayers (feito)

### Domínio

- Cinco categorias: Essenciais, Marianas, Eucarísticas, Manhã e Noite, Santos.
- `PrayerCatalog` — 16 orações portadas de `PrayersCatalog.kt` (ids como `pai_nosso`, `salve_rainha`, …).
- `IPrayerRepository` e `EmbeddedPrayerRepository`; textos compartilhados com o terço em `PrayerCatalogTexts` (módulo não referencia Rosary).

### Aplicação e API

- `ListPrayers` — lista com `categoria` e `busca` opcionais (case-insensitive em título, subtítulo e texto).
- `GetPrayerById` — id desconhecido → `prayers.not_found` e **404**.

```http
GET /oracoes?categoria=MARIANAS&busca=Salve
GET /oracoes/{id}
```

ADR: [0010](docs/adr/0010-modulo-prayers-catalogo.md).

## Fase 5 — Host, documentação e persistência (feito)

O `Liturg.ApiHost` compõe os três módulos na mesma origem.

| Recurso | Detalhe |
| --- | --- |
| **OpenAPI + Scalar** | Documento único; interface Scalar (sem Swagger UI) |
| **Health** | `GET /health` — disponibilidade do processo (não consulta o SQL) |
| **CORS** | Política `LiturgWeb`; em Development: `http://localhost:5148` e `https://localhost:7066` (`Liturg.Web`) |
| **Rate limit** | Política `anonimo`: 60 req/min por IP (configurável); excesso → **429** com `ProblemDetails` |
| **SQL Server** | Tabela `liturgy.DayCache`; schemas `rosary` e `prayers` reservados (sem catálogo duplicado no banco) |
| **Migrações** | Aplicadas na subida do host |

ADRs: [0011](docs/adr/0011-persistencia-inicial-cache-liturgia.md), [0012](docs/adr/0012-contrato-operacional-apihost.md).

## Fase 6 — Biblioteca visual (feito)

`Liturg.UI.Razor` reproduz a identidade de `agents.md` e do protótipo (`IDENTIDADE_VISUAL.md`), **sem chamar a API**. Referencia apenas `Liturg.SharedKernel` (`ReadingScale`, `LiturgicalColor`); modelos de tela são próprios da UI (ADR-0013).

| Área | Detalhe |
| --- | --- |
| **Temas** | Pergaminho, Vigília e Sistema (`LiturgTheme`); escalas 0,92 / 1,0 / 1,15 / 1,3 |
| **Tipografia e ativos** | Cormorant Garamond e Plus Jakarta Sans; logo e três heróis copiados de `first_version/` |
| **Componentes** | Divisor sagrado, selo litúrgico, origem (CNBB / offline), cartão de leitura, aclamação, chips, busca, estado vazio, ajustes, arco de contas, navegação (barra &lt; 600px, trilho ≥ 600px) |
| **Telas (amostras)** | Liturgia, hub de terços, player e lista de orações com dados fictícios em `UiSampleData` |
| **Pré-visualização** | `Liturg.Web` em `/preview` empilha as telas com dados fictícios (Fase 6) |
| **Testes bUnit** | Tema, escala, selos exclusivos, arco, navegação, lista vazia e hex proibidos em `liturg.css` |

ADR: [0013](docs/adr/0013-biblioteca-visual-sem-modulos.md).

### Ver a biblioteca no navegador

```bash
dotnet run --project src/Client/Liturg.Web/Liturg.Web.csproj
```

Abra `http://localhost:5148/preview` (ou a porta exibida no terminal). A página usa só dados fictícios; não há chamadas ao `Liturg.ApiHost`.

---

## Fase 7 — Web e PWA (feito)

Host [`Liturg.Web`](src/Client/Liturg.Web/Liturg.Web.csproj) + cliente WASM [`Liturg.Web.Client`](src/Client/Liturg.Web.Client/Liturg.Web.Client.csproj) (ADR-0014). Catálogo offline no client via Domain dos três módulos, sem Infrastructure (ADR-0015).

| Área | Detalhe |
| --- | --- |
| **Rotas** | `/` e `/liturgia` (hoje), `/liturgia/{yyyy-MM-dd}`, `/tercos`, `/tercos/{tipo}`, `/oracoes`, `/oracoes/{id}`, `/preview` (amostra Fase 6) |
| **API** | Somente HTTP para `Liturg.ApiHost`; `Api:BaseUrl` em `Liturg.Web.Client/wwwroot/appsettings.json` (padrão `http://localhost:5001`); timeout **6s** |
| **Offline** | Falha de rede → `FallbackLiturgyCatalog`, `RosaryScript`, `PrayerCatalog`; selo **Modo offline** |
| **Terço** | Progresso em `localStorage`; regras `RosaryProgress` do domínio |
| **Ajustes** | Tema e escala em `localStorage` |
| **PWA** | `manifest.webmanifest`, `service-worker.js` (casca; não cacheia JSON da API como fonte ao vivo) |
| **Compartilhar** | Assinatura `— Compartilhado via LITURG` (ADR-0001) |

### Usar o app no navegador

1. Suba o API host (SQL Server) e o Web:

```bash
dotnet run --project src/Host/Liturg.ApiHost/Liturg.ApiHost.csproj
dotnet run --project src/Client/Liturg.Web/Liturg.Web.csproj
```

2. Abra `http://localhost:5148/` — liturgia de hoje, terços e orações.

3. **Modo offline:** pare o `Liturg.ApiHost` e recarregue a página; a liturgia do dia abre pelo catálogo embutido com selo offline.

## Fase 8 — Mobile MAUI (feito)

[`Liturg.Mobile`](src/Client/Liturg.Mobile/Liturg.Mobile.csproj) em .NET MAUI Blazor Hybrid, compartilhando telas com o Web via [`Liturg.Client.Shared`](src/Client/Liturg.Client.Shared/Liturg.Client.Shared.csproj) (ADR-0016). Persistência local em [`Liturg.Client.Device`](src/Client/Liturg.Client.Device/Liturg.Client.Device.csproj) (`Microsoft.Data.Sqlite`, sem EF).

| Área | Detalhe |
| --- | --- |
| **Rotas** | Mesmas do Web: liturgia, terços, orações (`SharedAssemblyMarker`) |
| **SQLite** | `FileSystem.AppDataDirectory/liturg.db` — preferências (tema, escala, háptica), progresso do terço, cache da liturgia **ao vivo** por data |
| **Liturgia offline** | Sem API: catálogo embutido → **Modo offline**; se a data já foi exibida ao vivo, o cache mantém **CNBB • Atualizado** |
| **Web** | `NullLiturgyDayCache` — sem persistência de liturgia no navegador |
| **Háptica** | Pulso ao avançar no terço (padrão ligada; desligável nos ajustes) |
| **Compartilhar** | Folha nativa com assinatura `— Compartilhado via LITURG` |
| **Identificador** | `app.liturg`, título **LITURG** |
| **Debug** | Android: API em `http://10.0.2.2:5001`; iOS simulador: `http://127.0.0.1:5001`; bypass TLS só em `#if DEBUG` |
| **Release** | Validação TLS normal; sem HTTP local embutido |

### Desenvolvimento Android

Pré-requisitos: workload MAUI/Android (e SDK apontados em `Directory.Build.props` se necessário).

1. Suba o `Liturg.ApiHost` (porta `5001`).
2. Emulador ou aparelho:

```bash
dotnet build src/Client/Liturg.Mobile/Liturg.Mobile.csproj -f net10.0-android
dotnet build -t:Run -f net10.0-android src/Client/Liturg.Mobile/Liturg.Mobile.csproj
```

**Emulador:** confirme liturgia online, modo avião (catalogo ou cache ao vivo conforme a data), progresso do terço após fechar o app, e que o binário **Release** não contém bypass de certificado. Este ambiente não executou o app no emulador na entrega automatizada.

## Fase 9 — Conta e sincronização (feito)

Módulo **Account** (`src/Modules/Account/`) com schema SQL `account` (ADR-0017). Identidade própria (e-mail, senha, nome) e entrada social Google, Microsoft e Apple no mesmo usuário, com JWT de acesso e refresh emitidos pelo host (ADR-0018). Leitura pública permanece anônima.

| Área | Detalhe |
| --- | --- |
| **Auth** | `POST /conta/cadastro`, `/conta/entrar`, `/conta/atualizar-token`, `/conta/entrar/{provedor}` (`google`, `microsoft`, `apple`); rate limit `credencial` (10/min por IP) |
| **Sessão** | `POST /conta/sair`, `/conta/senha`; rotas autenticadas com policy `autenticado` (60/min por usuário) |
| **Sincronização** | Favoritos, tema e escala, progresso por tipo/conjunto de terço, log append-only de conclusões; versão em cada `PUT`; conflito → **422** com extensões `servidor` e `cliente` (ADR-0019) |
| **Local** | Sem sessão: liturgia, terço e orações como nas fases 7–8; háptica só no aparelho |
| **Clientes** | `AccountSessionService`, `AccountSyncService`, favoritos em `localStorage` (Web) ou SQLite (Mobile); painel de conta e resolução de conflito nos ajustes |

### Exemplos de conta

```bash
curl -s -X POST "http://localhost:5001/conta/cadastro" \
  -H "Content-Type: application/json" \
  -d '{"email":"devota@exemplo.org","password":"senha1234","displayName":"Devota"}' | jq .
```

```bash
TOKEN=$(curl -s -X POST "http://localhost:5001/conta/entrar" \
  -H "Content-Type: application/json" \
  -d '{"email":"devota@exemplo.org","password":"senha1234"}' | jq -r .accessToken)
curl -s "http://localhost:5001/conta/favoritos" -H "Authorization: Bearer $TOKEN" | jq .
```

ADRs: [0017](docs/adr/0017-modulo-account.md), [0018](docs/adr/0018-identidade-jwt-e-dado-pessoal.md), [0019](docs/adr/0019-sincronizacao-versionada.md).

---

## ADRs registrados

| # | Tema |
| --- | --- |
| [0001](docs/adr/0001-nome-publico-liturg.md) | Nome público LITURG e assinatura de compartilhamento |
| [0002](docs/adr/0002-monolito-modular.md) | Monólito modular e schemas SQL |
| [0003](docs/adr/0003-liturgia-online-com-fallback.md) | Liturgia online + fallback |
| [0004](docs/adr/0004-catalogos-versionados.md) | Catálogos offline no repositório |
| [0005](docs/adr/0005-clientes-somente-http.md) | Clientes só HTTP |
| [0006](docs/adr/0006-mapa-http-no-shared-kernel.md) | Mapa HTTP no SharedKernel |
| [0007](docs/adr/0007-tempo-liturgico-aproximado-fallback.md) | Tempo litúrgico aproximado (fallback) |
| [0008](docs/adr/0008-modulo-liturgy-catalogo-portas-cache.md) | Catálogo Liturgy, portas e cache |
| [0009](docs/adr/0009-modulo-rosary-catalogo-e-roteiro.md) | Catálogo Rosary, roteiro e progresso |
| [0010](docs/adr/0010-modulo-prayers-catalogo.md) | Catálogo Prayers no domínio |
| [0011](docs/adr/0011-persistencia-inicial-cache-liturgia.md) | Cache da liturgia no SQL Server |
| [0012](docs/adr/0012-contrato-operacional-apihost.md) | Scalar, CORS, health e rate limit |
| [0013](docs/adr/0013-biblioteca-visual-sem-modulos.md) | UI Razor sem módulos; pré-visualização sem HTTP |
| [0014](docs/adr/0014-web-pwa-host-e-client-wasm.md) | Host Web + cliente WASM |
| [0015](docs/adr/0015-web-client-referencia-domain-offline.md) | Catálogo offline no client via Domain |
| [0016](docs/adr/0016-mobile-shared-client-sqlite.md) | Mobile: Shared, SQLite, cache ao vivo e TLS em Debug |
| [0017](docs/adr/0017-modulo-account.md) | Quarto módulo Account |
| [0018](docs/adr/0018-identidade-jwt-e-dado-pessoal.md) | JWT, provedores e dado pessoal |
| [0019](docs/adr/0019-sincronizacao-versionada.md) | Sincronização com versão e 422 |

## Como compilar e testar

Pré-requisito: [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet build Liturg.slnx
dotnet test Liturg.slnx
```

**Integração:** os testes em `tests/Integration` sobem SQL Server via [Testcontainers](https://dotnet.testcontainers.org/); é necessário **Docker** em execução.

### Subir o host

O host exige `ConnectionStrings:Liturg` (SQL Server). Exemplo em [appsettings.Development.json](src/Host/Liturg.ApiHost/appsettings.Development.json) — ajuste servidor, usuário e senha ao seu ambiente.

```bash
dotnet run --project src/Host/Liturg.ApiHost/Liturg.ApiHost.csproj
```

Portas padrão: HTTP `5001`, HTTPS `7134` ([launchSettings](src/Host/Liturg.ApiHost/Properties/launchSettings.json)).

- Documentação interativa: **Scalar** (rota padrão do pacote, na raiz do host após subir).
- Especificação: `GET /openapi/v1.json`

Exemplos:

```bash
curl -s "http://localhost:5001/health"
curl -s "http://localhost:5001/liturgia/2026-12-01" | jq .origin
curl -s "http://localhost:5001/tercos/misterios/2026-12-03" | jq .mysterySet.id
curl -s "http://localhost:5001/tercos/SANTO_TERCO/roteiro?data=2026-12-03" | jq '.mysterySet.id, (.steps | length)'
curl -s "http://localhost:5001/oracoes?busca=Salve" | jq '.items[].id'
curl -s "http://localhost:5001/oracoes/pai_nosso" | jq .title
```

A suíte inclui testes de domínio, casos de uso e integração HTTP (gateways externos substituídos; sem chamadas reais à API CNBB no CI para liturgia). Há testes de arquitetura de fronteira de UI e de TLS (bypass de certificado permitido apenas após `#if DEBUG`).

O build do projeto de testes unitários compila também `Liturg.Mobile` (Android) por causa do teste de fronteira de UI; em ambiente sem Android SDK isso pode exigir o SDK MAUI/Android configurado em `Directory.Build.props`.

## Contribuir

Siga `agents.md`: TDD, `Result<T>`, `<summary>` em português nos contratos públicos, e novo ADR antes de decisão arquitetural relevante. O **roteiro inicial** (fases 0–9) está concluído na solution; itens fora dele continuam em [initial_roadmap.md](initial_roadmap.md) (lojas, publicação, etc.).