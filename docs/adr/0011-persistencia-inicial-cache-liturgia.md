# ADR-0011: Persistência inicial e cache da liturgia no SQL Server

## Status

Aceito

## Contexto

O `agents.md` e o ADR-0002 preveem SQL Server com schema por módulo. Até a Fase 4 o módulo Liturgy mantém cache em memória (`MemoryLiturgyCache`). Catálogos de terço, mistérios e orações permanecem embutidos em código (ADR-0004, ADR-0009, ADR-0010). A Fase 5 precisa introduzir persistência sem duplicar conteúdo estático no banco.

## Decisão

- Três schemas no mesmo banco: `liturgy`, `rosary`, `prayers`.
- Um `DbContext` em cada `Infrastructure`, sem um módulo acessar o contexto de outro.
- Única tabela de negócio nesta etapa: `liturgy.DayCache`, chave `yyyy-MM-dd`, coluna `PayloadJson` com o agregado `DailyLiturgy` já resolvido (origem ao vivo ou catálogo).
- Terço e oração **não** são gravados no SQL; os contextos `rosary` e `prayers` criam apenas tabela mínima de versão de schema para garantir o schema via EF Core.
- O host aplica migrações dos três contextos na subida.
- Falha de SQL **não** aciona fallback para cache em memória no host de produção.

## Consequências

- `ILiturgyDayCache` torna-se assíncrono; a implementação padrão no host é `SqlLiturgyDayCache`.
- Testes de integração exigem SQL Server (Testcontainers ou instância local).
- Fases 7–8 podem reutilizar o mesmo modelo de documento JSON no cliente; sincronização de conta fica na Fase 9.