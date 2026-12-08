# Roadmap de Implementação — Assistente de IA Conversacional (LITURG)

> **Escopo:** Agente conversacional fundamentado na **Bíblia Católica Apostólica Romana** e no **Catecismo da Igreja Católica (CIC)** via **RAG (Retrieval-Augmented Generation)**, restrito exclusivamente a **assinantes pagos**.  
> **Stack & Arquitetura:** .NET 10, Monólito Modular, SQL Server, `Result<T>`, Repository Pattern, TDD (xUnit, Integration Tests, bUnit), Blazor (`Liturg.UI.Razor` / `Liturg.Web`) e .NET MAUI Blazor Hybrid (`Liturg.Mobile`), documentação viva com ADRs, `<summary>` e Scalar/OpenAPI.

---

## Visão Geral das Fases

| Fase | Nome | Foco Principal | Entregável Chave |
| :--- | :--- | :--- | :--- |
| **Fase 0** | Governança, ADRs e Contratos | Decisões arquiteturais, estrutura de pastas e regras de acesso | ADRs aprovados e esqueleto dos módulos na `Liturg.slnx` |
| **Fase 1** | Módulo de Assinaturas (`Subscriptions`) | Controle de planos pagos, entitlements e validação no servidor | `ISubscriptionAccessService` e endpoints/webhooks de assinatura |
| **Fase 2** | Pipeline de Ingestão e Base Vetorial (RAG) | Curadoria, chunking estruturado e indexação da Bíblia e do CIC | Base de conhecimento indexada no SQL Server com metadados |
| **Fase 3** | Módulo do Assistente (`Assistant` — Backend) | Orquestração RAG, citações obrigatórias, histórico e streaming | Endpoints REST/SSE protegidos por assinatura e rate limit |
| **Fase 4** | Interface Compartilhada e Clientes (`UI / Web / MAUI`) | Tela de chat, paywall para não assinantes e gestão de conectividade | Experiência completa nos temas *Pergaminho* e *Vigília* |
| **Fase 5** | Qualidade, Segurança, Observabilidade e Go-Live | Testes ponta a ponta, guarda-corpos doutrinários, custos e deploy | Suite TDD verde, dashboards de custo/latência e release |

---

## Fase 0 — Governança, ADRs e Estrutura na Solution

**Objetivo:** Estabelecer as decisões técnicas antes de escrever código de produção, respeitando o isolamento do Monólito Modular e a documentação viva do projeto.

### Tarefas Detalhadas
1. **Criação dos ADRs (Architecture Decision Records):**
   * **ADR-0032:** Adoção de RAG em vez de *fine-tuning* para fidelidade doutrinária à Bíblia Católica e ao Catecismo da Igreja Católica.
   * **ADR-0033:** Estratégia de armazenamento vetorial e busca semântica no **SQL Server** (tipos vetoriais nativos / índice de embeddings + busca híbrida por referência).
   * **ADR-0034:** Controle de acesso de assinantes (*Entitlements*) no backend e integração com provedores de pagamento (Lojas Mobile e/ou Web).
   * **ADR-0035:** Comunicação em tempo real via *Server-Sent Events (SSE)* / streaming HTTP entre `Liturg.ApiHost` e clientes Blazor/MAUI.
2. **Estruturação dos Novos Módulos em `src/Modules/`:**
   * `Liturg.Modules.Subscriptions.{Domain, Application, Infrastructure, Api}`
   * `Liturg.Modules.Assistant.{Domain, Application, Infrastructure, Api}`
   * Projetos de teste correspondentes em `tests/Unit/` e cobertura em `tests/Integration/` e `tests/Ui/`.
3. **Configuração de Contratos e Documentação:**
   * Configurar pacotes centralizados em `Directory.Packages.props` (`Microsoft.Extensions.AI`, SDK do provedor de LLM/Embeddings escolhido).
   * Garantir exigência de tags `<summary>` em todas as classes/interfaces públicas e exposição no **OpenAPI / Scalar**.

---

## Fase 1 — Módulo de Assinaturas e Controle de Acesso (`Liturg.Modules.Subscriptions`)

**Objetivo:** Garantir que apenas usuários autenticados com assinatura ativa consigam acessar o agente de IA, sem depender de validações frágeis apenas no cliente.

