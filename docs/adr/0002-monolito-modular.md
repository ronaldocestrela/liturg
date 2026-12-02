# ADR-0002: Monólito modular com três módulos e schemas SQL

## Status

Aceito

## Contexto

O LITURG agrupa liturgia diária, terços guiados e orações tradicionais. `agents.md` define monólito modular em uma única solution, com isolamento entre módulos e persistência futura em SQL Server com schema por bounded context.

## Decisão

- A solution `Liturg.slnx` contém inicialmente três módulos de catálogo: **Liturgy**, **Rosary** e **Prayers**. O quarto módulo **Account** (Fase 9) está descrito no [ADR-0017](0017-modulo-account.md).
- Cada módulo possui quatro projetos: **Domain**, **Application**, **Infrastructure** e **Api**.
- O banco SQL Server (quando introduzido na Fase 5) usará schemas separados: `liturgy`, `rosary`, `prayers`.
- **Grafo de referências** (igual para os três módulos):
  - Domain → `Liturg.SharedKernel`
  - Application → Domain + SharedKernel
  - Infrastructure → Application + Domain
  - Api → Application apenas (sem referência a Infrastructure)
  - `Liturg.ApiHost` é a única raiz de composição: referencia **Api** e **Infrastructure** dos três módulos.
- Clientes (`Liturg.UI.Razor`, `Liturg.Web`, `Liturg.Mobile`) não referenciam módulos de backend nem EF Core.

## Consequências

- Nenhum módulo acessa `DbContext`, entidades ou repositórios concretos de outro módulo.
- Registro de DI e endpoints no host centraliza a composição; projetos Api expõem extensões de registro consumidas pelo host na Fase 5.
- A Fase 0 não cria migrações nem `DbContext`; apenas a estrutura e as referências.