# Roadmap de Implementação — Backoffice Separado (LITURG)

> **Escopo:** Aplicação administrativa separada do app público (`Liturg.Backoffice`) e módulo backend dedicado (`Liturg.Modules.Backoffice`) para **gestão de usuários/assinaturas** e **monitoramento de consumo, custos e anomalias de LLM**.  
> **Stack & Arquitetura:** .NET 10, Monólito Modular, SQL Server 2025, `Result<T>`, Repository Pattern, TDD (xUnit, Integration Tests com Testcontainers, bUnit), Blazor Web independente (`Liturg.Backoffice`), documentação viva com ADRs, `<summary>` e Scalar/OpenAPI.

---

## Diagnóstico do Estado Atual e Lacunas Endereçadas

1. **Identidade sem RBAC nem metadados operacionais (`Account`):**
   - `UserEntity` (`src/Modules/Account/.../AccountEntities.cs`) persiste apenas `Id`, `Email`, `DisplayName` e `PasswordHash` — faltam `CreatedAtUtc`, `LastLoginAtUtc`, status de suspensão (`Status`, `SuspendedAtUtc`, `SuspensionReason`) e papel (`Role`).
   - `JwtTokenIssuer` emite apenas `sub`, `email` e `name` com `audience: "liturg-clients"`, sem distinção entre usuário final e operador administrativo.
2. **Consumo de LLM sem ledger imutável (`Assistant`):**
   - `ChatMessageEntity` grava apenas `TokensUsed` (sem separar entrada, saída e embedding; sem modelo, provedor, custo USD, latência de retrieval, TTFT ou desfecho).
   - `SqlChatSessionRepository.GetUsageSummaryAsync` calcula cotas sobre `ChatMessages`, enquanto `DeleteAsync` remove `ChatSessionEntity` em cascata — excluir uma conversa apaga o histórico de consumo e pode zerar a cota do usuário.
   - A telemetria do ADR-0040 (`System.Diagnostics.Metrics` + `[LoggerMessage]`) é efêmera em memória/log; requisições bloqueadas (`rejected_injection`, `rejected_quota`, `provider_error`) não ficam persistidas para consulta histórica.
3. **Ausência de superfície administrativa, auditoria e deploy isolado:**
   - Ainda não existem endpoints `/api/v1/admin/*`, trilha de auditoria (`AdminAuditLog`), CORS/rate limit segregados nem container próprio de Backoffice em `docker-compose.prod.yml`.

---

## Decisão Arquitetural Base

- **Frontend separado:** Novo projeto `src/Client/Liturg.Backoffice` (Blazor Web independente do `Liturg.Web` e do PWA), falando exclusivamente via HTTP com `Liturg.ApiHost` (ADR-0005), sem referências a `Infrastructure` ou EF Core.
- **Backend modular (ADR-0002):** Novo módulo `src/Modules/Backoffice/` (`Domain`, `Application`, `Infrastructure`, `Api`, schema SQL `backoffice`) hospedado no `Liturg.ApiHost` sob `/api/v1/admin/*`.
- **Isolamento entre módulos:** `Backoffice` **não** acessa diretamente os `DbContext`s de `Account`, `Subscriptions` ou `Assistant`; a comunicação ocorre apenas via contratos internos de `Application` (`IAccountAdminService`, `ISubscriptionAdminService`, `IAssistantUsageAnalyticsService`, `IAssistantQuotaOverrideService`).
- **Privacidade (LGPD):** O Backoffice exibe metadados operacionais, métricas de tokens/custo e desfechos — **nunca** o conteúdo textual das conversas do Assistente por padrão.

---

## Visão Geral das Fases

| Fase | Nome | Foco Principal | Entregável Chave |
| :--- | :--- | :--- | :--- |
| **Fase 0** | Governança, ADRs e Estrutura na Solution | Decisões arquiteturais, privacidade e esqueleto dos projetos | ADRs `0041`–`0044` e projetos registrados na `Liturg.slnx` |
| **Fase 1** | Ledger Imutável de LLM e Evolução de Usuários | Persistência append-only de consumo LLM e metadados/status de conta | `assistant.LlmUsageEvents`, migração de cotas e campos operacionais em `account` |
| **Fase 2** | Segurança Administrativa, RBAC e Auditoria | Autenticação segregada, papéis, CORS/rate limit e `AdminAuditLog` | Política `BackofficeAdmin` e módulo `Backoffice` base |
| **Fase 3** | APIs de Gestão de Usuários e Assinaturas | Busca, detalhe 360°, suspensão, revogação de sessões, cortesias e cotas | Endpoints `/api/v1/admin/users/*` documentados no Scalar |
| **Fase 4** | APIs de Consumo, Custos e Anomalias de LLM | KPIs, séries temporais, quebra por modelo, top consumidores e CSV | Endpoints `/api/v1/admin/llm/*` com índices SQL otimizados |
| **Fase 5** | Aplicação Web Separada (`Liturg.Backoffice`) | UI independente para gestão de usuários, dashboards LLM e auditoria | App Blazor separado + testes `bUnit` e fronteira de arquitetura |
| **Fase 6** | Deploy Separado, CI/CD e Go-Live | Container isolado, endurecimento de rede, scripts SQL e rollout | `docker-compose.prod.yml`, `ci-tests.yml` e checklist de produção |

