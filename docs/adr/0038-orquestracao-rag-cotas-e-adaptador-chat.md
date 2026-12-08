# ADR-0038: Orquestração RAG em duas fases (SSE), cotas por assinante e adaptador `/v1/chat/completions`

## Status

Aceito (complementa [ADR-0032](0032-rag-fidelidade-doutrinaria-biblia-catecismo.md), [ADR-0033](0033-armazenamento-vetorial-busca-hibrida-sqlserver.md), [ADR-0034](0034-entitlements-assinaturas-e-provedores-pagamento.md), [ADR-0035](0035-streaming-http-sse-assistente.md) e [ADR-0037](0037-pipeline-ingestao-cli-e-contrato-corpus-rag.md))

## Contexto

Na Fase 3 do Assistente Bíblico e Catequético (`Liturg.Modules.Assistant`), o backend passa a orquestrar sessões conversacionais, busca híbrida na Bíblia Católica e no Catecismo da Igreja Católica (CIC), geração de texto em streaming SSE via `Microsoft.Extensions.AI` (`IChatClient`) e persistência de histórico com citações auditáveis.

Quatro decisões operacionais e arquiteturais precisam ser fixadas antes da implementação:

1. **Tratamento de erros antes vs. durante o stream SSE:** a [ADR-0035](0035-streaming-http-sse-assistente.md) exige que falhas de autenticação (`401`), assinatura inativa (`403`), validação (`400`), sessão ausente (`404`) e cota/rate limit (`429`) retornem `ProblemDetails` antes de abrir a resposta `text/event-stream`.
2. **Comportamento *fail-closed* sem base recuperada:** quando a busca híbrida (`SearchKnowledgeQuery`) retorna zero trechos acima do limiar mínimo de similaridade (`HasSufficientGround == false`), invocar o LLM gerador geraria custo desnecessário e abriria margem para alucinação fora do corpus.
3. **Proteção financeira por assinante (rate limit + cotas):** além da limitação por minuto (rate limiting HTTP), é necessário limitar o consumo diário de mensagens e o volume mensal de tokens por usuário para previsibilidade de custos de inferência.
4. **Adaptador de geração agnóstico de fornecedor:** seguindo o mesmo princípio do `OpenAiCompatibleEmbeddingGenerator` ([ADR-0037](0037-pipeline-ingestao-cli-e-contrato-corpus-rag.md)), o módulo precisa de uma implementação concreta de `IChatClient` sem acoplar a solution a SDKs proprietários de um único fornecedor.

## Decisão

1. **Orquestração SSE em duas fases (`PrepareAsync` → `StreamAsync`):**
   - `StreamAssistantReplyQuery.PrepareAsync(...)` executa todas as verificações pré-stream retornando `Result<PreparedAssistantReply>`: assinatura ativa via `ISubscriptionAccessService` (defesa em profundidade além da política `RequireActiveSubscription`), validação/sanitização da pergunta, posse da sessão e verificação de cotas diária e mensal.
   - Somente quando `PrepareAsync` retorna sucesso o endpoint `POST /api/v1/assistant/sessions/{id}/messages/stream` define `Cache-Control: no-store` e `X-Accel-Buffering: no` e inicia `TypedResults.ServerSentEvents(...)` emitindo eventos nomeados `delta`, `citations`, `completed` e `error`.
   - Em cancelamento pelo cliente (`HttpContext.RequestAborted`) ou erro durante o stream, a resposta parcial **não é persistida** no histórico da sessão.
2. **Abstenção *fail-closed* determinística sem invocação do LLM:**
   - Quando `SearchKnowledgeQuery` retorna `HasSufficientGround == false`, o orquestrador emite diretamente a mensagem canônica de abstenção (em tom sóbrio e pastoral), persiste o turno com `TokensUsed = 0` e `Citations = []`, e encerra o stream sem chamar `IChatClient`.
3. **Cotas por assinante no schema `assistant` + política dedicada `"assistente"`:**
   - A tabela `assistant.chat_messages` armazena `UserId`, `Role`, `TokensUsed` e `CreatedAtUtc` com índice composto `(UserId, Role, CreatedAtUtc)`, permitindo consultar uso diário de mensagens e consumo mensal de tokens em tempo previsível.
   - Limites padrão configuráveis em `Assistant:Ai`: `50` mensagens/dia, `200.000` tokens/mês e `2.000` caracteres por pergunta; exceder qualquer cota retorna `Result` com `ErrorType.RateLimit` (`429 Too Many Requests` em `ProblemDetails`).
   - O `Liturg.ApiHost` registra a política de rate limiting `"assistente"` (padrão `15` requisições por minuto por usuário autenticado, configurável via `RateLimiting:AssistantPermitLimit`) aplicada ao endpoint de streaming.
4. **Adaptador `OpenAiCompatibleChatClient` sobre `IChatClient`:**
   - Implementar `OpenAiCompatibleChatClient` em `Liturg.Modules.Assistant.Infrastructure` sobre `HttpClient` tipado (TLS padrão), compatível com `/v1/chat/completions` (modo padrão e streaming SSE com `stream_options.include_usage = true`).
   - Permitir configuração independente de `ChatBaseUrl` / `ChatApiKey` (`ASSISTANT_AI_CHAT_BASE_URL` / `ASSISTANT_AI_CHAT_API_KEY`), com fallback opcional para `EmbeddingBaseUrl` / `EmbeddingApiKey` quando o mesmo provedor atender chat e embeddings.

## Consequências

- **Conformidade estrita com ADR-0032 e ADR-0035:** erros pré-stream sempre produzem `ProblemDetails` sem corromper o protocolo SSE, e consultas sem fundamento no corpus nunca consomem tokens de geração nem produzem alucinações.
- **Previsibilidade financeira:** a combinação de rate limit por minuto, cota diária de mensagens e cota mensal de tokens protege o orçamento de inferência sem introduzir dependências externas como Redis na v1.
- **Independência de fornecedor e alta testabilidade:** `IChatClient` pode apontar para OpenAI, Azure OpenAI, Gemini OpenAI-compat ou Ollama local, e é substituído por dublês determinísticos nos testes unitários e de integração.
