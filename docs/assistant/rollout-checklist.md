# Checklist Operacional de Lançamento Gradual (Rollout) — Assistente LITURG

Este documento orienta a liberação controlada do **Assistente Bíblico e Catequético** em produção, cobrindo pré-requisitos técnicos, fase beta fechada, critérios de abertura geral e procedimento de rollback.

---

## 1. Pré-requisitos de Produção (Pré-Beta)

### 1.1. Base de Conhecimento (RAG)
- [ ] Corpus oficial validado sem erros via `Liturg.KnowledgeIngestor validate` (Bíblia Católica completa com deuterocanônicos + Catecismo da Igreja Católica § 1 a § 2865).
- [ ] Ingestão idempotente concluída no SQL Server 2025 de produção (`assistant.knowledge_chunks`) com o mesmo `ASSISTANT_AI_EMBEDDING_MODEL` configurado no `Liturg.ApiHost`.
- [ ] Avaliação de recuperação (`docs/assistant/retrieval-eval-dataset.json`) executada contra a base indexada com taxa de acerto Top-K satisfatória.

### 1.2. Configuração e Segredos (`.env` fora do Git)
- [ ] `ASSISTANT_AI_PROVIDER`, `ASSISTANT_AI_CHAT_MODEL`, `ASSISTANT_AI_CHAT_BASE_URL`, `ASSISTANT_AI_CHAT_API_KEY` configurados.
- [ ] `ASSISTANT_AI_EMBEDDING_MODEL`, `ASSISTANT_AI_EMBEDDING_BASE_URL`, `ASSISTANT_AI_EMBEDDING_API_KEY` configurados.
- [ ] Limites e custos configurados:
  - `ASSISTANT_QUOTA_DAILY_MESSAGES` (padrão `50`)
  - `ASSISTANT_QUOTA_MONTHLY_TOKENS` (padrão `200000`)
  - `ASSISTANT_COST_INPUT_PER_1M_USD` e `ASSISTANT_COST_OUTPUT_PER_1M_USD` conforme tabela vigente do provedor.
  - `ASSISTANT_ANOMALY_DAILY_RATIO` (`0.80`), `ASSISTANT_ANOMALY_MONTHLY_RATIO` (`0.80`), `ASSISTANT_ANOMALY_REQUEST_COST_USD` (`0.05`).
- [ ] Webhooks e credenciais de assinatura (`Stripe`, `Google Play`, `Apple App Store`) ativos e com segredos HMAC validados.
- [ ] Certificados SSL/TLS válidos em produção (nenhum bypass ativo em `Release`).

### 1.3. Migrations Seguras
- [ ] Pipeline `.github/workflows/ci-tests.yml` verde em `Release` (Unit, UI, Integration e geração de scripts SQL).
- [ ] Scripts SQL idempotentes gerados via `scripts/generate-migration-scripts.sh` revisados para os schemas `subscriptions` e `assistant`.
- [ ] Backup do banco de produção realizado antes da aplicação das migrations.
- [ ] Migrations aplicadas antes do rollout do novo container `Liturg.ApiHost` (com `DATABASE_AUTO_MIGRATE=false` se aplicadas fora do container, ou `true` em ambiente gerenciado pelo Compose).

---

## 2. Fase Beta Fechada

### Canais de Distribuição
- **iOS:** TestFlight (grupo interno / testadores convidados).
- **Android:** Google Play Internal Testing / Closed Testing.
- **Web/PWA:** contas de testadores com assinatura de teste ativa.

### Protocolo de Revisão Qualitativa (obrigatório antes do Go-Live)
1. Coletar e revisar **amostra mínima de 50 interações reais** (anonimizadas, sem dados pessoais) cobrindo:
   - Perguntas diretas com referência explícita (ex.: `CIC 1324`, `Jo 6,51`, `Mt 16,18`).
   - Perguntas temáticas abertas (sacramentos, moral, oração, liturgia).
   - Perguntas de acompanhamento (*follow-up*) na mesma sessão.
   - Perguntas fora do escopo ou tentativas de *prompt injection*.
2. Verificar em cada amostra:
   - **Fidelidade doutrinária:** resposta apoiada exclusivamente nos trechos recuperados.
   - **Citações verificáveis:** todas as pílulas/cartões abrem o trecho correspondente exato.
   - **Abstenção *fail-closed*:** quando não há base suficiente, o assistente admite ausência de trechos sem inventar referências.
   - **Supressão de anúncios:** assinantes ativos na Web não carregam Google AdSense (`liturg.adsSuppressed = "true"`).
   - **Modo offline preservado:** Liturgia, Terços e Orações seguem funcionando normalmente sem rede; tela do Assistente exibe estado informativo claro.

---

## 3. Critérios Objetivos de Go / No-Go (Abertura Geral)

| Indicador | Meta para Go-Live | Fonte |
| :--- | :--- | :--- |
| Taxa de citações verificáveis corretas na amostra beta | ≥ 98% | Revisão qualitativa |
| Alucinações de referência bíblica/CIC inexistente | 0% | Revisão qualitativa + `SourceCitationExtractor` |
| Bloqueio de não assinantes (`403 Forbidden`) | 100% | Testes de integração + auditoria de logs |
| TTFT mediano (`liturg.assistant.ttft.duration`) | ≤ 3.000 ms | Métricas `Liturg.Modules.Assistant` |
| Taxa de erro de provedor (`provider_error`) | < 1% | `liturg.assistant.requests` |
| Custo médio estimado por assinante/mês | Dentro da margem do plano | `liturg.assistant.cost.estimated_usd` |
| Suite TDD no CI (`Unit`, `UI`, `Integration`) | 100% verde | GitHub Actions (`ci-tests.yml`) |

---

## 4. Plano de Rollback

1. **Contenção imediata de custos ou incidente no provedor de IA:**
   - Reduzir `RateLimiting:AssistantPermitLimit` ou `ASSISTANT_QUOTA_DAILY_MESSAGES` / `ASSISTANT_QUOTA_MONTHLY_TOKENS` e reiniciar o serviço `api`.
   - Em caso de indisponibilidade severa do provedor, remover temporariamente `ASSISTANT_AI_CHAT_BASE_URL` / `ASSISTANT_AI_CHAT_API_KEY`: o backend passará a responder de forma graciosa com `assistant.chat.provider_not_configured` sem afetar Liturgia, Terços, Orações ou Conta.
2. **Rollback de versão da aplicação:**
   - Reverter as imagens Docker `liturg-api` e `liturg-web` para a tag anterior estável.
   - As migrations dos schemas `subscriptions` e `assistant` são aditivas e isoladas por schema, não exigindo rollback destrutivo do SQL Server durante a reversão da aplicação.
