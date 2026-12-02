# LITURG

Aplicativo católico de **liturgia diária**, **terços guiados** e **orações tradicionais**, em .NET 10. A leitura básica funciona sem login; conta e sincronização estão previstas no fim do roteiro inicial.

**Fontes de verdade**

- [agents.md](agents.md) — arquitetura, regras de engenharia e identidade visual
- [initial_roadmap.md](initial_roadmap.md) — fases de implementação
- [first_version/](first_version/) — protótipo Android (referência de comportamento e conteúdo; fora da solution)

## Stack

| Camada | Tecnologia |
| --- | --- |
| Backend | Monólito modular, Minimal APIs, C# / .NET 10 (`Liturg.slnx`) |
| Frontend (previsto) | `Liturg.UI.Razor`, Blazor Web/PWA, MAUI Blazor Hybrid |
| Persistência (prevista, Fase 5) | SQL Server + EF Core, schema por módulo |
| Testes | xUnit (unit, integração), bUnit (UI, ainda sem casos) |

Clientes falam com o backend **somente por HTTP**; projetos de UI não referenciam Infrastructure nem EF Core.

## Estrutura da solution

```text
src/
  BuildingBlocks/Liturg.SharedKernel/
  Modules/{Liturgy,Rosary,Prayers}/   # Domain, Application, Infrastructure, Api
  Host/Liturg.ApiHost/
  Client/{Liturg.UI.Razor, Liturg.Web, Liturg.Mobile}/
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
| 3 | Módulo Rosary | Pendente |
| 4 | Módulo Prayers | Pendente |
| 5 | ApiHost (Scalar, rate limit, SQL) | Parcial (host sobe; liturgia já registrada) |
| 6–9 | UI, Web/PWA, Mobile, conta | Pendente |

As fases 0–2 foram entregues em TDD, com `Result<T>` para falhas previsíveis e ADRs antes das decisões relevantes.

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

- Caso de uso `GetLiturgyByDate`: cache em memória, API pública com timeout 6s, fallback automático (ADR-0003, 0008).
- `LiturgyApiClient` → `https://liturgia.up.railway.app/v2/?dia&mes&ano`.
- Catálogo embutido; sem EF Core nesta fase.

### API exposta pelo host

```http
GET /liturgia/{data}?atualizar=false
```

- `data` obrigatória em `yyyy-MM-dd`.
- `atualizar=true` ignora o cache.
- Sucesso **200** com campo `origin` (`AoVivo` ou `CatalogoOffline`); falha de rede ou corpo incompleto **não** vira 5xx — devolve o catálogo.
- Parâmetros inválidos → `ProblemDetails` 400.

Metadados OpenAPI no endpoint (`WithName`, `WithSummary`, etc.). Documentação Scalar/OpenAPI no host fica para a **Fase 5** (evitada dependência vulnerável de `Microsoft.OpenApi` neste estágio).

### Testes

- **66** testes automatizados cobrindo regras de domínio, caso de uso, mapeamento JSON e endpoint (integração com gateway substituído; sem chamadas reais à API CNBB na suíte).

ADRs adicionais: [0007](docs/adr/0007-tempo-liturgico-aproximado-fallback.md), [0008](docs/adr/0008-modulo-liturgy-catalogo-portas-cache.md).

---

## O que ainda não existe na solution

- Endpoints e domínio de **Rosary** e **Prayers** (projetos vazios, só estrutura).
- Scalar, rate limiting e SQL Server no host.
- Componentes Blazor **Pergaminho / Vigília**, PWA, MAUI e conta.
- Conteúdo de terço e orações no backend (ainda só no protótipo `first_version/`).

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

## Como compilar e testar

Pré-requisito: [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet build Liturg.slnx
dotnet test Liturg.slnx
```

Subir o host (liturgia em `http://localhost:5001` ou HTTPS conforme [launchSettings](src/Host/Liturg.ApiHost/Properties/launchSettings.json)):

```bash
dotnet run --project src/Host/Liturg.ApiHost/Liturg.ApiHost.csproj
```

Exemplo:

```bash
curl -s "http://localhost:5001/liturgia/2026-12-01" | jq .origin
```

O build do projeto de testes unitários compila também `Liturg.Mobile` (Android) por causa do teste de fronteira de UI; em ambiente sem Android SDK isso pode exigir o SDK MAUI/Android configurado em `Directory.Build.props`.

## Contribuir

Siga `agents.md`: TDD, `Result<T>`, `<summary>` em português nos contratos públicos, e novo ADR antes de decisão arquitetural relevante. Próximas entregas naturais: **Fase 3 (Rosary)** ou **Fase 4 (Prayers)**, em paralelo após a Fase 1.