---

## Fase 0 — Governança, ADRs e Estrutura na Solution

**Objetivo:** Estabelecer formalmente as decisões de segurança, isolamento, privacidade e dados antes da implementação, respeitando `agents.md`.

### Tarefas Detalhadas
1. **Criação dos ADRs em `docs/adr/`:**
   - **ADR-0041:** Arquitetura do Backoffice separado (`Liturg.Backoffice`) e módulo `Liturg.Modules.Backoffice` (schema `backoffice` e comunicação inter-módulos via contratos de `Application`).
   - **ADR-0042:** Identidade administrativa, RBAC (`Admin`, `Support`, `Analyst`), isolamento de audiência JWT (`liturg-backoffice`) e trilha de auditoria imutável.
   - **ADR-0043:** Ledger imutável de consumo de LLM (`assistant.LlmUsageEvents`) e migração da apuração de cotas para o ledger.
   - **ADR-0044:** Privacidade e LGPD no Backoffice (ausência de exposição de conteúdo de conversas, motivo obrigatório em ações sensíveis e política de retenção).
2. **Estruturação na `Liturg.slnx`:**
   - `src/Modules/Backoffice/Liturg.Modules.Backoffice.{Domain, Application, Infrastructure, Api}`
   - `src/Client/Liturg.Backoffice`
3. **Fronteiras de arquitetura e scripts:**
   - Incluir `Liturg.Backoffice` em `tests/Unit/Liturg.Tests.Unit/Architecture/ClientUiBoundaryTests.cs` garantindo ausência de referências a `Infrastructure` e EF Core.
   - Preparar `scripts/generate-migration-scripts.sh` para incluir `07-backoffice` (`BackofficeDbContext`).

---

## Fase 1 — Ledger Imutável de LLM e Evolução de Usuários

**Objetivo:** Garantir persistência imutável e auditável do consumo de LLM e metadados operacionais de contas.

### Tarefas Detalhadas
1. **Módulo `Assistant` — Ledger `assistant.LlmUsageEvents`:**
   - Criar entidade append-only desacoplada da exclusão em cascata de `ChatSessionEntity` (`SessionId` opcional/sem `ON DELETE CASCADE`):
     - `Id`, `OccurredAtUtc`, `UserId`, `SessionId`
     - `Provider`, `ChatModel`, `EmbeddingModel`
     - `InputTokens`, `OutputTokens`, `EmbeddingTokens`, `TotalTokens`, `EstimatedCostUsd`
     - `RetrievalMs`, `TtftMs`, `TotalMs`, `HitsCount`
     - `Outcome` (`completed`, `abstention`, `rejected_injection`, `rejected_quota`, `rejected_subscription`, `provider_error`, `cancelled`)
     - `AnomalyFlags`, `ErrorCode`
   - Persistir um evento ao final de cada requisição no fluxo de `StreamAssistantReplyQuery` (incluindo falhas de provedor e bloqueios de guardrail).
   - Migrar `SqlChatSessionRepository.GetUsageSummaryAsync` para calcular cotas diária e mensal sobre `assistant.LlmUsageEvents` (evitando reset de cota ao deletar sessões).
   - Criar índices SQL Server em `(OccurredAtUtc)`, `(UserId, OccurredAtUtc)` e `(Outcome, OccurredAtUtc)`.
2. **Módulo `Account` — Metadados Operacionais e Ciclo de Vida:**
   - Evoluir `UserEntity` com `CreatedAtUtc`, `LastLoginAtUtc`, `Status` (`Active`, `Suspended`), `SuspendedAtUtc`, `SuspensionReason` e `Role` (`User`, `Analyst`, `Support`, `Admin`).
   - Bloquear login, refresh token e requisições autenticadas de contas `Suspended` (retornando `ErrorType.Forbidden` via `ProblemDetails`).
   - Adicionar operação de repositório para revogação global de todos os `RefreshTokenEntity` de um usuário.
3. **TDD (Fase 1):**
   - Unitários: transição de status da conta, cálculo de custo/anomalias no ledger e manutenção de cota após exclusão de sessão.
   - Integração (Testcontainers/SQL Server): migrations aplicadas e confirmação de que `DELETE /api/v1/assistant/sessions/{id}` preserva `LlmUsageEvents`.

---

