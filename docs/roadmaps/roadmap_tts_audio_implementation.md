# Roadmap de Implementação — Narração em Áudio (TTS) para Liturgia Diária e Desafio Bíblico (LITURG)

> **Escopo:** Recurso exclusivo para **usuários assinantes** de narração em áudio de alta naturalidade (**ElevenLabs**, 1 voz principal) para a **Liturgia da Palavra** (`FirstReading`, `Psalm`, `SecondReading` quando houver e `Gospel`) e para os **1.301 capítulos do Desafio Bíblico**, com reprodução em playlist contínua, **cache global permanente em MinIO (S3)**, **Presigned URLs curtas**, **amostra fixa gratuita (15s)** para conversão no paywall, **player completo com reprodução em segundo plano** (Android/iOS) e **download offline no App Mobile (.NET MAUI)** com tolerância offline de 7 dias.  
> **Acesso:** Exclusivo para assinantes ativos (`SubscriptionPolicies.RequireActiveSubscription` → `403 Forbidden` / `SubscriptionErrors.InactiveSubscription`). Usuários gratuitos visualizam o player bloqueado com cadeado e podem ouvir uma amostra fixa pré-gravada de ~15s antes de abrir a tela de assinatura.  
> **Stack & Arquitetura:** .NET 10, Monólito Modular (`Liturg.slnx`), SQL Server 2025 (schema dedicado `audio`), MinIO (S3-compatible) em Docker atrás de reverse proxy, ElevenLabs TTS API, `Result<T>` / `ProblemDetails`, TDD (xUnit, Testcontainers e bUnit), Blazor Web/PWA (`Liturg.Web` + `Liturg.Web.Client`) e .NET MAUI Blazor Hybrid (`Liturg.Mobile` + `Liturg.Client.Device`), documentação viva com ADRs, `<summary>` em PT-BR e OpenAPI/Scalar.

---

## Visão Geral das Fases

| Fase | Nome | Foco Principal | Entregável Chave |
| :--- | :--- | :--- | :--- |
| **Fase 0** | Governança, ADRs, MinIO e Esqueleto do Módulo `Audio` | Decisões arquiteturais, container MinIO no Compose e 9º módulo na `Liturg.slnx` | ADRs `0055–0057`, MinIO no `docker-compose.prod.yml` e 4 projetos `Liturg.Modules.Audio.*` |
| **Fase 1** | Domínio, Normalizador Litúrgico, MinIO e ElevenLabs | Normalização de texto bíblico/litúrgico, cache determinístico, storage S3 e cliente TTS | Schema `audio`, `09-audio.idempotent.sql`, `LiturgicalTextNormalizer`, MinIO e ElevenLabs integrados |
| **Fase 2** | Geração Híbrida, APIs Pagas, Job Diário, CLI e Guardrails | Pré-geração diária da Liturgia, lazy single-flight da Bíblia, Presigned URLs e teto de custo | Endpoints `/api/v1/audio/*` protegidos, `BackgroundService` diário e CLI `prewarm-bible-audio` |
| **Fase 3** | Player Web/PWA e Paywall de Conversão | HTML5 `<audio>` via JS interop, playlist contínua, velocidade, ±15s e amostra gratuita | Experiência completa no Web/PWA em *Pergaminho* e *Vigília* com conversão para assinatura |
| **Fase 4** | Player Nativo em Segundo Plano e Offline (.NET MAUI) | `MediaSession` (Android), `AVAudioSession` (iOS), download privado e expiração de 7 dias | Áudio em tela bloqueada e modo offline seguro no Mobile com limpeza ao expirar |
| **Fase 5** | Backoffice, Qualidade, CI/CD e Rollout em Produção | Monitoramento de custo/cache, re-geração de faixas, 9 scripts SQL no CI e Go-Live | Painel de TTS no Backoffice, suíte TDD verde e `docs/audio/rollout-checklist.md` |

---

## Decisões de Produto e Arquitetura Consolidadas

