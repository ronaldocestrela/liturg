# ADR-0008: Catálogo de liturgia em records C#, portas e cache em memória

## Status

Aceito

## Contexto

ADR-0004 aceita catálogo versionado no repositório; o formato concreto ficou para a Fase 2. ADR-0003 define fallback com `200` e campo de origem, não erro HTTP. O protótipo mantém cache por `yyyy-MM-dd` e timeout de 6s na API externa.

## Decisão

- O catálogo offline dos sete dias da semana vive como **records C#** em `Liturg.Modules.Liturgy.Domain` (`FallbackLiturgyCatalog`), portado integralmente do protótipo Kotlin, sem arquivo JSON separado nesta fase.
- **Portas na Application:** `ILiturgyRepository` (catálogo), `ILiveLiturgyGateway` (API pública, retorna `Result<LiveLiturgyPayload>`), `ILiturgyDayCache` (chave `yyyy-MM-dd`).
- **Cache em memória** na Infrastructure (`MemoryLiturgyCache`): armazena o `DailyLiturgy` já resolvido (ao vivo ou catálogo). `atualizar=true` ignora o cache e refaz a consulta à fonte ao vivo.
- Contrato HTTP: `GET /liturgia/{data}?atualizar=false`, com `data` obrigatória no formato `yyyy-MM-dd`.
- Data formatada na resposta usa `LiturgicalDateText.Format` (ex.: `1 de dezembro de 2026`, sem zero à esquerda no dia), divergindo do `dd` do protótipo de forma intencional.
- Fallback bem-sucedido responde **200** com `origin: CatalogoOffline`; falhas previsíveis de parâmetro usam `ProblemDetails` 400. `ExternalFailure` da API não propaga ao cliente no GET de liturgia quando há catálogo.

## Consequências

- Infraestrutura não usa EF Core nem SQL nesta fase; persistência de cache no servidor fica para a Fase 5 se confirmada.
- Testes substituem a fonte ao vivo por handler falso; nenhuma suíte chama `liturgia.up.railway.app` em CI.
- Projetos Api não referenciam Infrastructure; o `Liturg.ApiHost` compõe DI e endpoints.