## Fase 2 — Segurança Administrativa, RBAC e Auditoria (`Liturg.Modules.Backoffice`)

**Objetivo:** Isolar completamente a autenticação, autorização, rate limit e auditoria das operações administrativas.

### Tarefas Detalhadas
1. **Autenticação e Autorização Segregadas:**
   - Endpoints `POST /api/v1/admin/auth/login` e `POST /api/v1/admin/auth/refresh` aceitando apenas contas com papel administrativo (`Admin`, `Support`, `Analyst`) e emitindo JWT com `audience: "liturg-backoffice"` e claim `role` (TTL curto, ex.: 15 min).
   - Políticas no `Liturg.ApiHost`:
     - `BackofficeRead` (`Analyst`, `Support`, `Admin`) — leitura de usuários, dashboards LLM e auditoria.
     - `BackofficeSupport` (`Support`, `Admin`) — revogar sessões, suspender/reativar conta e ajustar cota temporária.
     - `BackofficeAdmin` (`Admin`) — concessão manual de assinatura e alteração de papéis administrativos.
   - Bootstrap seguro do primeiro administrador via variável de ambiente/CLI controlada (sem credenciais hardcoded).
2. **Trilha de Auditoria (`backoffice.AdminAuditLogs`):**
   - Entidade `AdminAuditLog`: `Id`, `OccurredAtUtc`, `ActorUserId`, `ActorEmail`, `Action`, `TargetType`, `TargetId`, `Reason`, `MetadataJson`, `IpAddress`.
   - Toda ação mutável exige `Reason` preenchido e grava auditoria atomicamente.
3. **Proteção de Borda no `Liturg.ApiHost`:**
   - Política CORS dedicada (`Cors:BackofficeAllowedOrigins`) e política de rate limiting exclusiva (`backoffice`).
4. **TDD (Fase 2):**
   - Testes de integração garantindo que JWT comum (`liturg-clients`) recebe `401`/`403` em `/api/v1/admin/*` e que cada papel respeita a matriz de permissões.

---

## Fase 3 — APIs de Gestão de Usuários e Assinaturas

**Objetivo:** Expor contratos HTTP seguros e auditados para administração de contas, assinaturas e cotas individuais.

### Tarefas Detalhadas
1. **Contratos internos entre módulos (camada `Application`):**
   - `Account.Application`: `IAccountAdminService` (listagem paginada/filtrada, detalhe, suspender/reativar, revogar sessões, alterar papel).
   - `Subscriptions.Application`: `ISubscriptionAdminService` (consultar assinatura e histórico de webhooks processados, conceder/revogar acesso manual de cortesia/suporte).
   - `Assistant.Application`: `IAssistantQuotaOverrideService` (consultar e sobrescrever cota diária/mensal por usuário com expiração).
2. **Endpoints em `Liturg.Modules.Backoffice.Api` (com `<summary>` e OpenAPI/Scalar):**
   - `GET /api/v1/admin/users` — paginação, busca por e-mail/nome, filtros por `status`, `role`, `subscriptionStatus`, `provider` e período de cadastro.
   - `GET /api/v1/admin/users/{id}` — visão 360° (conta, provedores vinculados, assinatura atual, contagem de atividades/sessões, consumo LLM do dia/mês e status de cota — **sem** conteúdo de mensagens).
   - `POST /api/v1/admin/users/{id}/suspend` e `POST /api/v1/admin/users/{id}/reactivate`.
   - `POST /api/v1/admin/users/{id}/sessions/revoke` — força logout global.
   - `POST /api/v1/admin/users/{id}/subscription/override` — concessão/ajuste manual auditado.
   - `PUT /api/v1/admin/users/{id}/llm-quota` — override temporário de cota diária/mensal.
   - `GET /api/v1/admin/audit-logs` — consulta paginada e filtrável da auditoria.
3. **TDD (Fase 3):**
   - Unitários dos handlers com `Result<T>` e integração validando paginação, suspensão com revogação de sessão e gravação em `AdminAuditLogs`.

---

## Fase 4 — APIs de Consumo, Custos e Anomalias de LLM

**Objetivo:** Fornecer visão financeira, técnica e de segurança sobre o consumo do Assistente de IA.

### Tarefas Detalhadas
1. **Contrato `IAssistantUsageAnalyticsService` (`Assistant.Application` + SQL):**
   - Consultas agregadas diretamente sobre `assistant.LlmUsageEvents` (sem expor `IQueryable` fora da `Infrastructure`).
