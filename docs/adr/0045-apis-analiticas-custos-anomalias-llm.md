# ADR-0045: APIs analíticas de consumo, custos, anomalias e exportação CSV de LLM

## Status

Aceito (complementa [ADR-0041](0041-modulo-backoffice-e-isolamento.md), [ADR-0042](0042-seguranca-administrativa-rbac-e-auditoria.md), [ADR-0043](0043-ledger-imutavel-llm-e-ciclo-de-vida-conta.md) e [ADR-0044](0044-privacidade-lgpd-e-gestao-administrativa.md))

## Contexto

Com o ledger imutável `assistant.LlmUsageEvents` (ADR-0043) e a governança administrativa de usuários e cotas (ADR-0044) estabelecidos, a **Fase 4** do Backoffice precisa expor visibilidade financeira, técnica e de segurança sobre o consumo do Assistente de IA sob `/api/v1/admin/llm/*`:

- Visão consolidada (`overview`) com custos USD, quebra de tokens (`input`, `output`, `embedding`, `total`), distribuição por `Outcome`, taxa de abstenção, bloqueios de *prompt injection* e latências médias e `p95` (`RetrievalMs` e `TtftMs`).
- Séries temporais (`timeseries`) por hora ou dia, quebra por modelo/provedor (`by-model`), ranking de maiores consumidores (`top-users`), lista paginada de anomalias/falhas (`anomalies`) e exportação CSV em streaming (`export.csv`).

Os desafios técnicos e arquiteturais são:

1. **Isolamento de módulos e Repository Pattern (`agents.md` §3.2 e §3.3):** o Backoffice não pode consultar `AssistantDbContext` nem `AccountDbContext`, e `IQueryable<T>` não pode vazar fora da `Infrastructure`.
2. **Desempenho e memória em percentis (`p95`) e exportações:** carregar todas as amostras de latência ou todas as linhas do ledger em memória degrada o host ASP.NET Core à medida que o volume cresce.
3. **Segurança e LGPD:** nenhuma rota analítica ou exportação CSV pode vazar conteúdo textual de conversas, e células textuais em CSV precisam de proteção contra *CSV Formula Injection* ao abrir em planilhas.

## Decisão

1. **Segregação de repositórios no módulo `Assistant`:**
   - Manter `ILlmUsageEventRepository` estritamente append-only para escrita no ledger.
   - Introduzir `ILlmUsageAnalyticsRepository` na camada `Liturg.Modules.Assistant.Domain` (somente leitura, sem `IQueryable<T>`) e sua implementação EF Core/SQL Server `SqlLlmUsageAnalyticsRepository` em `Infrastructure`, aproveitando integralmente os índices já criados em `assistant.LlmUsageEvents` (`OccurredAtUtc`, `(UserId, OccurredAtUtc)` e `(Outcome, OccurredAtUtc)`), sem exigir novas migrations.
2. **Contrato público inter-módulos `IAssistantUsageAnalyticsService`:**
   - Expor `IAssistantUsageAnalyticsService` em `Liturg.Modules.Assistant.Application` com validação padronizada de janela temporal via `Result<T>`:
     - Janela padrão quando omitida: `to = nowUtc`, `from = to - 30 dias` (ou `7 dias` para `granularity=hour`).
     - Limite máximo de janela: `366 dias` para consultas gerais e exportação CSV; `31 dias` para `granularity=hour`.
   - Em `top-users`, o `Assistant` devolve o consumo na janela `[from, to]` juntamente com o consumo do mês UTC vigente e a cota mensal efetiva (considerando `LlmQuotaOverrides` ativos); o `Backoffice.Application` enriquece `Email` e `DisplayName` exclusivamente via `IAccountAdminService.ListUsersAsync(IncludeUserIds: ...)`.
3. **Cálculo nativo de percentis `p95` no SQL Server:**
   - Calcular `P95RetrievalMs` e `P95TtftMs` diretamente no SQL Server utilizando `PERCENTILE_CONT(0.95) WITHIN GROUP (ORDER BY ...)` via consulta SQL parametrizada no `SqlLlmUsageAnalyticsRepository`, mantendo consumo de memória $O(1)$ no processo .NET.
4. **Exportação CSV em streaming com proteção contra *Formula Injection*:**
   - Validar a janela temporal via `Result<T>` antes de iniciar a resposta HTTP (garantindo retorno `400 Bad Request` em `ProblemDetails` quando inválida).
   - Transmitir os registros sob demanda via `IAsyncEnumerable<LlmUsageExportRow>` (`AsNoTracking().AsAsyncEnumerable()`) diretamente para o `HttpResponse.Body` com `Content-Type: text/csv; charset=utf-8`, formatação numérica/temporal invariante (`CultureInfo.InvariantCulture`), escaping RFC 4180 e neutralização de fórmulas (`=`, `+`, `-`, `@` prefixados com `'`).
5. **Autorização e privacidade:**
   - Todas as rotas `/api/v1/admin/llm/*` exigem a política `BackofficeRead` (`Analyst`, `Support`, `Admin`), CORS dedicado, rate limiting `backoffice`, `Cache-Control: no-store` e verificação de operador ativo.
   - Nenhum texto de pergunta ou resposta do usuário é armazenado ou exposto nas respostas JSON ou CSV.

## Consequências

- **Escalabilidade previsível:** agregações, percentis `p95` e streaming CSV operam sobre os índices do SQL Server sem materializar listas extensas na memória do servidor.
- **Manutenção do isolamento modular:** o módulo `Backoffice` continua dependendo apenas das camadas `Application` de `Assistant` e `Account`, verificado por `ModuleStructureAndIsolationTests`.
- **Conciliação financeira segura:** analistas e administradores podem auditar custos por período, modelo e usuário e exportar o ledger em CSV pronto para planilhas sem exposição de conteúdo privado.
