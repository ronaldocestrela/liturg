# Checklist Operacional de Rollout — Narração em Áudio (TTS) para Liturgia e Desafio Bíblico (LITURG)

Este documento orienta a publicação segura da **Narração em Áudio (TTS)** (`Liturg.Modules.Audio`, rotas `/api/v1/audio/*`, `/api/v1/backoffice/audio/*`, painel `/audio` no Backoffice, armazenamento **MinIO** e síntese **ElevenLabs**) em produção, cobrindo infraestrutura S3/CORS, migrations SQL idempotentes, CLI de pré-aquecimento, smoke tests pós-deploy, critérios de Go/No-Go e plano de rollback.

---

## 1. Pré-requisitos de Produção

- [ ] Pipeline `.github/workflows/ci-tests.yml` 100% verde em `Release`:
  - `unit-and-ui-tests` (incluindo `AudioGovernanceAndInfraTests`, `ClientUiBoundaryTests`, `ModuleStructureAndIsolationTests`, testes de UI Web/Mobile/Backoffice e build `Release` de `Liturg.ApiHost`, `Liturg.Web`, `Liturg.Web.Client`, `Liturg.Backoffice` e `Liturg.Mobile`).
  - `integration-tests` (incluindo `SqlAudioPersistenceAndLockTests`, `MinioAudioObjectStorageTests`, `AudioEndpointsTests` e `AudioBackofficeEndpointsTests` contra SQL Server via Testcontainers).
  - `migration-scripts` validando os **9** arquivos `.idempotent.sql` (incluindo `09-audio.idempotent.sql`).
  - `docker-validation` validando `docker-compose.prod.yml` (incluindo serviço `minio`) e a imagem `Liturg.Backoffice`.
- [ ] Backup completo do banco de dados SQL Server 2025 realizado antes da aplicação de migrations.
- [ ] Certificados SSL/TLS válidos emitidos para a API, Web, Backoffice e subdomínio de mídia (`https://media.<seu-dominio>`), sem nenhum bypass de certificado em `Release`.
- [ ] Conta ElevenLabs ativa com chave de API dedicada, voz principal selecionada (`AUDIO_ELEVENLABS_VOICE_ID`), modelo validado (`eleven_multilingual_v2` ou `eleven_flash_v2_5`) e teto mensal configurado (`AUDIO_LIMITS_MONTHLY_CHARACTER_BUDGET`).

---

## 2. Provisionamento do MinIO, CORS e Reverse Proxy TLS

- [ ] Preencher no `.env` de produção (fora do Git) as variáveis obrigatórias do módulo `Audio`:
  - `AUDIO_MINIO_INTERNAL_ENDPOINT=http://minio:9000`
  - `AUDIO_MINIO_PUBLIC_ENDPOINT=https://media.<seu-dominio>`
  - `AUDIO_MINIO_ACCESS_KEY` e `AUDIO_MINIO_SECRET_KEY` (credenciais fortes e exclusivas)
  - `AUDIO_MINIO_BUCKET_NAME=liturg-audio`
  - `AUDIO_MINIO_PRESIGNED_URL_TTL_MINUTES=15`
  - `AUDIO_ELEVENLABS_API_KEY`, `AUDIO_ELEVENLABS_VOICE_ID`, `AUDIO_ELEVENLABS_MODEL_ID`, `AUDIO_ELEVENLABS_OUTPUT_FORMAT=mp3_44100_64`
  - `AUDIO_LIMITS_MAX_ONDEMAND_GENERATIONS_PER_USER_PER_DAY=15`
  - `AUDIO_LIMITS_MONTHLY_CHARACTER_BUDGET` (ex.: `500000`)
  - `AUDIO_DAILY_PREWARM_ENABLED=true` e `AUDIO_DAILY_PREWARM_RUN_AT_LOCAL_TIME=03:00`
- [ ] Subir o serviço `minio` via `docker-compose.prod.yml` e confirmar status `healthy`:

```bash
docker compose --env-file .env -f docker-compose.prod.yml up -d minio
docker compose -f docker-compose.prod.yml ps minio
```

- [ ] Criar o bucket **privado** `liturg-audio` (sem permissão anônima de leitura pública — todo acesso ocorre via Presigned URLs curtas).
- [ ] Configurar **CORS** no bucket `liturg-audio` permitindo exclusivamente:
  - Origem: `${WEB_PUBLIC_URL}`
  - Métodos: `GET`, `HEAD`
  - Headers permitidos: `Range`, `If-Modified-Since`, `If-None-Match`
  - Headers expostos: `Accept-Ranges`, `Content-Range`, `Content-Length`, `ETag`
- [ ] Configurar o reverse proxy TLS (Nginx/Caddy/Traefik) para `https://media.<seu-dominio>` apontando para `127.0.0.1:9000` (API S3 do MinIO), preservando o header `Host` para assinatura SigV4 e mantendo a porta do console (`127.0.0.1:9001`) **fechada** para a internet externa.

---

## 3. Aplicação da Migration SQL (`schema: audio`)

- [ ] Quando `DATABASE_AUTO_MIGRATE=false`, aplicar o script idempotente `09-audio.idempotent.sql` (gerado por `./scripts/generate-migration-scripts.sh artifacts/migrations` ou baixado do artefato `liturg-sql-migrations` do CI) no SQL Server 2025 **antes** de subir os novos containers.
- [ ] Subir os serviços atualizados (`api`, `web`, `backoffice` e `minio`):

```bash
docker compose --env-file .env -f docker-compose.prod.yml up -d --build
docker compose -f docker-compose.prod.yml ps
```

---

## 4. Publicação da Amostra Gratuita e Pré-aquecimento Inicial (`Liturg.KnowledgeIngestor`)

