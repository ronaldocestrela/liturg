# LITURG

Aplicativo católico multiplataforma (**Web/PWA** e **Mobile Android/iOS**) de **liturgia diária**, **terços guiados**, **orações tradicionais**, **Desafio da Bíblia em 1 Ano**, **conta com conquistas e calendário devocional**, **assinaturas** e **Assistente Bíblico e Catequético com IA (RAG)**, construído em **.NET 10**.

A experiência devocional básica funciona **offline-first e sem login**; conta, sincronização multi-dispositivo, calendário/conquistas e o Assistente Bíblico e Catequético expandem o app com segurança e controle de acesso no servidor.

---

## Sumário

- [Fontes de verdade e documentação](#fontes-de-verdade-e-documentação)
- [Funcionalidades](#funcionalidades)
- [Arquitetura e stack](#arquitetura-e-stack)
- [Estrutura da solution](#estrutura-da-solution)
- [Módulos e endpoints da API](#módulos-e-endpoints-da-api)
- [Clientes (Web/PWA e Mobile MAUI)](#clientes-webpwa-e-mobile-maui)
- [Ferramentas CLI e scripts](#ferramentas-cli-e-scripts)
- [Como executar localmente](#como-executar-localmente)
- [Deploy em produção (Docker Compose)](#deploy-em-produção-docker-compose)
- [Testes e CI/CD](#testes-e-cicd)
- [Roteiros e entregas](#roteiros-e-entregas)
- [ADRs registrados](#adrs-registrados)
- [Contribuir](#contribuir)

---

## Fontes de verdade e documentação

| Documento | Descrição |
| --- | --- |
| [agents.md](agents.md) | Arquitetura, regras de engenharia, TDD e identidade visual |
| [docs/roadmaps/initial_roadmap.md](docs/roadmaps/initial_roadmap.md) | Roteiro inicial (fases 0–9) |
| [docs/roadmaps/roadmap-pwa-desempenho.md](docs/roadmaps/roadmap-pwa-desempenho.md) | Otimizações de PWA, fontes, cache e desempenho |
| [docs/roadmaps/roadmap_ai_assistent_implementation.md](docs/roadmaps/roadmap_ai_assistent_implementation.md) | Roteiro de implementação das assinaturas e do Assistente de IA (RAG) |
| [docs/roadmaps/roadmap_backoffice_implementation.md](docs/roadmaps/roadmap_backoffice_implementation.md) | Roteiro de implementação do Backoffice separado e governança de LLM |
| [docs/roadmaps/roadmap_bible_challenge_implementation.md](docs/roadmaps/roadmap_bible_challenge_implementation.md) | Roteiro de implementação do Desafio de Leitura da Bíblia em 1 Ano |
| [docs/roadmaps/roadmap_tts_audio_implementation.md](docs/roadmaps/roadmap_tts_audio_implementation.md) | Roteiro de implementação da Narração em Áudio (TTS) com ElevenLabs e MinIO |
| [docs/calendario-atividades-conta.md](docs/calendario-atividades-conta.md) | Especificação da aba Calendário e log de atividades devocionais |
| [docs/assistant/configuracao-agente-ia.md](docs/assistant/configuracao-agente-ia.md) | Guia prático de configuração do Assistente de IA (provedores, exemplos e troubleshooting) |
| [docs/assistant/corpus-curation.md](docs/assistant/corpus-curation.md) | Curadoria do corpus oficial (Bíblia Católica 73 livros + CIC 1–2865) |
| [docs/assistant/rollout-checklist.md](docs/assistant/rollout-checklist.md) | Checklist operacional de rollout do Assistente e migrações |
| [docs/backoffice/rollout-checklist.md](docs/backoffice/rollout-checklist.md) | Checklist operacional de Go-Live, proxy reverso e rollback do Backoffice |
| [docs/bible/rollout-checklist.md](docs/bible/rollout-checklist.md) | Checklist operacional de rollout, ingestão CLI e smoke tests do Desafio da Bíblia |
| [docs/audio/rollout-checklist.md](docs/audio/rollout-checklist.md) | Checklist operacional de rollout, MinIO/CORS, CLI e smoke tests da Narração em Áudio (TTS) |
| [docs/politica-de-privacidade.md](docs/politica-de-privacidade.md) | Política de Privacidade (exibida em `/privacidade`) |
| [docs/termos-de-servico.md](docs/termos-de-servico.md) | Termos de Serviço (exibidos em `/termos`) |
| [first_version/](first_version/) | Protótipo Android original (referência histórica de conteúdo; fora da solution) |

---

## Funcionalidades

- **Liturgia Diária:** busca leituras oficiais via API pública (timeout curto de 6s) com fallback automático para catálogo offline embutido, selo claro de origem (`CNBB • Atualizado` vs. `Modo offline`), cache em SQL Server no backend, `localStorage` no PWA e SQLite no Mobile.
- **Terços Guiados:** **Santo Terço** (73 passos, seleção automática dos mistérios do dia — Gozosos, Dolorosos, Gloriosos e Luminosos), **Terço da Divina Misericórdia** (60 passos) e **Terço de São José** (63 passos), com arco de contas visual, háptica opcional no mobile e persistência de progresso.
- **Orações Tradicionais:** catálogo versionado com 16 orações em 5 categorias (*Essenciais*, *Marianas*, *Eucarísticas*, *Manhã e Noite* e *Santos*), busca case-insensitive, favoritos e compartilhamento com assinatura `— Compartilhado via LITURG`.
- **Desafio da Bíblia em 1 Ano:** jornada gratuita de leitura integral da **Bíblia Católica Apostólica Romana** (**73 livros**, **1.301 capítulos**, **34.746 versículos**) em **365 dias** em ordem canônica, com distribuição balanceada por volume de versículos, data de início configurável, marcação por capítulo ou dia inteiro, recálculo de ritmo por compressão, histórico de ciclos, cache local inteligente (`localStorage` LRU no Web/PWA e SQLite no Mobile) e integração com o **Calendário Devocional** (`DESAFIO_BIBLIA`) e **Conquistas**.
- **Conta, Conquistas e Calendário Devocional:** cadastro/login por e-mail e senha ou login social (**Google**, **Microsoft** e **Apple**, exibidos dinamicamente conforme o `.env`), abas *Informações*, *Favoritos*, *Conquistas* (com modal celebrativo offline-first) e *Calendário* (log append-only de atividades devocionais), além de sincronização automática para os dados mais recentes no login.
- **Assinaturas e Controle de Acesso (Entitlements):** integração com **Stripe**, **Google Play** e **Apple App Store**, validação criptográfica de webhooks, verificação de recibos pós-compra, supressão de anúncios para assinantes e política de autorização `RequireActiveSubscription`.
- **Assistente Bíblico e Catequético (IA / RAG):** chat exclusivo para assinantes ativos, fundamentado exclusivamente na **Bíblia Católica** e no **Catecismo da Igreja Católica (CIC)** com busca vetorial/híbrida no SQL Server 2025, respostas progressivas via **Server-Sent Events (SSE)**, citações verificáveis, guardrails doutrinários, cotas diárias/mensais e observabilidade nativa de latência e custos.
- **Narração em Áudio (TTS):** recurso exclusivo para assinantes ativos com síntese via **ElevenLabs** e cache global permanente em **MinIO (S3)** para a **Liturgia da Palavra** (pré-gerada diariamente na madrugada) e os **1.301 capítulos do Desafio Bíblico** (geração sob demanda com lock *single-flight*), entrega por **Presigned URLs curtas**, amostra gratuita fixa (~15s) no paywall, player Web/PWA com velocidade e ±15s, player nativo em segundo plano com download offline (tolerância de 7 dias) no Mobile MAUI e painel operacional `/audio` no Backoffice.
- **Identidade Visual, PWA e SEO:** temas *Pergaminho*, *Vigília* e *Sistema*, 4 escalas de leitura (`0,92`, `1,0`, `1,15`, `1,3`), fontes WOFF2 latinas auto-hospedadas (*Cormorant Garamond* e *Plus Jakarta Sans*), compressão Brotli/Gzip, meta tags SSR de SEO, consentimento de cookies / Google AdSense (`ads.txt`) e páginas legais.

---

## Arquitetura e stack

| Camada | Tecnologia |
| --- | --- |
| **Backend** | Monólito modular em C# / **.NET 10** (`Liturg.slnx`) com 9 módulos: `Liturgy`, `Rosary`, `Prayers`, `Account`, `Subscriptions`, `Assistant`, `Backoffice`, `Bible` e `Audio` |
| **Host HTTP** | `Liturg.ApiHost` — Minimal APIs, OpenAPI nativo (`/openapi/v1.json`), **Scalar**, compressão Brotli/Gzip, CORS, Rate Limiting, JWT segregado e `/health` |
| **Persistência** | **SQL Server 2025** + EF Core, com isolamento por schemas (`liturgy`, `rosary`, `prayers`, `account`, `subscriptions`, `assistant`, `backoffice`, `bible`, `audio`), armazenamento vetorial nativo para RAG e **MinIO (S3)** para objetos MP3 |
| **IA & RAG** | `Microsoft.Extensions.AI` + adaptador HTTP compatível com `/v1/embeddings` e `/v1/chat/completions` (OpenAI, Azure OpenAI, Gemini OpenAI-compat ou Ollama) |
| **Frontend Web** | Blazor Web (`Liturg.Web`) + WebAssembly (`Liturg.Web.Client`) com suporte a PWA (`manifest.webmanifest`, `service-worker.js`) |
| **Backoffice Web** | Blazor Web independente (`Liturg.Backoffice`, `InteractiveServer`), container isolado e desacoplado do app público |
| **Frontend Mobile** | .NET MAUI Blazor Hybrid (`Liturg.Mobile` — Android/iOS) + SQLite local sem EF (`Liturg.Client.Device`) |
| **UI Compartilhada** | `Liturg.UI.Razor` (design system desacoplado de módulos) + `Liturg.Client.Shared` (páginas, estado, serviços HTTP e SSE) |
| **Testes** | xUnit (unitários, arquitetura e integração com **Testcontainers** + SQL Server), bUnit (`Liturg.Tests.Ui`) |
| **CI/CD** | GitHub Actions (`.github/workflows/ci-tests.yml`) com testes unitários, UI, integração e geração automática de scripts SQL idempotentes |

**Regras arquiteturais fundamentais:**

- **Clientes falam com o backend exclusivamente por HTTP** (ADR-0005); projetos de UI nunca referenciam camadas `Infrastructure` nem EF Core (garantido por testes de arquitetura).
- **Falhas previsíveis** usam `Result` / `Result<T>` (`Liturg.SharedKernel`) mapeadas de forma padronizada para `ProblemDetails` HTTP (ADR-0006, ADR-0036).
- **Decisões arquiteturais** são registradas em ADRs antes da implementação (`docs/adr/`).

---

## Estrutura da solution

```text
src/
  BuildingBlocks/
    Liturg.SharedKernel/            # Result<T>, ErrorType, mapa HTTP, IClock, LiturgicalColor, ReadingScale
  Modules/
    Liturgy/                        # Domain, Application, Infrastructure, Api (schema: liturgy)
    Rosary/                         # Domain, Application, Infrastructure, Api (schema: rosary)
    Prayers/                        # Domain, Application, Infrastructure, Api (schema: prayers)
    Account/                        # Domain, Application, Infrastructure, Api (schema: account)
    Subscriptions/                  # Domain, Application, Infrastructure, Api (schema: subscriptions)
    Assistant/                      # Domain, Application, Infrastructure, Api (schema: assistant)
    Backoffice/                     # Domain, Application, Infrastructure, Api (schema: backoffice)
    Bible/                          # Domain, Application, Infrastructure, Api (schema: bible)
    Audio/                          # Domain, Application, Infrastructure, Api (schema: audio — Liturg.Modules.Audio)
  Host/
    Liturg.ApiHost/                 # Composição dos 9 módulos, Scalar, CORS, Rate Limit, Auth, Migrations
  Client/
    Liturg.Backoffice/              # Backoffice administrativo separado (Blazor InteractiveServer)
    Liturg.UI.Razor/                # Biblioteca visual e componentes (sem acoplamento a módulos)
    Liturg.Client.Shared/           # Páginas, navegação, clientes HTTP/SSE e serviços de sincronização
    Liturg.Client.Device/           # Persistência local SQLite para o Mobile (Microsoft.Data.Sqlite)
    Liturg.Web/                     # Host ASP.NET Core (SSR SEO, páginas legais, /preview, proxy/WASM)
    Liturg.Web.Client/              # Cliente Blazor WebAssembly + PWA
    Liturg.Mobile/                  # App .NET MAUI Blazor Hybrid (Android/iOS)
tests/
  Unit/Liturg.Tests.Unit/           # Domínio, casos de uso, regras de arquitetura e TLS
  Ui/Liturg.Tests.Ui/               # Componentes e telas em bUnit
  Integration/Liturg.Tests.Integration/ # Testes HTTP ponta a ponta com SQL Server via Testcontainers
tools/
  Liturg.KnowledgeIngestor/         # CLI para validar, ingerir (RAG e texto bíblico) e avaliar o corpus
  ExportPwaAssets/                  # Scripts Python para ícones PWA e fontes WOFF2
scripts/
  generate-migration-scripts.sh     # Gera scripts SQL idempotentes dos 9 DbContexts
docs/
  adr/                              # ADRs 0001–0057
  assistant/                        # Curadoria de corpus, dataset de eval e checklist de rollout
  audio/                            # Checklist operacional de rollout, MinIO/CORS e CLI do módulo Audio
  backoffice/                       # Checklist de Go-Live, hardening de proxy e rollback do Backoffice
  bible/                            # Checklist operacional de rollout e ingestão do Desafio da Bíblia
  roadmaps/                         # Roteiros de evolução do projeto
```

---

## Módulos e endpoints da API

### Host operacional (`Liturg.ApiHost`)

- **Saúde:** `GET /health` (verifica disponibilidade do processo sem consultar o banco)
- **Documentação interativa:** **Scalar** na raiz do host (`/scalar/v1` / rota padrão) e especificação OpenAPI em `GET /openapi/v1.json`
- **Políticas de Rate Limit** (excesso retorna `429 Too Many Requests` em `ProblemDetails`):
  - `anonimo`: 60 req/min por IP (configurável via `RateLimiting:PermitLimit`)
  - `credencial`: 10 req/min por IP (rotas de cadastro, login e refresh)
  - `autenticado`: 60 req/min por usuário
  - `assistente`: 15 req/min por usuário (streaming de mensagens; configurável via `RateLimiting:AssistantPermitLimit`)
  - `webhook`: 60 req/min por IP (notificações de provedores de pagamento)

### 1. Liturgy (`schema: liturgy`)

| Método | Rota | Descrição |
| --- | --- | --- |
| `GET` | `/liturgia/{data}?atualizar=false` | Retorna a liturgia da data (`yyyy-MM-dd`) com `origin` (`AoVivo` ou `CatalogoOffline`). Falha externa cai automaticamente no catálogo embutido (nunca retorna 5xx por indisponibilidade externa). |

### 2. Rosary (`schema: rosary`)

| Método | Rota | Descrição |
| --- | --- | --- |
| `GET` | `/tercos/misterios/{data}` | Retorna o conjunto de mistérios marianos do dia. |
| `GET` | `/tercos/{tipo}/roteiro?data=yyyy-MM-dd&conjunto=GOZOSOS` | Retorna o roteiro completo para `SANTO_TERCO`, `DIVINA_MISERICORDIA` ou `SAO_JOSE`. |

### 3. Prayers (`schema: prayers`)

| Método | Rota | Descrição |
| --- | --- | --- |
| `GET` | `/oracoes?categoria=MARIANAS&busca=Salve` | Lista orações com filtros opcionais de categoria e busca textual. |
| `GET` | `/oracoes/{id}` | Obtém detalhes de uma oração específica (`404` se inexistente). |

### 4. Account (`schema: account`)

| Método | Rota | Acesso | Descrição |
| --- | --- | --- | --- |
| `POST` | `/conta/cadastro` | Público (`credencial`) | Cria conta com e-mail, senha e nome. |
| `POST` | `/conta/entrar` | Público (`credencial`) | Autentica e retorna JWT de acesso + refresh token. |
| `POST` | `/conta/atualizar-token` | Público (`credencial`) | Renova tokens de sessão. |
| `GET` | `/conta/provedores` | Público | Lista provedores sociais habilitados no servidor (`google`, `microsoft`, `apple`). |
| `POST` | `/conta/entrar/{provedor}` | Público (`credencial`) | Login/vinculação via provedor social. |
| `POST` | `/conta/sair` | Autenticado | Encerra a sessão atual. |
| `POST` | `/conta/senha` | Autenticado | Altera a senha da conta. |
| `GET` / `PUT` | `/conta/favoritos` | Autenticado | Consulta e sincroniza favoritos (versionado). |
| `GET` / `PUT` | `/conta/preferencias` | Autenticado | Consulta e sincroniza tema e escala de leitura. |
| `GET` / `PUT` | `/conta/terco/{tipo}/{conjunto}/progresso` | Autenticado | Sincroniza passo atual de um terço. |
| `GET` / `POST` | `/conta/terco/conclusoes` | Autenticado | Log append-only de terços concluídos (base das conquistas). |
| `GET` / `POST` | `/conta/atividades` | Autenticado | Log append-only de atividades devocionais (aba Calendário). |

### 5. Subscriptions (`schema: subscriptions`)

| Método | Rota | Acesso | Descrição |
| --- | --- | --- | --- |
| `GET` | `/assinaturas/atual` | Autenticado | Retorna estado do entitlement do usuário (para UI, paywall e ocultação de anúncios). |
| `POST` | `/assinaturas/recibos/verificar` | Autenticado | Valida recibo pós-compra no provedor (`stripe`, `google_play`, `apple`) e sincroniza acesso. |
| `GET` | `/assinaturas/acesso` | Assinante ativo | Valida a política `RequireActiveSubscription` (`200` ativo ou `403` inativo). |
| `POST` | `/assinaturas/webhooks/{provedor}` | Público (`webhook`) | Recebe eventos assíncronos com verificação obrigatória de assinatura criptográfica (HMAC/JWS) e processamento idempotente. |

### 6. Assistant (`schema: assistant`)

Todas as rotas exigem autenticação e assinatura ativa (`RequireActiveSubscription`):

| Método | Rota | Descrição |
| --- | --- | --- |
| `POST` | `/api/v1/assistant/sessions` | Cria uma nova sessão de conversa. |
| `GET` | `/api/v1/assistant/sessions` | Lista o histórico de conversas do assinante. |
| `GET` | `/api/v1/assistant/sessions/{id}` | Obtém mensagens e citações verificáveis de uma sessão. |
| `POST` | `/api/v1/assistant/sessions/{id}/messages/stream` | Envia pergunta e retorna stream **SSE** (`text/event-stream`) com eventos `delta`, `citations`, `completed` e `error`. Erros pré-stream (validação, assinatura, cota) retornam `ProblemDetails`. |
| `DELETE` | `/api/v1/assistant/sessions/{id}` | Remove a sessão e suas mensagens em cascata. |

### 7. Bible (`schema: bible`)

Todas as rotas exigem autenticação (`RequireAuthorization()`, política de rate limit `autenticado`); as rotas de progresso pessoal retornam `Cache-Control: no-store`:

| Método | Rota | Descrição |
| --- | --- | --- |
| `GET` | `/api/v1/biblia/desafio` | Retorna o estado consolidado do desafio ativo (ciclo, leitura do dia, ritmo, streak, progresso por livro/Testamento e histórico). |
| `POST` | `/api/v1/biblia/desafio/iniciar` | Inicia um novo ciclo balanceado de 365 dias para os 1.301 capítulos canônicos. |
| `POST` | `/api/v1/biblia/desafio/reiniciar` | Arquiva o ciclo ativo atual no histórico e inicia um novo ciclo atomicamente. |
| `GET` | `/api/v1/biblia/desafio/cronograma` | Lista os dias do plano atual com estado de conclusão de cada capítulo. |
| `GET` | `/api/v1/biblia/desafio/dias/{dayNumber}` | Retorna detalhes e texto integral dos capítulos de um dia específico do plano. |
| `PUT` | `/api/v1/biblia/desafio/capitulos/{canonicalIndex}` | Marca ou desmarca a conclusão de um capítulo específico (`1..1301`). |
| `POST` | `/api/v1/biblia/desafio/dias/{dayNumber}/concluir` | Conclui todos os capítulos pendentes de um dia em operação transacional. |
| `POST` | `/api/v1/biblia/desafio/recalcular` | Pré-visualiza (`previewOnly`) ou aplica a redistribuição por compressão dos capítulos restantes. |
| `GET` | `/api/v1/biblia/desafio/ciclos` | Lista o histórico de ciclos concluídos e arquivados da conta. |
| `GET` | `/api/v1/biblia/capitulos/{canonicalIndex}` | Retorna o texto imutável de um capítulo canônico com `Cache-Control: private, max-age=86400` e `ETag`. |

### 8. Audio (`schema: audio`)

| Método | Rota | Acesso | Descrição |
| --- | --- | --- | --- |
| `GET` | `/api/v1/audio/amostra` | Público (`anonimo`) | Retorna metadados e Presigned URL da amostra fixa gratuita (~15s) para o paywall (`Cache-Control: public, max-age=3600`). |
| `GET` | `/api/v1/audio/liturgia/{data}` | Assinante ativo (`autenticado`) | Retorna playlist da Liturgia da Palavra (`FirstReading`, `Psalm`, `SecondReading?`, `Gospel`) com Presigned URLs curtas (`Cache-Control: no-store`). |
| `GET` | `/api/v1/audio/biblia/capitulos/{canonicalIndex}` | Assinante ativo (`autenticado`) | Obtém ou sintetiza sob demanda (single-flight) a faixa MP3 de um capítulo canônico da Bíblia. |
| `GET` | `/api/v1/audio/biblia/dias/{dayNumber}` | Assinante ativo (`autenticado`) | Retorna a playlist ordenada dos capítulos de um dia do Desafio Bíblico ativo. |
| `GET` | `/api/v1/backoffice/audio/metricas` | Backoffice (`BackofficeRead`) | Métricas de faixas cacheadas, caracteres no mês, custo ElevenLabs, taxa de cache hit e status da pré-geração do dia. |
| `POST` | `/api/v1/backoffice/audio/regerar` | Backoffice (`BackofficeSupport`) | Invalida e re-gera uma faixa específica (`liturgy:yyyy-MM-dd:secao` ou `bible:chapter:N`). |
| `POST` | `/api/v1/backoffice/audio/prewarm-liturgia` | Backoffice (`BackofficeSupport`) | Dispara manualmente a pré-geração idempotente da Liturgia da Palavra para uma data. |

---

## Clientes (Web/PWA e Mobile MAUI)

Ambos os clientes compartilham telas e regras por meio de `Liturg.UI.Razor` e `Liturg.Client.Shared`.

### Rotas principais

- `/` e `/liturgia` — Liturgia de hoje
- `/liturgia/{Date}` — Liturgia de uma data específica (`yyyy-MM-dd`)
- `/tercos` e `/tercos/{Tipo}` — Hub e player guiado de terços
- `/oracoes` e `/oracoes/{Id}` — Lista, busca e detalhe de orações
- `/biblia` — Desafio da Bíblia em 1 Ano (leitura integrada, navegador de dias, progresso por livro e recálculo de ritmo)
- `/assistente` — Assistente Bíblico e Catequético (chat SSE + paywall para não assinantes)
- `/conta` — Perfil, login próprio/social, favoritos, conquistas e calendário devocional
- `/privacidade` e `/termos` — Documentos legais
- `/preview` — Pré-visualização estática da biblioteca visual (`Liturg.Web`, sem chamadas à API)

### Particularidades por plataforma

| Aspecto | Web / PWA (`Liturg.Web` + `Liturg.Web.Client`) | Mobile (`Liturg.Mobile` — MAUI Blazor Hybrid) |
| --- | --- | --- |
| **Persistência local** | `localStorage` (preferências, progresso do terço, favoritos, cache de liturgia ao vivo e cache LRU de capítulos da Bíblia) | SQLite em `FileSystem.AppDataDirectory/liturg.db` (`Liturg.Client.Device`, incluindo `bible_chapter_cache`) |
| **Callback OAuth social** | `${WEB_PUBLIC_URL}/conta-callback.html` | `liturg://auth/callback` |
| **Recursos nativos** | Service Worker (casca PWA), Web Share API, SSR SEO | Háptica ao avançar contas do terço, folha nativa de compartilhamento |
| **Endereço da API em Debug** | `Api:BaseUrl` em `appsettings.json` (padrão `http://localhost:5001`) | Android: `http://10.0.2.2:5001`; iOS: `http://127.0.0.1:5001` (bypass TLS restrito a `#if DEBUG`) |
| **Identificador** | — | `app.liturg` (título **LITURG**) |

---

## Ferramentas CLI e scripts

### Ingestor de Conhecimento RAG (`tools/Liturg.KnowledgeIngestor`)

CLI administrativo para validar, ingerir (com embeddings e idempotência) e avaliar a base de conhecimento da Bíblia Católica e do Catecismo (ADR-0037):

```bash
# Validar estrutura e completude dos arquivos JSON canônicos
dotnet run --project tools/Liturg.KnowledgeIngestor -- validate \
  --bible caminho/biblia.json --catechism caminho/catecismo.json

# Simular ou executar ingestão vetorial no SQL Server
dotnet run --project tools/Liturg.KnowledgeIngestor -- ingest \
  --bible caminho/biblia.json --catechism caminho/catecismo.json --dry-run

# Avaliar qualidade do retrieval com o dataset de referência
dotnet run --project tools/Liturg.KnowledgeIngestor -- eval \
  --dataset docs/assistant/retrieval-eval-dataset.json

# Simular ou executar ingestão do texto integral da Bíblia Católica (schema: bible)
dotnet run --project tools/Liturg.KnowledgeIngestor -- ingest-bible \
  --bible docs/data_fonts/biblia-catolica.json --dry-run
dotnet run --project tools/Liturg.KnowledgeIngestor -- ingest-bible \
  --bible docs/data_fonts/biblia-catolica.json

# Publicar amostra gratuita de voz (15s) e pré-aquecer áudios do Desafio Bíblico no MinIO
dotnet run --project tools/Liturg.KnowledgeIngestor -- upload-voice-sample --file ./sample-15s.mp3
dotnet run --project tools/Liturg.KnowledgeIngestor -- prewarm-bible-audio --days 1-7 --dry-run
dotnet run --project tools/Liturg.KnowledgeIngestor -- prewarm-bible-audio --days 1-7
```

Consulte [docs/assistant/corpus-curation.md](docs/assistant/corpus-curation.md) para o formato canônico do corpus, [docs/bible/rollout-checklist.md](docs/bible/rollout-checklist.md) para o procedimento operacional da Bíblia e [docs/audio/rollout-checklist.md](docs/audio/rollout-checklist.md) para o rollout de Áudio TTS.

### Scripts SQL idempotentes (`scripts/generate-migration-scripts.sh`)

Gera os scripts `.idempotent.sql` para todos os 9 `DbContext`s (`Liturgy`, `Rosary`, `Prayers`, `Account`, `Subscriptions`, `Assistant`, `Backoffice`, `Bible`, `Audio`) para aplicação controlada em produção (quando `DATABASE_AUTO_MIGRATE=false`):

```bash
dotnet build src/Host/Liturg.ApiHost/Liturg.ApiHost.csproj
./scripts/generate-migration-scripts.sh artifacts/migrations
```

### Ativos PWA e fontes (`tools/ExportPwaAssets`)

Scripts Python (`export_assets.py` e `export_fonts.py`) para regerar ícones do PWA e subsets WOFF2 latinos das fontes do projeto.

---

## Como executar localmente

### Pré-requisitos

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- **Docker** (para o SQL Server 2025 de desenvolvimento e testes de integração)
- *(Opcional)* Workload `maui-android` para compilar/executar o app Mobile e os testes de arquitetura

### 1. Subir o SQL Server 2025 de desenvolvimento

```bash
docker compose up -d
```

A connection string padrão em [src/Host/Liturg.ApiHost/appsettings.Development.json](src/Host/Liturg.ApiHost/appsettings.Development.json) já está alinhada ao container (`localhost,1433`, banco `Liturg`). As migrações são aplicadas automaticamente na subida do host.

### 2. Subir a API e o Web/PWA

Em terminais separados:

```bash
dotnet run --project src/Host/Liturg.ApiHost/Liturg.ApiHost.csproj
dotnet run --project src/Client/Liturg.Web/Liturg.Web.csproj
dotnet run --project src/Client/Liturg.Backoffice/Liturg.Backoffice.csproj
```

- **API:** `http://localhost:5001` (HTTPS `7134`) — OpenAPI em `/openapi/v1.json` e documentação interativa **Scalar**.
- **Web/PWA:** `http://localhost:5148/` (pré-visualização estática de componentes em `/preview`).
- **Backoffice:** `http://localhost:5250/` (HTTPS `7250`) — login administrativo, dashboard LLM, usuários 360° e auditoria.

### 3. Executar no Android (MAUI)

Com o `Liturg.ApiHost` em execução na porta `5001`:

```bash
dotnet build src/Client/Liturg.Mobile/Liturg.Mobile.csproj -f net10.0-android
dotnet build -t:Run -f net10.0-android src/Client/Liturg.Mobile/Liturg.Mobile.csproj
```

### Exemplos rápidos via `curl`

```bash
curl -s "http://localhost:5001/health"
curl -s "http://localhost:5001/liturgia/2026-12-01" | jq .origin
curl -s "http://localhost:5001/tercos/misterios/2026-12-03" | jq .mysterySet.id
curl -s "http://localhost:5001/tercos/SANTO_TERCO/roteiro?data=2026-12-03" | jq '.mysterySet.id, (.steps | length)'
curl -s "http://localhost:5001/oracoes?busca=Salve" | jq '.items[].id'
curl -s "http://localhost:5001/oracoes/pai_nosso" | jq .title

# Cadastro e autenticação
curl -s -X POST "http://localhost:5001/conta/cadastro" \
  -H "Content-Type: application/json" \
  -d '{"email":"devota@exemplo.org","password":"senha1234","displayName":"Devota"}' | jq .

TOKEN=$(curl -s -X POST "http://localhost:5001/conta/entrar" \
  -H "Content-Type: application/json" \
  -d '{"email":"devota@exemplo.org","password":"senha1234"}' | jq -r .accessToken)

curl -s "http://localhost:5001/conta/favoritos" -H "Authorization: Bearer $TOKEN" | jq .
```

---

## Deploy em produção (Docker Compose)

O repositório inclui [docker-compose.prod.yml](docker-compose.prod.yml) (SQL Server 2025, **MinIO**, `Liturg.ApiHost`, `Liturg.Web` e `Liturg.Backoffice`) e [.env.example](.env.example).

1. Crie o arquivo `.env` (mantido fora do Git):

```bash
cp .env.example .env
```

2. Preencha os grupos de variáveis no `.env`:
   - **Infraestrutura e segurança:** `MSSQL_SA_PASSWORD`, `JWT_SIGNING_KEY` (mín. 32 caracteres), `WEB_PUBLIC_URL`, `API_PUBLIC_BASE_URL`, `DATABASE_AUTO_MIGRATE`.
   - **Backoffice administrativo:** `BACKOFFICE_JWT_SIGNING_KEY` (independente de `JWT_SIGNING_KEY`), `BACKOFFICE_PUBLIC_URL`, `BACKOFFICE_BIND_ADDRESS` (padrão `127.0.0.1`), `BACKOFFICE_HTTP_PORT` (padrão `8082`) e `BACKOFFICE_ADMIN_SEED_*` para o primeiro provisionamento.
   - **Login social (opcional):** `GOOGLE_AUTH_ENABLED`, `MICROSOFT_AUTH_ENABLED`, `APPLE_AUTH_ENABLED` e respectivas credenciais.
   - **Assinaturas (opcional):** `SUBSCRIPTIONS_STRIPE_*`, `SUBSCRIPTIONS_GOOGLE_PLAY_*`, `SUBSCRIPTIONS_APPLE_*`.
   - **Assistente IA / RAG (opcional):** `ASSISTANT_AI_PROVIDER`, `ASSISTANT_AI_CHAT_*`, `ASSISTANT_AI_EMBEDDING_*`, `ASSISTANT_AI_MIN_SIMILARITY`, cotas (`ASSISTANT_QUOTA_*`) e parâmetros de custo/anomalia (`ASSISTANT_COST_*`, `ASSISTANT_ANOMALY_*`).
   - **Narração em Áudio TTS & MinIO (opcional):** `AUDIO_MINIO_*` (endpoint interno/público, credenciais, bucket `liturg-audio`, TTL de Presigned URL), `AUDIO_ELEVENLABS_*` (API key, voz, modelo, formato MP3), `AUDIO_LIMITS_*` e `AUDIO_DAILY_PREWARM_*`.

3. Construa e suba os serviços:

```bash
docker compose --env-file .env -f docker-compose.prod.yml up -d --build
```

### Teste local via Docker Compose

Para testar toda a stack localmente com [docker-compose.prod.yml](docker-compose.prod.yml) na mesma máquina (sem proxy reverso TLS), ajuste as URLs públicas no `.env` para `localhost`:

```env
WEB_PUBLIC_URL=http://localhost:8080
API_PUBLIC_BASE_URL=http://localhost:8081
BACKOFFICE_PUBLIC_URL=http://localhost:8082
BACKOFFICE_API_BASE_URL=http://api:8080

AUDIO_MINIO_INTERNAL_ENDPOINT=http://minio:9000
AUDIO_MINIO_PUBLIC_ENDPOINT=http://localhost:9000
```

- `AUDIO_MINIO_INTERNAL_ENDPOINT` permanece `http://minio:9000` (comunicação interna da API na rede Docker), enquanto `AUDIO_MINIO_PUBLIC_ENDPOINT=http://localhost:9000` faz com que as **Presigned GET URLs** sejam assinadas (SigV4) para a porta exposta no host e acessíveis pelo navegador.
- Para testar a partir de outro dispositivo na rede local (ex.: celular), defina `MINIO_API_BIND_ADDRESS=0.0.0.0` e `AUDIO_MINIO_PUBLIC_ENDPOINT=http://<IP_DA_SUA_MAQUINA>:9000` para manter o header `Host` compatível com a assinatura SigV4.

> **Nota:** `API_PUBLIC_BASE_URL` é embutida no build da imagem `web`; ao alterá-la, reconstrua com `--build`. Para os procedimentos completos de produção, consulte [docs/assistant/rollout-checklist.md](docs/assistant/rollout-checklist.md), [docs/backoffice/rollout-checklist.md](docs/backoffice/rollout-checklist.md) e [docs/audio/rollout-checklist.md](docs/audio/rollout-checklist.md).

---

## Testes e CI/CD

### Executando localmente

```bash
# Compilar toda a solution
dotnet build Liturg.slnx

# Executar toda a suíte
dotnet test Liturg.slnx

# Ou por categoria
dotnet test tests/Unit/Liturg.Tests.Unit/Liturg.Tests.Unit.csproj
dotnet test tests/Ui/Liturg.Tests.Ui/Liturg.Tests.Ui.csproj
dotnet test tests/Integration/Liturg.Tests.Integration/Liturg.Tests.Integration.csproj
```

- **Integração:** sobe SQL Server automaticamente via [Testcontainers](https://dotnet.testcontainers.org/) (requer Docker em execução; gateways externos de liturgia, provedores sociais, pagamento e LLM são substituídos por doubles no CI).
- **Arquitetura e segurança:** testes validam fronteiras de UI (`ClientUiBoundaryTests`), ausência de cores hex proibidas no design system e restrição de bypass TLS apenas a `#if DEBUG`.
- **Nota sobre MAUI:** `Liturg.Tests.Unit` compila `Liturg.Mobile` (Android) para o teste de fronteira de UI; garanta o workload `maui-android` instalado (`dotnet workload install maui-android --temp-dir ~/.cache/dotnet-workload-temp` no Linux caso `/tmp` seja `tmpfs` com pouco espaço).

### Pipeline CI (`.github/workflows/ci-tests.yml`)

Disparado em push para `main` / `feat/**` e pull requests para `main`, com quatro jobs:
1. **Build, Unit & UI Tests** (instala `maui-android`, roda `Liturg.Tests.Unit`, `Liturg.Tests.Ui`, valida build em `Release` de `Liturg.ApiHost`, `Liturg.Web`, `Liturg.Web.Client` e `Liturg.Mobile`, e valida publish em `Release` de `Liturg.Backoffice`).
2. **Integration Tests** (roda `Liturg.Tests.Integration` em `Release` com SQL Server).
3. **Generate Idempotent SQL Migration Scripts** (executa `scripts/generate-migration-scripts.sh`, verifica os 9 arquivos `.idempotent.sql` e publica o artefato `liturg-sql-migrations`).
4. **Validate Production Compose & Backoffice Docker Image** (valida `docker-compose.prod.yml` e compila `src/Client/Liturg.Backoffice/Dockerfile`).

---

## Roteiros e entregas

### Roteiro inicial ([initial_roadmap.md](docs/roadmaps/initial_roadmap.md))

| Fase | Nome | Status |
| --- | --- | --- |
| 0 | Fundação da solution, fronteiras e ADRs iniciais | **Concluída** |
| 1 | `Liturg.SharedKernel` (`Result<T>`, cores, datas, mapa HTTP) | **Concluída** |
| 2 | Módulo `Liturgy` (API CNBB, cache SQL, fallback offline) | **Concluída** |
| 3 | Módulo `Rosary` (3 terços, mistérios do dia, progresso) | **Concluída** |
| 4 | Módulo `Prayers` (16 orações, 5 categorias, busca) | **Concluída** |
| 5 | `Liturg.ApiHost` (Scalar, OpenAPI, CORS, rate limit, health) | **Concluída** |
| 6 | Biblioteca visual (`Liturg.UI.Razor`, temas, bUnit, `/preview`) | **Concluída** |
| 7 | Web e PWA (`Liturg.Web` + `Liturg.Web.Client`) | **Concluída** |
| 8 | Mobile MAUI (`Liturg.Mobile`, `Liturg.Client.Shared`, SQLite) | **Concluída** |
| 9 | Conta e sincronização (`Account`, JWT, provedores sociais) | **Concluída** |

### Evoluções de produto e PWA ([roadmap-pwa-desempenho.md](docs/roadmaps/roadmap-pwa-desempenho.md))

- Cache da liturgia ao vivo no `localStorage`, globalização invariante no WASM, compressão Brotli/Gzip, fontes WOFF2 auto-hospedadas e meta tags SSR de SEO.
- Página dedicada `/conta` com abas *Informações*, *Favoritos*, *Conquistas* (com modal celebrativo) e *Calendário* devocional; sincronização automática mais recente no login; login social condicionado por `.env`; páginas legais (`/privacidade`, `/termos`) e integração Google AdSense com consentimento de cookies.

### Assinaturas e Assistente de IA ([roadmap_ai_assistent_implementation.md](docs/roadmaps/roadmap_ai_assistent_implementation.md))

| Fase | Nome | Status |
| --- | --- | --- |
| 0 | Fundação arquitetural (ADRs 0032–0036, novos módulos e pacotes) | **Concluída** |
| 1 | Módulo `Subscriptions` (entitlements, recibos, webhooks, política) | **Concluída** |
| 2 | Pipeline de ingestão CLI (`Liturg.KnowledgeIngestor`) e base RAG | **Concluída** |
| 3 | Módulo `Assistant` (orquestração RAG, SSE, cotas, histórico) | **Concluída** |
| 4 | Interface compartilhada do Assistente (`Web` e `MAUI`) | **Concluída** |
| 5 | Guardrails, observabilidade, custos, supressão de anúncios e rollout | **Concluída** |

### Backoffice Separado ([roadmap_backoffice_implementation.md](docs/roadmaps/roadmap_backoffice_implementation.md))

| Fase | Nome | Status |
| --- | --- | --- |
| 0 | Governança, ADRs e estrutura na solution (`Backoffice` + `Liturg.Backoffice`) | **Concluída** |
| 1 | Ledger imutável de LLM (`assistant.LlmUsageEvents`) e ciclo de vida de contas | **Concluída** |
| 2 | Segurança administrativa, RBAC (`BackofficeBearer`) e auditoria (`AdminAuditLogs`) | **Concluída** |
| 3 | APIs de gestão de usuários, assinaturas, cotas e auditoria (`/api/v1/admin/*`) | **Concluída** |
| 4 | APIs analíticas de consumo, custos, anomalias e exportação CSV de LLM | **Concluída** |
| 5 | Aplicação web separada (`Liturg.Backoffice`, Blazor `InteractiveServer` + `bUnit`) | **Concluída** |
| 6 | Infraestrutura separada (Docker/Compose), endurecimento, CI/CD e Go-Live | **Concluída** |

### Desafio da Bíblia em 1 Ano ([roadmap_bible_challenge_implementation.md](docs/roadmaps/roadmap_bible_challenge_implementation.md))

| Fase | Nome | Status |
| --- | --- | --- |
| 0 | Governança, ADRs (`0052–0054`), cânon compartilhado e estrutura do módulo `Bible` | **Concluída** |
| 1 | Texto bíblico (`schema: bible`), algoritmo de balanceamento por versículos e CLI `ingest-bible` | **Concluída** |
| 2 | Domínio do desafio (`BibleChallengeCycle`), compressão de ritmo e APIs `/api/v1/biblia/*` | **Concluída** |
| 3 | Integração com Calendário Devocional (`DESAFIO_BIBLIA`) e Conquistas em `/conta` | **Concluída** |
| 4 | Interface `/biblia`, navegação e cache local inteligente (PWA LRU / Mobile SQLite) | **Concluída** |
| 5 | Qualidade, segurança, CI/CD (8 scripts SQL + builds `Release`) e checklist de rollout | **Concluída** |

### Narração em Áudio TTS ([roadmap_tts_audio_implementation.md](docs/roadmaps/roadmap_tts_audio_implementation.md))

| Fase | Nome | Status |
| --- | --- | --- |
| 0 | Governança, ADRs (`0055–0057`), MinIO no Compose e esqueleto do módulo `Audio` | **Concluída** |
| 1 | Domínio (`AudioTrack`, `TtsUsageEvent`), `LiturgicalTextNormalizer`, MinIO S3 e ElevenLabs | **Concluída** |
| 2 | Geração híbrida, APIs pagas `/api/v1/audio/*`, job diário, CLI (`prewarm-bible-audio`, `upload-voice-sample`) e guardrails | **Concluída** |
| 3 | Player Web/PWA, playlist contínua, velocidade, ±15s e paywall com amostra gratuita de 15s | **Concluída** |
| 4 | Player nativo em segundo plano (`MediaSession` / `AVAudioSession`) e download offline seguro (tolerância 7 dias) no .NET MAUI | **Concluída** |
| 5 | Painel operacional `/audio` no Backoffice, qualidade, CI/CD (9 scripts SQL + builds `Release`) e checklist de rollout | **Concluída** |

---

## ADRs registrados

| # | Decisão |
| --- | --- |
| [0001](docs/adr/0001-nome-publico-liturg.md) | Nome público LITURG e assinatura de compartilhamento |
| [0002](docs/adr/0002-monolito-modular.md) | Monólito modular e isolamento por schemas SQL |
| [0003](docs/adr/0003-liturgia-online-com-fallback.md) | Liturgia online com timeout curto e fallback para catálogo embutido |
| [0004](docs/adr/0004-catalogos-versionados.md) | Catálogos offline como conteúdo versionado no repositório |
| [0005](docs/adr/0005-clientes-somente-http.md) | Clientes falam com o backend somente por HTTP |
| [0006](docs/adr/0006-mapa-http-no-shared-kernel.md) | Mapa HTTP de `ErrorType` no SharedKernel |
| [0007](docs/adr/0007-tempo-liturgico-aproximado-fallback.md) | Tempo litúrgico aproximado apenas para o catálogo offline |
| [0008](docs/adr/0008-modulo-liturgy-catalogo-portas-cache.md) | Catálogo de liturgia em records C#, portas e cache |
| [0009](docs/adr/0009-modulo-rosary-catalogo-e-roteiro.md) | Catálogo de terço em records C#, roteiro e progresso como domínio |
| [0010](docs/adr/0010-modulo-prayers-catalogo.md) | Catálogo de orações em records C# e porta no domínio |
| [0011](docs/adr/0011-persistencia-inicial-cache-liturgia.md) | Persistência inicial e cache da liturgia no SQL Server |
| [0012](docs/adr/0012-contrato-operacional-apihost.md) | Contrato operacional do `Liturg.ApiHost` (Scalar, CORS, health, rate limit) |
| [0013](docs/adr/0013-biblioteca-visual-sem-modulos.md) | Biblioteca visual `Liturg.UI.Razor` sem acoplamento aos módulos |
| [0014](docs/adr/0014-web-pwa-host-e-client-wasm.md) | Host `Liturg.Web` e cliente `Liturg.Web.Client` (WebAssembly) |
| [0015](docs/adr/0015-web-client-referencia-domain-offline.md) | Catálogo offline no `Liturg.Web.Client` via Domain |
| [0016](docs/adr/0016-mobile-shared-client-sqlite.md) | Mobile com biblioteca compartilhada, SQLite e selo do cache ao vivo |
| [0017](docs/adr/0017-modulo-account.md) | Módulo `Account` e schema `account` |
| [0018](docs/adr/0018-identidade-jwt-e-dado-pessoal.md) | Identidade, JWT, provedores sociais e dado pessoal |
| [0019](docs/adr/0019-sincronizacao-versionada.md) | Sincronização versionada e histórico de conclusões |
| [0020](docs/adr/0020-liturgia-ao-vivo-localstorage.md) | Liturgia ao vivo no `localStorage` do PWA |
| [0021](docs/adr/0021-wasm-globalizacao-invariante.md) | Globalização invariante no `Liturg.Web.Client` |
| [0022](docs/adr/0022-compressao-e-cache-http-liturgia.md) | Compressão e `Cache-Control` HTTP na liturgia |
| [0023](docs/adr/0023-fontes-woff2-latin.md) | Fontes WOFF2 latinas auto-hospedadas no PWA |
| [0024](docs/adr/0024-meta-tags-seo-ssr-sem-prerender.md) | Meta tags de SEO e compartilhamento social no SSR sem prerender WASM |
| [0025](docs/adr/0025-pagina-conta-e-navegacao.md) | Página dedicada de Conta na navegação principal |
| [0026](docs/adr/0026-login-social-conta-web-mobile.md) | Login social (Google, Microsoft e Apple) em `/conta` para Web e Mobile |
| [0027](docs/adr/0027-abas-conta-favoritos-conquistas.md) | Navegação por abas na página de Conta (Informações, Favoritos e Conquistas) |
| [0028](docs/adr/0028-modal-celebracao-conquistas.md) | Modal de celebração de conquistas devocionais offline-first |
| [0029](docs/adr/0029-sincronizacao-automatica-mais-recente-no-login.md) | Sincronização automática para os dados mais recentes no login |
| [0030](docs/adr/0030-exibicao-condicional-login-social-por-env.md) | Exibição condicional de botões de login social conforme `.env` |
| [0031](docs/adr/0031-aba-calendario-e-atividades-devocionais.md) | Aba Calendário em `/conta` e log append-only de atividades devocionais |
| [0032](docs/adr/0032-rag-fidelidade-doutrinaria-biblia-catecismo.md) | Adoção de RAG para fidelidade doutrinária à Bíblia Católica e ao Catecismo |
| [0033](docs/adr/0033-armazenamento-vetorial-busca-hibrida-sqlserver.md) | Armazenamento vetorial nativo e busca híbrida no SQL Server 2025 |
| [0034](docs/adr/0034-entitlements-assinaturas-e-provedores-pagamento.md) | Controle de acesso de assinantes (*Entitlements*) e provedores de pagamento |
| [0035](docs/adr/0035-streaming-http-sse-assistente.md) | Comunicação em tempo real via Server-Sent Events (SSE) no Assistente |
| [0036](docs/adr/0036-extensao-error-type-forbidden-unauthorized.md) | Extensão de `ErrorType` com `Unauthorized` (401) e `Forbidden` (403) |
| [0037](docs/adr/0037-pipeline-ingestao-cli-e-contrato-corpus-rag.md) | Pipeline de ingestão CLI, contrato canônico de corpus e avaliação de retrieval |
| [0038](docs/adr/0038-orquestracao-rag-cotas-e-adaptador-chat.md) | Orquestração RAG em duas fases (SSE), cotas por assinante e adaptador `/v1/chat/completions` |
| [0039](docs/adr/0039-interface-assistente-navegacao-e-streaming-cliente.md) | Interface compartilhada do Assistente, navegação principal e transporte SSE nos clientes |
| [0040](docs/adr/0040-guardrails-observabilidade-custos-e-rollout-assistente.md) | Guarda-corpos de segurança, observabilidade nativa, supressão de anúncios e rollout do Assistente |
| [0041](docs/adr/0041-modulo-backoffice-e-isolamento.md) | Módulo `Backoffice`, schema dedicado e isolamento inter-módulos |
| [0042](docs/adr/0042-seguranca-administrativa-rbac-e-auditoria.md) | Segurança administrativa, RBAC (`BackofficeBearer`), bootstrap e auditoria imutável |
| [0043](docs/adr/0043-ledger-imutavel-llm-e-ciclo-de-vida-conta.md) | Ledger imutável de consumo de LLM (`LlmUsageEvents`) e ciclo de vida de conta |
| [0044](docs/adr/0044-privacidade-lgpd-e-gestao-administrativa.md) | Privacidade (LGPD) e APIs de gestão administrativa 360° |
| [0045](docs/adr/0045-apis-analiticas-custos-anomalias-llm.md) | APIs analíticas de consumo, custos, anomalias e exportação CSV de LLM |
| [0046](docs/adr/0046-aplicacao-web-separada-backoffice.md) | Aplicação web separada `Liturg.Backoffice` (`InteractiveServer`) |
| [0047](docs/adr/0047-infraestrutura-isolada-cicd-golive-backoffice.md) | Infraestrutura isolada, endurecimento de rede, CI/CD e Go-Live do Backoffice |
| [0052](docs/adr/0052-modulo-bible-canon-compartilhado-e-ingestao-cli.md) | Módulo `Liturg.Modules.Bible`, cânon católico compartilhado e ingestão CLI |
| [0053](docs/adr/0053-dominio-desafio-biblia-balanceamento-e-ciclos.md) | Domínio do Desafio da Bíblia, balanceamento por versículos, compressão e ciclos |
| [0054](docs/adr/0054-experiencia-biblia-cache-local-e-integracao-conta.md) | Experiência `/biblia`, cache local inteligente e integração com Conta |
| [0055](docs/adr/0055-modulo-audio-tts-normalizador-e-cache-deterministico.md) | Módulo `Audio` (`schema: audio`), abstração `ITextToSpeechProvider` (ElevenLabs) e cache determinístico |
| [0056](docs/adr/0056-armazenamento-minio-presigned-urls-geracao-hibrida-e-guardrails.md) | Armazenamento em MinIO (S3) com Presigned URLs curtas, geração híbrida e guardrails de custo |
| [0057](docs/adr/0057-player-audio-multiplataforma-e-download-offline-7-dias.md) | Player multiplataforma em segundo plano e download offline com janela de tolerância de 7 dias |

---

## Contribuir

Siga as diretrizes de [agents.md](agents.md):

- Desenvolvimento guiado por testes (**TDD**).
- `Result` / `Result<T>` para erros de domínio e aplicação.
- Tags `<summary>` em português em todos os contratos públicos (documentados no OpenAPI / Scalar).
- Novo **ADR** em `docs/adr/` antes de qualquer decisão arquitetural relevante.
- Respeitar estritamente as fronteiras de módulos e de clientes (UI nunca referencia `Infrastructure` ou EF Core).