2. **Endpoints em `Liturg.Modules.Backoffice.Api`:**
   - `GET /api/v1/admin/llm/overview?from=&to=` — custo total (USD), tokens (`input`, `output`, `embedding`, `total`), requisições por `Outcome`, taxa de abstenção, bloqueios de *prompt injection*, latência média/p95 de retrieval e TTFT.
   - `GET /api/v1/admin/llm/timeseries?from=&to=&granularity=hour|day` — série temporal de custo, tokens e volume.
   - `GET /api/v1/admin/llm/by-model?from=&to=` — quebra por `Provider`, `ChatModel` e `EmbeddingModel`.
   - `GET /api/v1/admin/llm/top-users?from=&to=&limit=20` — maiores consumidores (custo, tokens, mensagens e % da cota mensal).
   - `GET /api/v1/admin/llm/anomalies?from=&to=` — eventos com `AnomalyFlags`, `provider_error` ou `rejected_injection`.
   - `GET /api/v1/admin/llm/export.csv?from=&to=` — exportação em streaming para conciliação financeira.
3. **TDD (Fase 4):**
   - Unitários de agregação/filtros e integração validando custos, percentis, ranking e CSV.

---

## Fase 5 — Aplicação Web Separada (`src/Client/Liturg.Backoffice`)

**Objetivo:** Entregar interface web independente, limpa e desacoplada do aplicativo devocional público (`Liturg.Web`).

### Tarefas Detalhadas
1. **Estrutura do `Liturg.Backoffice`:**
   - Projeto Blazor Web independente (porta dedicada em dev, ex.: `http://localhost:5250`), com `BackofficeApiClient` tipado apontando para `Api:BaseUrl`, refresh automático de token e tratamento de `ProblemDetails`.
   - Layout operacional próprio (menu lateral, seletor global de período, tema claro/escuro), sem PWA, AdSense ou catálogos offline.
2. **Telas principais:**
   - **Login Administrativo (`/login`):** exclusivo para operadores administrativos (sem cadastro público).
   - **Dashboard LLM (`/llm`):** KPIs (custo USD, tokens, requisições, bloqueios de guardrail, TTFT p95), gráfico de série temporal, quebra por modelo/provedor, top consumidores, lista de anomalias/falhas e exportação CSV.
   - **Gestão de Usuários (`/usuarios` e `/usuarios/{Id}`):** tabela paginada com busca e filtros (*Assinantes*, *Suspensos*, *Próximos da cota*); detalhe 360° com abas *Conta & Sessões*, *Assinatura* e *Consumo LLM & Cotas*, e ações protegidas por papel com modal de confirmação e motivo obrigatório.
   - **Auditoria (`/auditoria`):** consulta filtrável por ator, ação, alvo e período.
3. **TDD de UI (`bUnit`):**
   - Renderização condicional por papel (`Analyst` somente leitura vs. `Support`/`Admin`), estados de erro (`ProblemDetails`), validação de motivo obrigatório em ações críticas e formatação de custos/tokens.

---

## Fase 6 — Infraestrutura Separada, CI/CD e Go-Live

**Objetivo:** Publicar o Backoffice em container isolado, com endurecimento de rede e pipeline validado.

### Tarefas Detalhadas
1. **Docker e Variáveis de Ambiente:**
   - Criar `src/Client/Liturg.Backoffice/Dockerfile`.
   - Adicionar serviço `backoffice` em `docker-compose.prod.yml` com variáveis dedicadas (`BACKOFFICE_PUBLIC_URL`, `BACKOFFICE_BIND_ADDRESS`, `BACKOFFICE_HTTP_PORT`, `BACKOFFICE_ADMIN_SEED_EMAIL`), documentando-as em `.env.example`.
2. **Endurecimento de Rede em Produção:**
   - Expor o subdomínio administrativo (ex.: `admin.liturg.exemplo`) preferencialmente atrás de **Cloudflare Access / VPN / IP allowlist** no proxy reverso, mantendo o bind do container restrito quando possível.
3. **CI/CD (`.github/workflows/ci-tests.yml`):**
   - Incluir build e testes unitários, `bUnit` e integração do módulo `Backoffice` e do `Liturg.Backoffice`.
   - Garantir geração automática de `07-backoffice.idempotent.sql` e dos scripts atualizados `04-account.idempotent.sql` e `06-assistant.idempotent.sql`.

---

## Checklist de Conclusão (Definition of Done)

- [x] ADRs `0041`–`0044` documentados em `docs/adr/` (expandido até `0047`).
- [x] Excluir sessão do Assistente não altera histórico nem cota em `assistant.LlmUsageEvents`.
- [x] Token de usuário comum (`liturg-clients`) bloqueado (`401`/`403`) em todas as rotas `/api/v1/admin/*`.
- [x] Toda ação administrativa mutável exige motivo e registra `AdminAuditLog`.
- [x] Conteúdo textual de conversas de usuários não é exposto no Backoffice.
- [x] `Liturg.Backoffice` executa em container separado, sem acoplamento a `Liturg.Web`, `Infrastructure` ou EF Core.
- [x] Pipeline CI verde com scripts SQL idempotentes validados.