Executar com as variáveis `ConnectionStrings__Liturg` e `Audio__*` apontando para o ambiente alvo:

```bash
# 1. Publicar a amostra fixa gratuita (~15s) para conversão no paywall
dotnet run --project tools/Liturg.KnowledgeIngestor -- upload-voice-sample --file ./sample-15s.mp3

# 2. Simular o pré-aquecimento dos primeiros 7 dias do Desafio Bíblico (verifica caracteres e custo estimado)
dotnet run --project tools/Liturg.KnowledgeIngestor -- prewarm-bible-audio --days 1-7 --dry-run

# 3. Executar o pré-aquecimento efetivo no MinIO e SQL Server
dotnet run --project tools/Liturg.KnowledgeIngestor -- prewarm-bible-audio --days 1-7
```

- [ ] Opcionalmente, disparar a pré-geração da Liturgia do dia pelo Backoffice em `/audio` (*"Pré-geração Manual da Liturgia"*) ou aguardar o `DailyLiturgyAudioPrewarmWorker` às `03:00` (horário de Brasília).

---

## 5. Smoke Tests Pós-Deploy

1. **Usuário gratuito / Paywall e Segurança:**
   - Abrir a Liturgia Diária e o Desafio Bíblico sem assinatura: confirmar exibição do botão de áudio com cadeado, reprodução da amostra gratuita de ~15s (`GET /api/v1/audio/amostra` → `200 OK`) e CTA para assinatura.
   - Confirmar que chamadas diretas sem token às rotas `/api/v1/audio/liturgia/{data}` e `/api/v1/audio/biblia/*` retornam `401 Unauthorized`, e que contas logadas sem assinatura ativa recebem `403 Forbidden` (`subscriptions.inactive`).
2. **Assinante ativo na Web/PWA:**
   - Tocar a **Liturgia da Palavra**: validar playlist contínua (`FirstReading`, `Psalm`, `SecondReading?`, `Gospel`), barra de progresso, seek via HTTP `Range`, salto ±15s, velocidade (`0.75x`–`1.5x`) e `Cache-Control: no-store` nas respostas da API.
   - Tocar capítulos do **Desafio Bíblico**: validar 1º play lazy (*single-flight*) e 2º play instantâneo via cache global (`cacheHit: true`).
3. **App Mobile (.NET MAUI Android/iOS):**
   - Reproduzir faixa com tela bloqueada e confirmar controles nativos (`MediaSession` Android / `AVAudioSession` + `MPNowPlayingInfoCenter` iOS).
   - Baixar a Liturgia ou um dia do Desafio Bíblico para uso offline, ativar **modo avião** e confirmar reprodução a partir do armazenamento privado do app.
   - Confirmar bloqueio e remoção automática dos arquivos offline após expiração/revogação da assinatura além da janela de tolerância de 7 dias.
4. **Backoffice Operacional (`/audio`):**
   - Acessar `/audio` com operador `Analyst`: confirmar leitura de métricas (faixas cacheadas, caracteres no mês, custo USD, taxa de *cache hit* e status da pré-geração do dia) e bloqueio de mutações (`403 Forbidden`).
   - Acessar `/audio` com operador `Support`/`Admin`: validar disparo de `POST /api/v1/backoffice/audio/prewarm-liturgia` e `POST /api/v1/backoffice/audio/regerar`.
5. **OpenAPI, Scalar e Rate Limiting:**
   - Confirmar presença das rotas `/api/v1/audio/*` e `/api/v1/backoffice/audio/*` em `/openapi/v1.json` e na interface **Scalar**.

---

## 6. Critérios Objetivos de Go / No-Go

| Verificação | Critério de Aprovação | Como Validar |
| :--- | :--- | :--- |
| Saúde dos containers | `sqlserver`, `minio`, `api`, `web` e `backoffice` em estado `healthy` | `docker compose -f docker-compose.prod.yml ps` |
| Isolamento e Paywall | `401` deslogado, `403` sem assinatura, `200` na `/api/v1/audio/amostra` | Smoke test + `AudioEndpointsTests` |
| Entrega MinIO & CORS | Presigned URLs retornam `206 Partial Content` com `Range` a partir de `WEB_PUBLIC_URL`; console `9001` fechado externamente | DevTools / `curl -I -H "Range: bytes=0-1023"` |
| Guardrails de custo | Cota diária por usuário (`429`) e teto mensal global (`503`) configurados no `.env` | Revisão do `.env` + `/audio` no Backoffice |
| Backoffice RBAC | `Analyst` somente leitura; `Support`/`Admin` executam prewarm e re-geração | Smoke test + `AudioBackofficeEndpointsTests` |
| Suíte TDD no CI | 100% verde (`Unit`, `UI`, `Integration`, 9 scripts SQL, Docker) | GitHub Actions (`ci-tests.yml`) |

---

## 7. Plano de Rollback

1. **Pausa imediata de custos TTS (sem derrubar o app):**
   - Definir `AUDIO_DAILY_PREWARM_ENABLED=false` e/ou `AUDIO_LIMITS_MONTHLY_CHARACTER_BUDGET=0` no `.env` e reiniciar apenas o container `api`: novas sínteses no ElevenLabs são imediatamente bloqueadas pelo circuit breaker enquanto todas as faixas já cacheadas no MinIO continuam tocando normalmente.
2. **Rollback completo de versão da aplicação:**
   - Reverter as imagens Docker `liturg-api`, `liturg-web` e `liturg-backoffice` para a tag estável anterior e executar `docker compose --env-file .env -f docker-compose.prod.yml up -d`.
   - A migration `09-audio.idempotent.sql` cria exclusivamente o schema isolado `audio` (puramente aditiva), não exigindo rollback destrutivo no SQL Server nem remoção dos objetos no volume `liturg-prod-minio-data`.