### Tarefas Detalhadas
1. **Domain (`Liturg.Modules.Subscriptions.Domain`):**
   * Entidade `Subscription` (`Id`, `UserId`, `PlanCode`, `Status` — `Active`, `GracePeriod`, `Expired`, `Canceled`, `Provider` — `GooglePlay`, `AppleAppStore`, `Stripe/Web`, `CurrentPeriodEndUtc`, `UpdatedAtUtc`).
   * Value Objects para validação de período e origem da compra (`ReceiptToken` / `ExternalSubscriptionId`).
   * Interface `ISubscriptionRepository` retornando contratos explícitos.
2. **Application (`Liturg.Modules.Subscriptions.Application`):**
   * Contrato público interno `ISubscriptionAccessService` com método `HasActiveSubscriptionAsync(Guid userId, CancellationToken ct)` retornando `Result<SubscriptionAccessDto>`.
   * Casos de uso com `Result<T>`:
     * `VerifyAndSyncStoreReceiptCommand` (validação de recibos Google Play / App Store).
     * `ProcessSubscriptionWebhookCommand` (atualização assíncrona de renovações, cancelamentos e estornos).
     * `GetCurrentSubscriptionQuery` (consulta de status pelo cliente).
3. **Infrastructure & Api:**
   * Persistência no SQL Server (schema dedicado `subscriptions`) com `IEntityTypeConfiguration<Subscription>` e migrations.
   * Endpoints REST para consulta de status e recebimento de webhooks seguros (validação de assinatura/assinatura HMAC).
   * Política de autorização / filtro de endpoint (`RequireActiveSubscription`) que retorna `403 Forbidden` padronizado via `ProblemDetails` quando o usuário não é assinante.
4. **TDD (Fase 1):**
   * Testes unitários de transição de estados da assinatura (ativo, período de carência, expirado).
   * Testes de integração validando bloqueio (`403`) e liberação (`200`) nos endpoints.

---

## Fase 2 — Pipeline de Ingestão e Base de Conhecimento (Bíblia + Catecismo)

**Objetivo:** Estruturar, validar e indexar os textos oficiais da Bíblia Católica Apostólica Romana e do Catecismo da Igreja Católica para recuperação precisa.

### Tarefas Detalhadas
1. **Curadoria e Licenciamento das Fontes:**
   * Validar direitos autorais e permissões de uso das traduções oficiais adotadas (Bíblia Católica completa, incluindo livros deuterocanônicos, e texto integral do Catecismo da Igreja Católica).
   * Padronizar arquivos-fonte estruturados (JSON/XML) com hierarquia completa.
2. **Estratégia de Chunking Semântico Estruturado:**
   * **Catecismo da Igreja Católica (CIC):**
     * Cada parágrafo numerado (`CIC § 1` a `§ 2865`) como unidade base, preservando contexto de *Parte*, *Seção*, *Capítulo* e *Artigo*.
     * Manter metadados: `SourceType = "CIC"`, `ParagraphNumber`, `SectionTitle`, `CanonicalReference` (ex.: `CIC, n. 1324`).
   * **Bíblia Católica Apostólica Romana:**
     * Agrupamento por perícopes ou janelas contíguas de versículos dentro do mesmo capítulo (ex.: 4 a 8 versículos com *overlap* de 1–2 versículos), **nunca quebrando versículos ao meio**.
     * Manter metadados: `SourceType = "Biblia"`, `Testament`, `BookName`, `BookAbbreviation`, `Chapter`, `VerseStart`, `VerseEnd`, `CanonicalReference` (ex.: `Jo 6,51-58`).
3. **Geração de Embeddings e Persistência no SQL Server:**
   * Modelo de domínio `KnowledgeChunk` no schema `assistant`.
   * Pipeline/ferramenta CLI ou job administrativo idempotente para gerar embeddings em lote (com controle de hash de conteúdo para evitar reprocessamento desnecessário).
   * Armazenamento do vetor de embedding no **SQL Server** + índices para busca vetorial e busca exata por referência (ex.: quando o usuário perguntar diretamente sobre *"CIC 1416"* ou *"Mateus 16,18"*).
4. **Avaliação de Qualidade da Recuperação (Retrieval Eval):**
   * Criar conjunto de 50+ perguntas teológicas, bíblicas e práticas do cotidiano católico para medir precisão do *Top-K* recuperado antes de ligar a geração de texto.

---

## Fase 3 — Módulo do Assistente Conversacional (`Liturg.Modules.Assistant`)

