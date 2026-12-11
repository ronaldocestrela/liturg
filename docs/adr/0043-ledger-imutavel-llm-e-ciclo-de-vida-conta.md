# ADR-0043: Ledger imutável de consumo de LLM (`assistant.LlmUsageEvents`) e evolução operacional de contas

## Status

Aceito (complementa [ADR-0017](0017-modulo-account.md), [ADR-0018](0018-identidade-jwt-e-dado-pessoal.md), [ADR-0038](0038-orquestracao-rag-cotas-e-adaptador-chat.md) e [ADR-0040](0040-guardrails-observabilidade-custos-e-rollout-assistente.md))

## Contexto

Com o avanço da plataforma LITURG para operação administrativa em Backoffice separado (`roadmap_backoffice_implementation.md`), duas lacunas estruturais precisavam ser resolvidas antes da exposição das APIs administrativas:

1. **Consumo de LLM acoplado à tabela mutável de mensagens (`assistant.chat_messages`):**
   - `SqlChatSessionRepository.GetUsageSummaryAsync` apurava cotas diária e mensal sobre `assistant.chat_messages`, cuja chave estrangeira para `assistant.chat_sessions` possui `ON DELETE CASCADE`.
   - Excluir uma conversa (`DELETE /api/v1/assistant/sessions/{id}`) removia as mensagens associadas, apagando o histórico de consumo e permitindo zerar a cota diária/mensal do assinante.
   - Além disso, `ChatMessageEntity` armazenava apenas `TokensUsed` (sem separar entrada, saída e embeddings; sem modelo, provedor, custo estimado em USD, latência de retrieval, TTFT, quantidade de hits, anomalias ou desfecho) e requisições rejeitadas (`rejected_injection`, `rejected_quota`, `rejected_subscription`, `provider_error`, `cancelled`) existiam apenas em telemetria efêmera.
2. **Contas sem metadados operacionais nem ciclo de vida de suspensão (`account.Users`):**
   - `UserEntity` persistia apenas `Id`, `Email`, `DisplayName` e `PasswordHash`, sem registro de criação (`CreatedAtUtc`), último login (`LastLoginAtUtc`), status operacional (`Status`, `SuspendedAtUtc`, `SuspensionReason`) ou papel (`Role`).
   - Não existia mecanismo uniforme para impedir o acesso (login, refresh token e requisições autenticadas) de contas suspensas nem operação de revogação global de todos os refresh tokens de um usuário.

## Decisão

1. **Ledger append-only `assistant.LlmUsageEvents`:**
   - Introduzir o agregado/entidade imutável `LlmUsageEvent` no módulo `Assistant` e o contrato `ILlmUsageEventRepository` na camada `Domain`, persistido em `assistant.LlmUsageEvents` **sem** chave estrangeira nem `ON DELETE CASCADE` para `assistant.chat_sessions` (`SessionId` opcional `Guid?`).
   - Registrar os campos `Id`, `OccurredAtUtc`, `UserId`, `SessionId`, `Provider`, `ChatModel`, `EmbeddingModel`, `InputTokens`, `OutputTokens`, `EmbeddingTokens`, `TotalTokens`, `EstimatedCostUsd` (`decimal(18,6)`), `RetrievalMs`, `TtftMs`, `TotalMs`, `HitsCount`, `Outcome`, `AnomalyFlags` e `ErrorCode`.
   - Criar índices SQL Server em `(OccurredAtUtc)`, `(UserId, OccurredAtUtc)` e `(Outcome, OccurredAtUtc)`.
   - Persistir um evento no ledger ao final de cada requisição no fluxo de `StreamAssistantReplyQuery` (tanto bloqueios na fase `PrepareAsync` quanto conclusões, abstenções, erros de provedor e cancelamentos na fase `StreamAsync`), sem jamais gravar conteúdo textual de perguntas ou respostas (LGPD).
   - Propagar `EmbeddingTokensUsed` a partir do bloco `usage` de `OpenAiCompatibleEmbeddingGenerator` via `SearchKnowledgeQuery` e suportar tarifa opcional `EmbeddingCostPerMillionTokensUsd` em `AssistantCostEstimator`.
2. **Migração do cálculo de cotas para o ledger:**
   - Migrar `SqlChatSessionRepository.GetUsageSummaryAsync` para consultar `assistant.LlmUsageEvents`.
   - Apenas desfechos que representam atendimento concluído (`completed` e `abstention`) contabilizam cota diária de mensagens e cota mensal de tokens; rejeições (`rejected_*`), `provider_error` e `cancelled` ficam registrados para auditoria e análise sem penalizar a cota do assinante.
   - Excluir uma sessão remove apenas `chat_sessions`/`chat_messages`, preservando integralmente o ledger e as cotas.
3. **Evolução operacional e ciclo de vida no módulo `Account`:**
   - Evoluir `AccountUser` e `UserEntity` com `CreatedAtUtc`, `LastLoginAtUtc`, `Status` (`Active`, `Suspended`), `SuspendedAtUtc`, `SuspensionReason` e `Role` (`User`, `Analyst`, `Support`, `Admin`), com valores padrão seguros na migration (`Status = 'Active'`, `Role = 'User'`, `CreatedAtUtc = SYSDATETIMEOFFSET()`).
   - Modelar transições de domínio puras (`Suspend`, `Reactivate`, `RecordLogin`, `WithRole`) retornando `Result<AccountUser>` e adicionar `UpdateLastLoginAsync`, `RevokeAllRefreshTokensAsync` e `GetAccountStatusAsync` em `IAccountRepository`.
   - Bloquear contas `Suspended` em `SignInWithPassword`, `SignInWithExternal`, `RefreshSession` (revogando globalmente os refresh tokens) e em todas as requisições autenticadas via `SuspendedAccountMiddleware` (executado após `UseAuthentication()` e antes de `UseAuthorization()` no `Liturg.ApiHost`), retornando `403 Forbidden` em `application/problem+json` (`code: "account.suspended"`, `errorType: "Forbidden"`).

## Consequências

- **Integridade de cotas e rastreabilidade financeira:** a exclusão de conversas pelo usuário deixa de impactar cotas ou métricas de custo/tokens; o histórico completo de desfechos fica disponível para as APIs analíticas do Backoffice (Fase 4).
- **Segurança operacional imediata:** suspender uma conta bloqueia imediatamente tanto novos logins/refresh quanto tokens JWT já emitidos ainda dentro do prazo de expiração, com contrato HTTP padronizado (`ProblemDetails`).
- **Baixo acoplamento entre módulos:** o enforcement de suspensão ocorre no pipeline HTTP do host via `IAccountRepository.GetAccountStatusAsync`, sem criar dependência direta dos módulos `Subscriptions` ou `Assistant` sobre `Account`.
