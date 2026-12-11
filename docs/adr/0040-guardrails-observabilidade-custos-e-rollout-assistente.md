# ADR-0040: Guarda-corpos de segurança, observabilidade nativa, supressão de anúncios e estratégia de rollout do Assistente

## Status

Aceito (complementa [ADR-0032](0032-rag-fidelidade-doutrinaria-biblia-catecismo.md), [ADR-0034](0034-entitlements-assinaturas-e-provedores-pagamento.md), [ADR-0035](0035-streaming-http-sse-assistente.md), [ADR-0038](0038-orquestracao-rag-cotas-e-adaptador-chat.md) e [ADR-0039](0039-interface-assistente-navegacao-e-streaming-cliente.md))

## Contexto

Com a conclusão das Fases 0 a 4 do Assistente Bíblico e Catequético (`Liturg.Modules.Assistant`, `Liturg.Modules.Subscriptions` e interfaces compartilhadas `Liturg.UI.Razor` / `Liturg.Web` / `Liturg.Mobile`), a entrada em produção exige controles adicionais de segurança doutrinária, previsibilidade financeira, transparência na interface, governança de anúncios e confiabilidade de implantação:

1. **Proteção contra *prompt injection* antes do consumo de IA:** embora o *System Prompt* já delimite `<FONTES_OFICIAIS>` e `<PERGUNTA_USUARIO>`, entradas maliciosas que tentam quebrar delimitadores ou sobrescrever o papel do assistente ainda poderiam consumir embeddings e tokens do modelo gerador antes de serem recusadas.
2. **Observabilidade de latência, TTFT e custos sem vazar PII:** é necessário medir latência de retrieval, tempo até o primeiro token (TTFT), tokens de entrada/saída, custo estimado em USD e anomalias de consumo por assinante, sem registrar o texto das perguntas ou dados pessoais sensíveis nos logs e sem introduzir acoplamento a um fornecedor proprietário de APM.
3. **Remoção automática de anúncios para assinantes:** na versão Web, o Google AdSense é carregado quando o usuário aceita cookies opcionais (`liturg.cookieConsent = "analytics"`). Assinantes pagos não devem receber anúncios, mantendo também uma abstração pronta para futuro suporte a `AdMob` no cliente `.NET MAUI`.
4. **Migrations seguras e validação contínua no CI/CD:** o repositório precisa de um pipeline automatizado no GitHub Actions cobrindo testes unitários, `bUnit`, integração e geração de scripts SQL idempotentes dos schemas `subscriptions` e `assistant` antes do deploy do `Liturg.ApiHost`.

## Decisão

1. **Defesa em profundidade contra *prompt injection* no domínio (`PromptInjectionGuard`):**
   - Neutralizar delimitadores reservados (`<FONTES_OFICIAIS>`, `</PERGUNTA_USUARIO>`, `<SYSTEM>`, `<HISTORICO_RECENTE>`, `<PERGUNTA_ATUAL>`) em `AssistantPromptBuilder` ao montar prompts de geração e de reescrita de consulta.
   - Avaliar a pergunta sanitizada na Fase 1 (`StreamAssistantReplyQuery.PrepareAsync`) via `PromptInjectionGuard.Evaluate(...)`, retornando `Result.Failure` (`ChatErrors.PromptInjectionDetected`, `ErrorType.Validation` → `400 Bad Request` via `ProblemDetails`) antes de acionar embeddings ou `IChatClient`.
2. **Telemetria nativa .NET 10 (`System.Diagnostics.Metrics` + `[LoggerMessage]`) e estimativa de custos:**
   - Expor o `Meter` `"Liturg.Modules.Assistant"` (`AssistantTelemetry`) com contadores e histogramas para requisições por desfecho (`completed`, `abstention`, `rejected_injection`, `rejected_quota`, `rejected_subscription`, `provider_error`, `cancelled`), latência de retrieval (`ms`), TTFT (`ms`), duração total do stream (`ms`), tokens de entrada/saída, custo estimado (`USD`), bloqueios de guardrails e alertas de anomalia.
   - Calcular custo estimado e detectar anomalias (uso ≥ 80% da cota diária/mensal ou custo por requisição acima do limiar configurável) em regra pura de domínio (`AssistantCostEstimator`), com tarifas configuráveis exclusivamente via opções/ambiente (`Assistant:Ai:InputCostPerMillionTokensUsd` e `OutputCostPerMillionTokensUsd`).
   - Emitir logs estruturados via `[LoggerMessage]` contendo apenas identificadores técnicos (`UserId`, `SessionId`, métricas e códigos), nunca texto de perguntas, respostas ou credenciais.
   - Garantir fallback amigável via `Result<T>` / evento SSE `error` para provedor não configurado (`ChatErrors.ChatProviderNotConfigured`) e indisponibilidade/timeout (`ChatErrors.ChatProviderUnavailable`).
3. **Transparência pastoral e supressão automática de anúncios (`IAdSuppressionService`):**
   - Exibir o aviso discreto de transparência pastoral tanto no chat ativo (`AssistantScreen`) quanto no paywall (`AssistantPaywall`).
   - Introduzir `IAdSuppressionService` em `Liturg.Client.Shared`, sincronizado automaticamente no `AppShell` com `SubscriptionStateService.HasActiveAccess`.
   - Na Web (`Liturg.Web` / `Liturg.Web.Client`), persistir `localStorage["liturg.adsSuppressed"]` via `window.liturgAds.setSuppressed(...)` e impedir o carregamento de `adsbygoogle.js` no bootstrap de `App.razor` e em `cookie-notice.js` sempre que o usuário tiver assinatura ativa. No Mobile (`Liturg.Mobile`), registrar `NullAdSuppressionService` até eventual adoção de SDK nativo.
4. **CI/CD no GitHub Actions, migrations idempotentes e rollout gradual:**
   - Criar `.github/workflows/ci-tests.yml` executando build `Release`, testes unitários (`Liturg.Tests.Unit`), testes de UI (`Liturg.Tests.Ui`), testes de integração (`Liturg.Tests.Integration`) e geração/validação de scripts SQL idempotentes (`scripts/generate-migration-scripts.sh`).
   - Tornar a execução automática de migrations na subida do `Liturg.ApiHost` controlável via `Database:AutoMigrateOnStartup` (padrão `true` para manter compatibilidade local/Compose, configurável para `false` em ambientes com etapa dedicada de migration pré-deploy).
   - Documentar o protocolo de lançamento gradual (beta fechado em TestFlight, Google Play Internal Testing e Web, revisão de amostras reais e critérios de Go/No-Go) em `docs/assistant/rollout-checklist.md`.

## Consequências

- **Segurança e economia previsível:** tentativas explícitas de *prompt injection* são barradas com custo zero de IA e contrato HTTP padronizado (`400 ProblemDetails`).
- **Observabilidade pronta para produção sem lock-in:** qualquer coletor compatível com `System.Diagnostics.Metrics` (OpenTelemetry, Prometheus, Azure Monitor, `dotnet-counters`) consome imediatamente as métricas de latência, TTFT e custo.
- **Experiência coerente para assinantes:** assinantes navegam sem anúncios na Web desde a primeira carga após autenticação, sem quebrar o funcionamento offline nem a política de cookies.
- **Implantação segura:** scripts SQL idempotentes podem ser revisados e aplicados antes do rollout do container da API, reduzindo risco de indisponibilidade durante atualizações de schema.