**Objetivo:** Implementar o núcleo conversacional com RAG, histórico de sessões, citação obrigatória das fontes, streaming e proteção de custos.

### Tarefas Detalhadas
1. **Domain (`Liturg.Modules.Assistant.Domain`):**
   * Agregado `ChatSession` (`Id`, `UserId`, `Title`, `CreatedAtUtc`, `LastMessageAtUtc`, coleção de mensagens).
   * Entidade `ChatMessage` (`Id`, `SessionId`, `Role` — `User` / `Assistant`, `Content`, `Citations`, `TokensUsed`, `CreatedAtUtc`).
   * Value Object `SourceCitation` (`SourceType`, `CanonicalReference`, `Excerpt`, `RelevanceScore`).
   * Interfaces `IChatSessionRepository` e `IKnowledgeSearchRepository`.
2. **Application (`Liturg.Modules.Assistant.Application`):**
   * **Orquestrador RAG (`AskAssistantCommand` / `StreamAssistantReplyQuery`):**
     1. Valida assinatura ativa via `ISubscriptionAccessService` (retorna `Result.Forbidden` se inativo).
     2. Sanitiza e valida tamanho da pergunta do usuário.
     3. Reescreve/expande a consulta considerando o histórico recente da sessão (ex.: perguntas de acompanhamento como *"E o que o Catecismo diz sobre isso?"*).
     4. Executa busca híbrida (semântica por embedding + correspondência exata de citação bíblica/CIC) trazendo os *Top-K* trechos.
     5. Monta o *System Prompt* com diretrizes estritas:
        * Responder com caridade, clareza e fidelidade à doutrina católica.
        * Fundamentar respostas **exclusivamente** nos trechos recuperados da Bíblia e do CIC.
        * Incluir citações explícitas no texto (ex.: `(cf. CIC, n. 2742; 1Ts 5,17)`).
        * Declarar explicitamente quando os trechos recuperados não forem suficientes para responder com segurança.
     6. Persiste pergunta, resposta e citações no SQL Server.
   * Casos de uso auxiliares: `ListUserSessionsQuery`, `GetSessionMessagesQuery`, `DeleteChatSessionCommand`.
3. **Infrastructure & Api (`Liturg.Modules.Assistant.Infrastructure` / `.Api`):**
   * Integração via `Microsoft.Extensions.AI` (`IChatClient` e `IEmbeddingGenerator`) para evitar acoplamento rígido a um único fornecedor.
   * **Rate Limiting & Quotas por Assinante:** limite de requisições por minuto e cota diária/mensal de mensagens ou tokens para previsibilidade financeira.
   * Endpoints REST + Streaming (SSE):
     * `POST /api/v1/assistant/sessions` (nova conversa)
     * `GET /api/v1/assistant/sessions` (histórico do usuário)
     * `GET /api/v1/assistant/sessions/{id}` (mensagens e citações)
     * `POST /api/v1/assistant/sessions/{id}/messages/stream` (envio com resposta em streaming)
     * `DELETE /api/v1/assistant/sessions/{id}` (exclusão de conversa)
4. **TDD (Fase 3):**
   * Testes unitários do montador de prompt, extração/formatação de citações (`SourceCitation`) e regras de cota.
   * Testes de integração simulando respostas do `IChatClient` (stub/fake), verificando persistência, streaming e retorno `429 Too Many Requests` / `403 Forbidden`.

---

## Fase 4 — Interface Compartilhada (`Liturg.UI.Razor`) e Clientes (`Web` e `MAUI`)

**Objetivo:** Entregar uma experiência contemplativa, fluida e fiel à identidade visual do **LITURG** (*Pergaminho* e *Vigília*), diferenciando claramente assinantes e não assinantes.

### Tarefas Detalhadas
1. **Fluxo para Não Assinantes (Paywall / Apresentação):**
   * Exibir apresentação sobria do **Assistente Bíblico e Catequético** (exemplos de perguntas, destaque para fontes oficiais: Bíblia Católica + Catecismo).
   * Botão de ação principal para iniciar assinatura (direcionando para compra nativa no `.NET MAUI` ou checkout web no `Liturg.Web`).
   * Bloqueio completo do input de envio quando `IsPremiumUser == false`.
