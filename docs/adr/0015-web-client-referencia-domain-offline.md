# ADR-0015: Catálogo offline no Liturg.Web.Client via Domain

## Status

Aceito

## Contexto

ADR-0004 exige catálogos versionados no repositório. ADR-0005 exige que clientes não referenciem Infrastructure nem EF Core e que o catálogo offline morre no cliente quando a API não responde. ADR-0013 proíbe `Liturg.UI.Razor` de referenciar módulos; o mapeamento HTTP fica no cliente.

Os textos de fallback já existem nos projetos **Domain** (`FallbackLiturgyCatalog`, `RosaryScript`, `PrayerCatalog`). Duplicar JSON no `wwwroot` ou referenciar Application expõe DTOs de API no cliente ou cria duas fontes de verdade.

## Decisão

- **`Liturg.Web.Client`** referencia **somente** os três projetos **Domain** (`Liturg.Modules.Liturgy.Domain`, `Liturg.Modules.Rosary.Domain`, `Liturg.Modules.Prayers.Domain`), além de `Liturg.UI.Razor` e `Liturg.SharedKernel`.
- Em falha de rede, timeout (6s) ou indisponibilidade do `Liturg.ApiHost`, o client invoca:
  - `FallbackLiturgyCatalog.For` para liturgia;
  - `RosaryScript.Build` e `MysterySetForDate.Resolve` para terço;
  - `PrayerCatalog.AllPrayers` (e filtro local espelhando a regra de `ListPrayers`) para orações.
- **`Liturg.Web`** (host) **não** referencia Domain; o catálogo precisa estar no assembly executado no navegador.
- **`Liturg.Web.Client`** **não** referencia Application, Api nem Infrastructure.
- O `ClientUiBoundaryTests` passa a validar também `Liturg.Web.Client`.

## Consequências

- O payload WASM inclui os assemblies Domain (conteúdo embutido); o service worker pré-cacheia a casca, não respostas da API como fonte ao vivo.
- Testes unitários no client verificam política online/offline e filtro de orações sem `WebApplicationFactory` do host da API.
- Mobile (Fase 8) adota a mesma referência Domain na biblioteca compartilhada e SQLite em projeto separado (ADR-0016).