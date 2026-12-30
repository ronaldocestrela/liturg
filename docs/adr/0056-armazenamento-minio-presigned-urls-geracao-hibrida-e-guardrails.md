# ADR-0056: Armazenamento em MinIO (S3), Presigned URLs, geração híbrida e guardrails de custo

## Status

Aceito (complementa [ADR-0034](0034-modulo-subscriptions-e-entitlements.md), [ADR-0040](0040-guardrails-observabilidade-custos-e-rollout-assistente.md) e [ADR-0055](0055-modulo-audio-tts-normalizador-e-cache-deterministico.md))

## Contexto

Servir arquivos MP3 diretamente pela API .NET (`Liturg.ApiHost`) consumiria threads, memória e largura de banda de aplicação, além de exigir implementação manual de streaming parcial (`HTTP Range`). Ao mesmo tempo, o áudio narrado é um benefício exclusivo para assinantes pagos e depende de uma API externa tarifada por caractere (ElevenLabs), exigindo proteção contra acesso indevido, geração duplicada sob concorrência (*thundering herd*) e estouro inesperado de fatura.

## Decisão

1. **Armazenamento de objetos em MinIO (S3-compatible) com bucket privado:**
   - Provisionar o serviço `minio` (`minio/minio`) no `docker-compose.prod.yml` com volume persistente `liturg-prod-minio-data`, healthcheck (`/minio/health/live`) e portas `9000` (API S3) e `9001` (console administrativo) restritas por padrão ao loopback (`127.0.0.1`), sendo a porta `9000` exposta externamente apenas via reverse proxy TLS (`https://media.<dominio>`).
   - Utilizar bucket privado `liturg-audio`.
   - Separar explicitamente `Audio__Minio__InternalEndpoint` (`http://minio:9000`, usado pela API para upload/head internos) de `Audio__Minio__PublicEndpoint` (`https://media.<dominio>`, usado para assinar as **Presigned GET URLs** curtas de `15` minutos), evitando falhas de assinatura SigV4 por divergência de `Host`.
   - Configurar regra de **CORS** no bucket `liturg-audio` permitindo exclusivamente os métodos `GET` e `HEAD`, o cabeçalho de requisição `Range` (e `Accept-Ranges`, `Content-Range`, `Content-Length`, `ETag` nos cabeçalhos expostos) a partir da origem `WEB_PUBLIC_URL`, garantindo seek e avanço/retrocesso de ±15s no navegador.
2. **Controle de acesso por assinatura e amostra gratuita de conversão:**
   - Proteger as rotas pagas (`/api/v1/audio/liturgia/{data}`, `/api/v1/audio/biblia/capitulos/{canonicalIndex}` e `/api/v1/audio/biblia/dias/{dayNumber}`) com `.RequireAuthorization(SubscriptionPolicies.RequireActiveSubscription)`, `.RequireRateLimiting("autenticado")` e `Cache-Control: no-store`. Usuários sem assinatura ativa recebem `403 Forbidden` com `SubscriptionErrors.InactiveSubscription`.
   - Expor `GET /api/v1/audio/amostra` (`AllowAnonymous`, `Cache-Control: public, max-age=3600`) entregando uma amostra fixa pré-gravada (~15s) com custo recorrente zero para conversão no paywall.
3. **Estratégia híbrida de geração:**
   - **Liturgia da Palavra:** pré-gerada automaticamente por `DailyLiturgyAudioPrewarmWorker` (`BackgroundService`) na madrugada (`03:00` horário local, configurável via `Audio__DailyPrewarm__*`), cobrindo `hoje` e `D+1` de forma idempotente, com fallback sob demanda seguro se o job falhar ou outra data for consultada.
   - **Desafio Bíblico:** geração *lazy* no 1º play de um assinante (*first-paid-user-wins*), protegida por lock distribuído *single-flight* via SQL Server (`sp_getapplock` por chave determinística) para impedir chamadas concorrentes duplicadas ao ElevenLabs, complementada por comando CLI (`prewarm-bible-audio`) para pré-aquecimento controlado.
4. **Guardrails de custo e observabilidade:**
   - Registrar cada evento de uso/geração em ledger dedicado `audio.TtsUsageEvents` (seguindo o padrão de `assistant.LlmUsageEvents`).
   - Aplicar duas travas antes de qualquer chamada externa ao ElevenLabs (somente em *cache miss*):
     - Cota diária de novas gerações sob demanda por usuário (`Audio__Limits__MaxOnDemandGenerationsPerUserPerDay`, padrão `15`), retornando `429 Too Many Requests` via `Result<T>` / `ProblemDetails`;
     - Orçamento mensal global de caracteres (`Audio__Limits__MonthlyCharacterBudget`, padrão `500000`), atuando como *circuit breaker* (`503 Service Unavailable` amigável) sem interromper faixas já cacheadas no MinIO.

## Consequências

- **Zero streaming na API .NET:** o download e o seek (`HTTP Range`) dos MP3s ocorrem diretamente entre o cliente e o MinIO/reverse proxy, mantendo o `Liturg.ApiHost` leve e escalável.
- **Segurança operacional:** credenciais do MinIO (`AUDIO_MINIO_ACCESS_KEY` e `AUDIO_MINIO_SECRET_KEY`) são obrigatórias no `docker-compose.prod.yml`, nunca versionadas no git, e URLs assinadas expiram em 15 minutos.
- **Previsibilidade financeira:** a combinação de cache global permanente, *single-flight*, cota diária por usuário e *circuit breaker* mensal elimina risco de gastos descontrolados na API de TTS.