- **Eficiência por compartilhamento global:** Tanto a **Liturgia Diária** (por `DateKey`) quanto o **Desafio Bíblico** (1.301 capítulos imutáveis com `CanonicalIndex` + `ContentHash`) são idênticos para todos os usuários. Cada faixa é sintetizada **uma única vez**, persistida no **MinIO** e reutilizada por todos os assinantes.
- **Motor TTS e voz:** **ElevenLabs** (atrás da abstração `ITextToSpeechProvider`) com **1 voz principal única** (masculina serena/litúrgica ou voz clonada própria), mantendo custo de créditos e espaço em disco no mínimo.
  - *Nota técnica:* avaliar `eleven_multilingual_v2` (máxima naturalidade) vs. `eleven_flash_v2_5` (metade do custo em créditos e menor latência) com a voz escolhida antes de congelar o `ModelId` em produção.
- **Escopo narrado:**
  - **Liturgia Diária:** Apenas **Liturgia da Palavra** — `FirstReading`, `Psalm`, `SecondReading` (quando houver) e `Gospel`, como faixas separadas em playlist contínua (reduz ~30–40% do volume de caracteres vs. incluir orações e meditação).
  - **Desafio Bíblico:** 1 faixa por capítulo (`BibleChapter`), tocadas em playlist contínua para os capítulos do dia no cronograma do usuário.
- **Estratégia híbrida de geração:**
  - **Liturgia Diária:** Pré-gerada automaticamente por um `BackgroundService` diário na madrugada (com fallback sob demanda seguro caso o job falhe ou outra data seja solicitada).
  - **Desafio Bíblico:** Gerado **sob demanda no 1º play** de um assinante (*first-paid-user-wins*) com lock *single-flight* para evitar chamadas duplicadas concorrentes, mais comando CLI para pré-aquecer os primeiros capítulos antes do lançamento.
- **Armazenamento e entrega:** **MinIO** atrás do reverse proxy (`media.<dominio>`) com bucket privado (`liturg-audio`). A API valida `SubscriptionPolicies.RequireActiveSubscription` e retorna **Presigned URLs curtas (10–15 min)** direto para o MinIO — zero streaming de bytes passando pela API .NET e suporte nativo a HTTP `Range` (seek/pular 15s).
- **Formato de áudio:** **MP3 mono 64–96 kbps** — compatibilidade universal em iOS, Android, Safari e Chrome (~0,5–0,7 MB/min; Bíblia inteira cabe em ~2,5–3 GB).
- **Paywall para gratuitos:** Botão/player visível com cadeado + **amostra fixa gratuita (~15s)** pré-gravada (custo zero recorrente) levando à tela de assinatura.
- **Offline e segundo plano:**
  - **Web/PWA:** Streaming online com playlist contínua, velocidade (`0.75x`–`1.5x`) e ±15s.
  - **Mobile (.NET MAUI):** Player completo com **reprodução em segundo plano e controles na tela bloqueada** + **download offline** no armazenamento privado do app (`FileSystem.AppDataDirectory`) indexado no SQLite (`Liturg.Client.Device`), validando assinatura localmente com **tolerância de 7 dias offline** (bloqueio e limpeza automática ao expirar).

---

## Fase 0 — Governança, ADRs, MinIO e Esqueleto do Módulo `Audio`

**Objetivo:** Formalizar as decisões arquiteturais em ADRs, provisionar o MinIO no ambiente Docker e criar o 9º módulo modular (`Audio`) respeitando as fronteiras da solution.

### Tarefas Detalhadas
1. **Criação dos ADRs em `docs/adr/`:**
   * **ADR-0055:** Criação do módulo `Audio` (`schema: audio`), abstração `ITextToSpeechProvider` (ElevenLabs), normalização de texto litúrgico/bíblico e chave de cache determinística.
   * **ADR-0056:** Armazenamento em MinIO (S3) com Presigned URLs curtas, controle de acesso via `SubscriptionPolicies.RequireActiveSubscription`, geração híbrida (job diário + lazy single-flight) e guardrails de custo.
   * **ADR-0057:** Player multiplataforma (HTML5/JS na Web, player nativo em segundo plano no .NET MAUI) e download offline seguro com janela de tolerância de 7 dias.