2. **Interface de Conversa (`Assistente.razor` em `Liturg.UI.Razor`):**
   * **Identidade Visual:**
     * Tipografia *Cormorant Garamond* nos títulos e referências destacadas; *Plus Jakarta Sans* nas mensagens e controles, respeitando a escala tipográfica do usuário (`0.92`, `1.0`, `1.15`, `1.3`).
     * Bolhas de mensagem em superfícies *Pergaminho* (`#FDFBF6` / `#F5EFE3`) e *Vigília* (`#1E1916` / `#2B241F`), sem sombras pesadas e com bordas de `1 dp`.
   * **Cartões de Citação Expandíveis:**
     * Abaixo de cada resposta da IA, exibir pílulas/cartões clicáveis com as fontes citadas (ex.: `CIC § 1324`, `Jo 6,51`) que abrem o trecho correspondente recuperado para leitura imediata.
   * **Streaming Progressivo:**
     * Renderização incremental dos tokens recebidos via SSE, com indicador discreto de carregamento e opção de cancelar geração.
   * **Gestão de Histórico e Conectividade:**
     * Gaveta/lista de conversas anteriores com opção de criar nova sessão ou excluir histórico.
     * Como o assistente exige processamento na nuvem, exibir estado informativo claro quando o aparelho estiver em **Modo offline** (sem quebrar o restante do app offline).
3. **Integrações Específicas dos Hosts:**
   * **`Liturg.Mobile` (.NET MAUI Blazor Hybrid):** integração com billing nativo (Google Play Billing / StoreKit) e envio do token de compra para `Liturg.Modules.Subscriptions`.
   * **`Liturg.Web` (Blazor Web/PWA):** integração com checkout web e sincronização automática do status da conta.
4. **TDD de UI (`tests/Ui/Liturg.UI.Razor.Tests` com bUnit):**
   * Testar renderização do paywall para usuário gratuito vs. chat ativo para assinante.
   * Testar exibição de citações bíblicas/catequéticas, comportamento em modo offline e adaptação aos temas *Pergaminho* e *Vigília*.

---

## Fase 5 — Segurança, Observabilidade, Custos e Lançamento

**Objetivo:** Validar resiliência, segurança doutrinária e financeira, conformidade com as lojas e publicar em produção via GitHub Actions.

### Tarefas Detalhadas
1. **Guarda-Corpos (Guardrails) e Segurança:**
   * Proteção contra *prompt injection* (ignorar tentativas do usuário de alterar o papel do assistente ou pedir conteúdos fora do escopo).
   * Aviso discreto de transparência na interface: o assistente é uma ferramenta de apoio ao estudo da Bíblia e do Catecismo e não substitui direção espiritual ou acompanhamento pastoral presencial.
   * Remoção de anúncios (`AdMob` / `AdSense`) automaticamente para usuários com assinatura ativa.
2. **Observabilidade e Controle de Custos:**
   * Logs estruturados e métricas por requisição: latência do retrieval vetorial, tempo até o primeiro token (TTFT), tokens de entrada/saída e custo estimado por usuário.
   * Alertas de consumo anômalo e fallback amigável via `Result<T>` em caso de indisponibilidade do provedor de IA.
3. **CI/CD no GitHub Actions:**
   * Atualizar `ci-tests.yml` para executar testes unitários, integração e `bUnit` dos novos módulos.
   * Aplicar migrations dos schemas `subscriptions` e `assistant` no SQL Server de produção de forma segura antes do deploy do `Liturg.ApiHost`.
4. **Lançamento Gradual (Rollout):**
   * Liberar primeiro para grupo fechado de testadores (*beta* no TestFlight / Google Play Internal Testing e Web).
   * Revisar amostras reais de perguntas e citações antes da abertura geral para todos os assinantes.

---

## Checklist Rápido de Conclusão (Definition of Done)

- [ ] ADRs (`0032` a `0035`) documentados no repositório.
- [ ] Validação de assinatura ativa garantida no backend (`403 Forbidden` para não assinantes).
- [ ] Bíblia Católica (com deuterocanônicos) e Catecismo da Igreja Católica indexados com referências canônicas.
- [ ] Respostas do assistente exibem citações verificáveis e admitem ausência de base quando aplicável.
- [ ] Rate limiting e cotas por assinante ativos em produção.
- [ ] UI responsiva nos modos *Pergaminho* e *Vigília*, respeitando a escala tipográfica e sinalizando estado offline.
- [ ] Cobertura de testes unitários, integração e `bUnit` passando no pipeline CI.