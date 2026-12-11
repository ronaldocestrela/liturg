# ADR-0041: Módulo `Liturg.Modules.Backoffice` e isolamento inter-módulos

## Status

Aceito (complementa [ADR-0002](0002-monolito-modular.md), [ADR-0005](0005-clientes-somente-http.md) e [ADR-0043](0043-ledger-imutavel-llm-e-ciclo-de-vida-conta.md))

## Contexto

O aplicativo LITURG precisa de capacidades administrativas (gestão de contas, assinaturas, cotas e análise de consumo/custos de LLM) sem acoplar lógica administrativa aos módulos devocionais ou ao aplicativo público (`Liturg.Web` / `Liturg.Mobile`).

Conforme as regras de arquitetura do monólito modular (`ADR-0002` e `agents.md`), cada contexto delimitado deve possuir suas próprias camadas (`Domain`, `Application`, `Infrastructure`, `Api`), seu próprio schema no SQL Server e comunicação estritamente via contratos públicos da camada `Application`, sem acesso direto ao `DbContext` ou a repositórios internos de outros módulos.

## Decisão

1. **Novo módulo backend `Liturg.Modules.Backoffice`:**
   - Criar os quatro projetos em `src/Modules/Backoffice/`:
     - `Liturg.Modules.Backoffice.Domain` (referencia apenas `Liturg.SharedKernel`);
     - `Liturg.Modules.Backoffice.Application` (referencia `Liturg.SharedKernel`, `Liturg.Modules.Backoffice.Domain` e contratos públicos da camada `Application` de outros módulos, iniciando por `Liturg.Modules.Account.Application`);
     - `Liturg.Modules.Backoffice.Infrastructure` (persistência SQL Server via `BackofficeDbContext` no schema `backoffice`, emissão de JWT administrativo e composição de DI);
     - `Liturg.Modules.Backoffice.Api` (Minimal APIs sob `/api/v1/admin/*`, sem referenciar EF Core nem `Infrastructure`).
2. **Isolamento de persistência e fronteiras:**
   - O `BackofficeDbContext` utiliza exclusivamente o schema `backoffice` e gera script SQL idempotente próprio (`07-backoffice.idempotent.sql`).
   - `Liturg.Modules.Backoffice` nunca referencia projetos `Infrastructure` ou `Domain` internos de outros módulos (`Account`, `Subscriptions`, `Assistant`); toda coordenação ocorre por contratos explícitos expostos na camada `Application` de cada módulo.
3. **Governança automatizada:**
   - Registrar os 4 projetos na `Liturg.slnx`, habilitar `<GenerateDocumentationFile>true</GenerateDocumentationFile>` em `Directory.Build.props` e incluir as regras de fronteira e documentação XML em `ModuleStructureAndIsolationTests` e `ContractsAndPackagingGuardTests`.

## Consequências

- **Baixo acoplamento:** alterações internas de schema ou repositórios em `Account`, `Subscriptions` ou `Assistant` não quebram o módulo `Backoffice`, desde que os contratos públicos de `Application` sejam preservados.
- **Evolução segura:** o módulo prepara o backend de forma incremental para a aplicação web separada `Liturg.Backoffice` (Fase 5) mantendo comunicação 100% HTTP via `Liturg.ApiHost`.
