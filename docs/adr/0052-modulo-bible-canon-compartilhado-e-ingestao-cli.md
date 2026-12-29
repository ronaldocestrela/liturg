# ADR-0052: Módulo `Liturg.Modules.Bible`, cânon católico compartilhado e ingestão CLI

## Status

Aceito (complementa [ADR-0002](0002-monolito-modular.md), [ADR-0005](0005-clientes-somente-http.md) e [ADR-0037](0037-pipeline-ingestao-cli-e-contrato-corpus-rag.md))

## Contexto

O LITURG passará a oferecer o **Desafio de Leitura da Bíblia em 1 Ano** (jornada gratuita de leitura integral da Bíblia Católica Apostólica Romana — 73 livros, 1.301 capítulos e 34.746 versículos em 365 dias).

Para preservar o isolamento do monólito modular (`ADR-0002` e `agents.md`), o domínio bíblico e o acompanhamento de ciclos do desafio não devem ser acoplados a módulos existentes (`Liturgy`, `Assistant` ou `Account`). Além disso, o catálogo oficial dos 73 livros canônicos (`CatholicBibleCanon`, `CatholicBibleBook` e `Testament`) hoje reside em `Liturg.Modules.Assistant.Domain` e será necessário também pelo módulo `Bible` e pela ferramenta de ingestão `tools/Liturg.KnowledgeIngestor`.

Por fim, o texto integral da Bíblia (~6,9 MB em `docs/data_fonts/biblia-catolica.json`, edição `"Bíblia Sagrada Católica (Edição D)"`) não deve ser embarcado no bundle inicial do WebAssembly, sendo ingerido de forma idempotente no SQL Server 2025 e servido sob demanda via API.

## Decisão

1. **Novo módulo backend `Liturg.Modules.Bible`:**
   - Criar os quatro projetos em `src/Modules/Bible/`:
     - `Liturg.Modules.Bible.Domain` (referencia apenas `Liturg.SharedKernel`, define `BibleModule.SchemaName = "bible"`);
     - `Liturg.Modules.Bible.Application` (referencia `Liturg.SharedKernel` e `Liturg.Modules.Bible.Domain`);
     - `Liturg.Modules.Bible.Infrastructure` (persistência SQL Server no schema dedicado `bible` e composição de DI);
     - `Liturg.Modules.Bible.Api` (Minimal APIs sob `/api/v1/biblia/*`, sem referenciar EF Core nem `Infrastructure`).
   - Registrar os quatro projetos na `Liturg.slnx`, habilitar `<GenerateDocumentationFile>true</GenerateDocumentationFile>` em `Directory.Build.props` e proteger suas fronteiras em `ModuleStructureAndIsolationTests`, `ContractsAndPackagingGuardTests` e `ClientUiBoundaryTests`.
2. **Promoção do Cânon Católico para `Liturg.SharedKernel`:**
   - Mover `CatholicBibleCanon`, `CatholicBibleBook`, `Testament` e `TestamentExtensions.ToPortugueseLabel` para `Liturg.SharedKernel.Bible`.
   - Atualizar o módulo `Assistant` e seus testes para consumir o catálogo a partir de `Liturg.SharedKernel.Bible`, eliminando duplicação e qualquer dependência cruzada entre `Bible.Domain` e `Assistant.Domain`.
3. **Ingestão idempotente via CLI (`tools/Liturg.KnowledgeIngestor`):**
   - Na Fase 1, adicionar o subcomando `ingest-bible --bible docs/data_fonts/biblia-catolica.json [--dry-run]` reutilizando `CatholicBibleCanon` para reordenação canônica obrigatória (`BookOrder` 1..73 e `CanonicalIndex` 1..1301), leitura tolerante a UTF-8 com BOM, validação estrutural integral e upsert idempotente por `ContentHash` no schema `bible` (script SQL `08-bible.idempotent.sql`).

## Consequências

- **Fonte única de verdade canônica:** `Assistant`, `Bible` e `Liturg.KnowledgeIngestor` compartilham exatamente o mesmo catálogo imutável de 73 livros sem acoplamento entre módulos.
- **Isolamento preservado:** os clientes de UI continuam 100% isolados de `Liturg.Modules.Bible.Infrastructure` e EF Core, comunicando-se exclusivamente via HTTP.
- **Evolução incremental segura:** a Fase 0 entrega o esqueleto enxuto e testado do módulo, permitindo construir o `BibleDbContext` e a ingestão na Fase 1 e o domínio/APIs do desafio na Fase 2 sem retrabalho estrutural.