2. **Estruturação do novo módulo em `src/Modules/Audio/`:**
   * `Liturg.Modules.Audio.Domain`
   * `Liturg.Modules.Audio.Application`
   * `Liturg.Modules.Audio.Infrastructure`
   * `Liturg.Modules.Audio.Api`
   * Registrar os 4 projetos na `Liturg.slnx`, compor o módulo em `Liturg.ApiHost` e estender `ClientUiBoundaryTests` em `tests/Unit/Liturg.Tests.Unit/` para garantir que nenhum projeto cliente referencie `Liturg.Modules.Audio.Infrastructure`.
3. **Infraestrutura MinIO (`docker-compose.prod.yml` e `.env.example`):**
   * Adicionar o serviço `minio` (imagem oficial `minio/minio`) com volume persistente `liturg-prod-minio-data`, healthcheck (`/minio/health/live`) e console restrito à rede interna/loopback.
   * Configurar as variáveis de ambiente no `.env.example` e no `api` do [docker-compose.prod.yml](file:///home/rony/liturg/docker-compose.prod.yml):
     * `Audio__Minio__InternalEndpoint` (`http://minio:9000` para upload/head internos)
     * `Audio__Minio__PublicEndpoint` (`https://media.<dominio>` para emissão das Presigned URLs)
     * `Audio__Minio__AccessKey`, `Audio__Minio__SecretKey`, `Audio__Minio__BucketName` (`liturg-audio`)
     * `Audio__Minio__PresignedUrlTtlMinutes` (`15`)
     * `Audio__ElevenLabs__ApiKey`, `Audio__ElevenLabs__VoiceId`, `Audio__ElevenLabs__ModelId`, `Audio__ElevenLabs__OutputFormat` (`mp3_44100_64`)
     * `Audio__Limits__MaxOnDemandGenerationsPerUserPerDay` (`15`), `Audio__Limits__MonthlyCharacterBudget` (circuit breaker)
     * `Audio__DailyPrewarm__Enabled` (`true`), `Audio__DailyPrewarm__RunAtLocalTime` (`03:00`)
   * Documentar a regra de CORS no bucket `liturg-audio` para permitir `GET`/`HEAD` (com `Range`) a partir de `WEB_PUBLIC_URL`.

---

## Fase 1 — Domínio, Normalizador Litúrgico, MinIO e ElevenLabs

**Objetivo:** Construir o núcleo puro do módulo `Audio`, o motor de normalização de texto para narração natural em português, a persistência no schema `audio` e os adaptadores de MinIO e ElevenLabs.

### Tarefas Detalhadas
1. **Domain (`Liturg.Modules.Audio.Domain`):**
   * Entidade `AudioTrack`:
     * `Id` (`Guid`), `Scope` (`LiturgySection | BibleChapter | FreeSample`), `ResourceKey` (ex.: `liturgy:2026-12-29:gospel` ou `bible:chapter:1`), `ContentHash` (SHA-256), `VoiceId`, `ModelId`, `NormalizerVersion`, `ObjectKey` (caminho no MinIO), `MimeType` (`audio/mpeg`), `DurationSeconds` (`int?`), `FileSizeBytes` (`long`), `CharacterCount` (`int`), `Status` (`Generating | Ready | Failed`), `ErrorMessage`, `CreatedAtUtc`, `LastAccessedAtUtc`.
     * Índice único em `(ResourceKey, ContentHash, VoiceId, ModelId, NormalizerVersion)`.
   * Entidade `TtsUsageEvent` (ledger de custo/auditoria no padrão `assistant.LlmUsageEvents`):
     * `Id`, `UserId` (`Guid?`), `TriggerSource` (`DailyJob | OnDemand | CliPrewarm | BackofficeRegenerate`), `ResourceKey`, `Provider` (`ElevenLabs`), `ModelId`, `VoiceId`, `CharacterCount`, `EstimatedCostUsd`, `CacheHit` (`bool`), `CreatedAtUtc`.
   * **Normalizador puro (`LiturgicalTextNormalizer`):**
     * **Bíblia:** monta cabeçalho falado natural (ex.: *"Livro do Gênesis, capítulo 1."*), remove números de versículos embutidos, normaliza quebras de linha e pontuação para respiração natural.
     * **Liturgia da Palavra:** expande abreviações de referência (`Gn`, `1Cor`, `Sl`, `Mt`, etc.), anuncia a seção (ex.: *"Primeira Leitura."*, *"Salmo Responsorial."*, *"Evangelho."*) e formata o Salmo com o refrão no início e nas pausas apropriadas.
     * Calcula hash determinístico SHA-256 de `(NormalizedText + VoiceId + ModelId + NormalizerVersion)` para evitar qualquer regeneração desnecessária.
   * Contratos de domínio (`IAudioTrackRepository`, `ITtsUsageLedgerRepository`, `ITextToSpeechProvider`, `IAudioObjectStorage`, `IAudioGenerationLock`).
2. **Infrastructure (`Liturg.Modules.Audio.Infrastructure`):**
   * `AudioDbContext` com `HasDefaultSchema("audio")`, configurações `IEntityTypeConfiguration<T>` e migration inicial EF Core.
   * Atualizar `scripts/generate-migration-scripts.sh` para gerar `09-audio.idempotent.sql`.
   * `MinioAudioObjectStorage`: cliente S3-compatível (`AWSSDK.S3` com `ForcePathStyle = true` ou SDK oficial MinIO) com upload streaming (`PutObject`), verificação de existência, remoção e geração de **Presigned GET URL** usando o `PublicEndpoint` (evitando erro de assinatura SigV4 entre host interno e público).
   * `ElevenLabsTextToSpeechProvider`: `HttpClient` tipado chamando `POST /v1/text-to-speech/{voiceId}?output_format=mp3_44100_64` com retry exponencial para `429`/`5xx`, timeout controlado e cálculo de duração/tamanho do MP3 retornado.
   * `SqlAudioGenerationLock`: lock distribuído via SQL Server (`sp_getapplock` por chave determinística) garantindo *single-flight* mesmo sob múltiplas requisições simultâneas para o mesmo capítulo.
3. **TDD (Fase 1):**
   * Testes unitários exaustivos do `LiturgicalTextNormalizer` (remoção de versículos, expansão de abreviações bíblicas dos 73 livros, Salmo com refrão, estabilidade do hash).
   * Testes de integração (Testcontainers SQL Server + MinIO) validando persistência no schema `audio`, upload/download via Presigned URL e comportamento *single-flight* sob concorrência.

---

## Fase 2 — Geração Híbrida, APIs Pagas, Job Diário, CLI e Guardrails

**Objetivo:** Expor os endpoints protegidos por assinatura, automatizar a pré-geração diária da Liturgia da Palavra, implementar o fluxo sob demanda da Bíblia com travas de custo e oferecer comandos CLI de pré-aquecimento.

### Tarefas Detalhadas
1. **Integração limpa entre módulos (sem acoplamento de Infrastructure):**
   * Definir contratos de leitura enxutos (ou serviços de aplicação registrados via DI) para que `Audio.Application` obtenha:
     * As 4 seções da Liturgia da Palavra para uma `DateOnly` (a partir do módulo `Liturgy`).
     * Os versículos/metadados de um `BibleChapter` por `CanonicalIndex` ou de um `DayNumber` do ciclo ativo do usuário (a partir do módulo `Bible`).
2. **Application (`Liturg.Modules.Audio.Application`):**
   * `GetLiturgyWordAudioPlaylistQuery(DateOnly Date, Guid UserId)`:
     * Resolve `FirstReading`, `Psalm`, `SecondReading?` e `Gospel`.
     * Para cada seção: retorna do cache se `Ready`; se ausente, executa geração sob demanda sob `IAudioGenerationLock`, sobe ao MinIO, registra `TtsUsageEvent` e retorna a **Presigned URL** (15 min) + metadados (`TrackId`, `SectionKey`, `Title`, `DurationSeconds`, `FileSizeBytes`, `ExpiresAtUtc`).
   * `GetBibleChapterAudioQuery(int CanonicalIndex, Guid UserId)` e `GetBibleDayAudioPlaylistQuery(int DayNumber, Guid UserId)`:
     * Mesmo fluxo *cache-first + lazy single-flight*, retornando a playlist ordenada dos capítulos do dia.
   * `GetFreeVoiceSampleQuery()`:
     * Retorna URL pública (ou Presigned curta sem exigir assinatura) da amostra fixa pré-gravada de ~15s.
   * **Guardrails de custo:**
     * Verificação antes de chamar o ElevenLabs (apenas em *cache miss*):
       1. Cota diária de novas gerações por usuário (`MaxOnDemandGenerationsPerUserPerDay`) → retorna `429 Too Many Requests` se excedida.
       2. Orçamento mensal global de caracteres (`MonthlyCharacterBudget`) → circuit breaker retorna `503 Service Unavailable` amigável sem estourar a fatura.
3. **Job Diário (`DailyLiturgyAudioPrewarmWorker`):**
   * `BackgroundService` registrado no `Liturg.ApiHost` que executa na madrugada (`03:00` horário de Brasília):
     * Garante a carga da liturgia de `hoje` e `amanhã` (`D+1`), sintetiza as faixas ainda não cacheadas da Liturgia da Palavra e grava logs estruturados + `TtsUsageEvent` (`TriggerSource = DailyJob`).
     * Totalmente idempotente (reexecuções no mesmo dia dão 100% cache hit).
4. **CLI (`tools/Liturg.KnowledgeIngestor`):**
   * `prewarm-bible-audio --chapters 1-50 [--dry-run]` (ou `--days 1-15`): estima total de caracteres e custo aproximado no `--dry-run`; na execução real, pré-gera e envia ao MinIO os capítulos selecionados com controle de concorrência.
   * `upload-voice-sample --file <caminho.mp3>`: envia a amostra fixa gratuita de ~15s para o MinIO e registra/atualiza o registro `FreeSample` no banco.
5. **Api (`Liturg.Modules.Audio.Api`):**
   * `GET /api/v1/audio/amostra` (`AllowAnonymous`, `Cache-Control: public, max-age=3600`) — metadados e URL da amostra gratuita de 15s.
   * Grupo `/api/v1/audio` com `.RequireAuthorization(SubscriptionPolicies.RequireActiveSubscription)`, `.RequireRateLimiting("autenticado")` e `Cache-Control: no-store`:
     * `GET /api/v1/audio/liturgia/{data}` — playlist da Liturgia da Palavra com Presigned URLs.
     * `GET /api/v1/audio/biblia/capitulos/{canonicalIndex}` — faixa única de capítulo.
     * `GET /api/v1/audio/biblia/dias/{dayNumber}` — playlist dos capítulos do dia do desafio ativo.
   * Metadados OpenAPI/Scalar completos (`WithName`, `WithSummary`, `Produces<T>`, `ProducesProblem`).
6. **TDD (Fase 2):**
   * Testes de integração HTTP validando:
     * `401 Unauthorized` para usuário deslogado nas rotas pagas.
     * `403 Forbidden` (`SubscriptionErrors.InactiveSubscription`) para usuário logado sem assinatura ativa.
     * `200 OK` na `/api/v1/audio/amostra` para qualquer usuário.
     * `200 OK` com Presigned URLs válidas para assinante ativo, deduplicação em requisições concorrentes, rate limit de *cache miss* e circuit breaker de orçamento.

---

## Fase 3 — Player Web/PWA e Paywall de Conversão

**Objetivo:** Entregar o player completo na Web/PWA (`Liturg.Web` / `Liturg.Web.Client`) e os componentes compartilhados de UI/paywall em `Liturg.UI.Razor`, integrados às telas de Liturgia Diária e Desafio Bíblico.

### Tarefas Detalhadas
1. **Abstração de Player e Cliente HTTP (`Liturg.Client.Shared`):**
   * Criar `IAudioApiClient` para consumir `/api/v1/audio/*` (incluindo renovação automática de Presigned URL se o usuário pausar por mais de 15 minutos e retomar).
   * Criar `IAudioPlaybackService` e estado reativo `AudioPlayerState`:
     * `Playlist` (lista de faixas), `CurrentTrackIndex`, `IsPlaying`, `IsBuffering`, `PositionSeconds`, `DurationSeconds`, `PlaybackRate` (`0.75`, `1.0`, `1.25`, `1.5`), `IsSampleMode`.
     * Comandos: `LoadPlaylistAsync`, `PlayAsync`, `PauseAsync`, `SeekAsync`, `SkipRelativeAsync(±15)`, `NextTrackAsync`, `PreviousTrackAsync`, `SetPlaybackRateAsync`.
2. **Motor Web (`Liturg.Web.Client` + `liturgInterop.js`):**
   * Implementar `WebAudioPlaybackService` controlando um elemento HTML5 `<audio>` via JS interop (`DotNetObjectReference`), suportando:
     * Streaming progressivo via HTTP `Range` direto do MinIO.
     * Transição automática para a próxima faixa da playlist no evento `ended`.
     * Atualização de velocidade (`playbackRate`), seek e `MediaSession API` do navegador (quando suportado pelo browser).
3. **Componentes de UI e Paywall (`Liturg.UI.Razor`):**
   * **`AudioMiniPlayer.razor`:** barra discreta e contemplativa (fiel aos temas *Pergaminho* e *Vigília*, sem `#FFFFFF`/`#000000`) com título da faixa atual, play/pause, barra de progresso, ±15s, seletor de velocidade (`0.75x`–`1.5x`) e botão próxima/anterior.
   * **Integração na Liturgia Diária:** botão **"Ouvir Liturgia da Palavra"** no topo + indicador visual de qual leitura está sendo narrada no momento (com opção de tocar a partir de uma seção específica).
   * **Integração no Desafio Bíblico (`/biblia`):** botão **"Ouvir leitura de hoje"** na aba *Leitura de Hoje* (toca os capítulos do dia em sequência) + botão individual por capítulo.
   * **Experiência para usuário gratuito (Paywall):**
     * Exibe o botão de áudio com ícone de cadeado (*"Ouvir narração — Exclusivo Assinantes"*).
     * Ao clicar, abre modal/card elegante com botão **"Ouvir amostra (15s)"** (toca a amostra fixa) e CTA principal **"Assinar para ouvir completo"** levando ao fluxo de assinatura existente.
   * **Feedback de 1ª geração (Desafio Bíblico):** estado visual amigável (*"Preparando narração deste capítulo pela primeira vez..."*) caso o capítulo ainda esteja sendo sintetizado no ElevenLabs.
4. **TDD de UI (`tests/Ui/Liturg.Tests.Ui` com bUnit):**
   * Renderização do estado bloqueado + reprodução da amostra gratuita para não assinante.
   * Controles de playlist, velocidade, ±15s e avanço automático para assinante.
   * Conformidade visual nos temas *Pergaminho* e *Vigília*.

---

## Fase 4 — Player Nativo em Segundo Plano e Download Offline (.NET MAUI)

**Objetivo:** Entregar a experiência completa no App Mobile (`Liturg.Mobile` + `Liturg.Client.Device`) com reprodução em segundo plano, controles na tela bloqueada e download offline seguro com expiração de assinatura.

### Tarefas Detalhadas
1. **Player Nativo em Segundo Plano (`Liturg.Mobile`):**
   * Implementar `MauiNativeAudioPlaybackService` (implementando `IAudioPlaybackService`) usando player nativo (ex.: `CommunityToolkit.Maui.MediaElement` ou bridge nativo `ExoPlayer`/`Media3` no Android e `AVPlayer` no iOS):
     * **Android:** configurar `ForegroundService` (`FOREGROUND_SERVICE_MEDIA_PLAYBACK`), `MediaSession` e notificação persistente com título da leitura/capítulo, play/pause, ±15s e próxima/anterior na tela bloqueada e controles Bluetooth/carro.
     * **iOS:** ativar `UIBackgroundModes` (`audio`), configurar `AVAudioSessionCategory.Playback` e integrar `MPNowPlayingInfoCenter` + `MPRemoteCommandCenter` para controles na tela bloqueada e fones/CarPlay.
   * Suporte transparente a duas fontes: URL remota (Presigned URL do MinIO) ou arquivo local no `FileSystem.AppDataDirectory`.
2. **Download Offline Privado (`Liturg.Client.Device`):**
   * Criar tabela SQLite `offline_audio_tracks`:
     * `ResourceKey` (PK), `Scope`, `Title`, `LocalFileName`, `FileSizeBytes`, `DurationSeconds`, `DownloadedAtUtc`, `LastPlayedAtUtc`.
   * Criar `IOfflineAudioStore` / `OfflineAudioDownloadManager`:
     * Solicita a Presigned URL autenticada à API, baixa o MP3 via streaming com progresso para `FileSystem.AppDataDirectory/audio_cache/{hash}.mp3` (diretório privado do app, invisível na galeria e no gerenciador de arquivos).
     * Suporta download em lote de um dia da Liturgia da Palavra ou de um dia do Desafio Bíblico (e cancelamento/remoção).
3. **Controle de Expiração Offline (Tolerância de 7 Dias):**
   * Persistir localmente em `SecureStorage` (Keystore/Keychain) o último snapshot de assinatura verificado (`HasActiveSubscription`, `LastVerifiedAtUtc`, `SubscriptionExpiresAtUtc`), atualizado sempre que o app consulta `GET /assinaturas/atual` online.
   * Regra aplicada antes de iniciar qualquer reprodução offline:
     * Permitido se `HasActiveSubscription == true` **e** `(UtcNow - LastVerifiedAtUtc) <= 7 dias` **e** `(SubscriptionExpiresAtUtc == null || UtcNow <= SubscriptionExpiresAtUtc + 7 dias)`.
     * Se a assinatura constar como inativa na revalidação online (ou se exceder 7 dias sem revalidar), bloquear a reprodução offline, exibir aviso claro para renovar/reconectar e **remover automaticamente os arquivos baixados** de `audio_cache/`.
4. **UI de Downloads no Mobile (`Liturg.UI.Razor` / `Liturg.Client.Shared`):**
   * Exibir botão **"Baixar para ouvir offline"** (visível apenas no Mobile via capability flag `SupportsOfflineDownload`, mantendo a Web limpa apenas com streaming).
   * Seção discreta em `/conta` mostrando espaço ocupado pelos áudios baixados e botão *"Limpar downloads offline"*.
5. **Testes (Fase 4):**
   * Testes unitários da regra de tolerância de 7 dias, revogação por assinatura expirada e gerenciamento de espaço no `OfflineAudioStore`.
   * Roteiro de validação em dispositivo/emulador Android e iOS: tela bloqueada, troca de app, modo avião após download e limpeza automática ao revogar assinatura.

---

## Fase 5 — Backoffice, Qualidade, CI/CD e Rollout em Produção

**Objetivo:** Dar visibilidade operacional de custos e cache no Backoffice, atualizar o pipeline de CI/CD e executar um rollout seguro em produção.

### Tarefas Detalhadas
1. **Gestão Operacional no Backoffice (`Liturg.Modules.Audio.Api` + `Liturg.Backoffice`):**
   * Endpoints administrativos protegidos pela autenticação do Backoffice:
     * `GET /api/v1/backoffice/audio/metricas` — total de faixas cacheadas (Liturgia vs. Bíblia), caracteres sintetizados no mês, custo estimado ElevenLabs, taxa de *cache hit* e status da pré-geração do dia.
     * `POST /api/v1/backoffice/audio/regerar` — invalida e re-gera uma faixa específica (útil caso seja detectado algum erro de pronúncia ou atualização de texto).
     * `POST /api/v1/backoffice/audio/prewarm-liturgia` — dispara manualmente a pré-geração da Liturgia para uma data específica.
   * Nova página simples no `Liturg.Backoffice` consumindo esses endpoints.
2. **Validação da Suíte Completa & Pipeline CI (`.github/workflows/ci-tests.yml`):**
   * Executar e garantir 100% verde:
     * `dotnet build Liturg.slnx`
     * `dotnet test tests/Unit/Liturg.Tests.Unit/Liturg.Tests.Unit.csproj` (incluindo `ClientUiBoundaryTests`)
     * `dotnet test tests/Ui/Liturg.Tests.Ui/Liturg.Tests.Ui.csproj`
     * `dotnet test tests/Integration/Liturg.Tests.Integration/Liturg.Tests.Integration.csproj`
   * Atualizar o job *Generate Idempotent SQL Migration Scripts* no [ci-tests.yml](file:///home/rony/liturg/.github/workflows/ci-tests.yml) para validar os **9** arquivos `.idempotent.sql` (incluindo `09-audio.idempotent.sql`).
   * Garantir build `Release` de `Liturg.ApiHost`, `Liturg.Web`, `Liturg.Web.Client`, `Liturg.Backoffice` e `Liturg.Mobile`.
3. **Checklist de Rollout em Produção (`docs/audio/rollout-checklist.md`):**
   * Subir o container `minio` no [docker-compose.prod.yml](file:///home/rony/liturg/docker-compose.prod.yml), criar o bucket privado `liturg-audio` e configurar CORS para `WEB_PUBLIC_URL`.
   * Configurar o reverse proxy TLS para `media.<seu-dominio>` apontando para a porta `9000` do MinIO (mantendo a porta do console `9001` fechada externamente).
   * Preencher as credenciais do MinIO, `Audio__ElevenLabs__ApiKey`, `VoiceId`, `ModelId` e `MonthlyCharacterBudget` no `.env`.
   * Aplicar `09-audio.idempotent.sql` no SQL Server 2025 (quando `DATABASE_AUTO_MIGRATE=false`).
   * Publicar a amostra gratuita de 15s e pré-aquecer os primeiros dias do Desafio Bíblico:
     ```bash
     dotnet run --project tools/Liturg.KnowledgeIngestor -- upload-voice-sample --file ./sample-15s.mp3
     dotnet run --project tools/Liturg.KnowledgeIngestor -- prewarm-bible-audio --days 1-7 --dry-run
     dotnet run --project tools/Liturg.KnowledgeIngestor -- prewarm-bible-audio --days 1-7
     ```
   * **Smoke tests pós-deploy:**
     * Usuário gratuito vê cadeado, consegue ouvir a amostra de 15s e recebe `403` ao tentar chamar os endpoints protegidos.
     * Assinante ativo toca a Liturgia da Palavra (4 faixas contínuas, seek/Range e velocidade) e capítulos do Desafio Bíblico (validando 1º play lazy + 2º play instantâneo via cache).
     * Mobile Android/iOS: reprodução em tela bloqueada + download offline + reprodução em modo avião + bloqueio/limpeza ao expirar assinatura.
   * Atualizar o [README.md](file:///home/rony/liturg/README.md) com o 9º módulo (`Audio`), serviço `minio`, rotas `/api/v1/audio/*`, ADRs `0055–0057` e status do roadmap.
