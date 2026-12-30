# ADR-0057: Player de áudio multiplataforma e download offline seguro com tolerância de 7 dias

## Status

Aceito (complementa [ADR-0004](0004-offline-first-catalogo-embutido.md), [ADR-0005](0005-clientes-somente-http.md), [ADR-0054](0054-experiencia-biblia-cache-local-e-integracao-conta.md) e [ADR-0056](0056-armazenamento-minio-presigned-urls-geracao-hibrida-e-guardrails.md))

## Contexto

O LITURG atende usuários na Web/PWA (`Liturg.Web` + `Liturg.Web.Client`) e no aplicativo móvel `.NET MAUI Blazor Hybrid` (`Liturg.Mobile` + `Liturg.Client.Device`). Na leitura orante e no Desafio Bíblico, a experiência de áudio precisa suportar playlist contínua, controle de velocidade, salto de ±15 segundos e conversão elegante para usuários gratuitos — além de reprodução em segundo plano com tela bloqueada e audição offline no Mobile, sem comprometer o controle de acesso exclusivo a assinantes ativos.

## Decisão

1. **Contratos e UI compartilhados (sem acoplamento de infraestrutura):**
   - Definir `IAudioApiClient`, `IAudioPlaybackService` e o estado reativo `AudioPlayerState` em `Liturg.Client.Shared`, consumindo exclusivamente a API HTTP `/api/v1/audio/*` (incluindo renovação transparente de Presigned URLs caso a reprodução seja retomada após expiração de 15 minutos).
   - Construir `AudioMiniPlayer.razor` e o paywall de conversão (cadeado + amostra fixa gratuita de 15s + CTA de assinatura) em `Liturg.UI.Razor`, respeitando integralmente os tokens visuais **Pergaminho** e **Vigília**, tipografia e ausência de `#FFFFFF`/`#000000`.
2. **Motor Web/PWA (`Liturg.Web.Client`):**
   - Implementar `WebAudioPlaybackService` controlando `<audio>` HTML5 via JS interop (`liturgInterop.js`), com streaming progressivo via `HTTP Range` direto do MinIO, transição automática entre faixas da playlist, ajuste de velocidade (`0.75x` a `1.5x`), salto ±15s e integração com a `MediaSession API` do navegador quando disponível.
   - Na Web/PWA, a reprodução é exclusivamente online (sem download offline de arquivos).
3. **Player nativo em segundo plano no .NET MAUI (`Liturg.Mobile`):**
   - Implementar `MauiNativeAudioPlaybackService` sobre player nativo capaz de operar com o app em segundo plano e tela bloqueada:
     - **Android:** `ForegroundService` (`FOREGROUND_SERVICE_MEDIA_PLAYBACK`), `MediaSession` e notificação persistente com controles de mídia;
     - **iOS:** `UIBackgroundModes` (`audio`), `AVAudioSessionCategory.Playback`, `MPNowPlayingInfoCenter` e `MPRemoteCommandCenter`.
   - Reproduzir de forma transparente tanto Presigned URLs remotas quanto arquivos locais armazenados no dispositivo.
4. **Download offline privado e janela de tolerância de 7 dias (`Liturg.Client.Device`):**
   - Habilitar o botão de download offline apenas no Mobile via capability flag (`SupportsOfflineDownload`).
   - Armazenar MP3s baixados em diretório privado do aplicativo (`FileSystem.AppDataDirectory/audio_cache/{hash}.mp3`, inacessível à galeria/gerenciador de arquivos), indexados na tabela SQLite `offline_audio_tracks`.
   - Persistir em `SecureStorage` (Android Keystore / iOS Keychain) o último snapshot de assinatura verificado online (`HasActiveSubscription`, `LastVerifiedAtUtc`, `SubscriptionExpiresAtUtc`).
   - Permitir reprodução offline somente enquanto `HasActiveSubscription == true`, `(UtcNow - LastVerifiedAtUtc) <= 7 dias` e `(SubscriptionExpiresAtUtc == null || UtcNow <= SubscriptionExpiresAtUtc + 7 dias)`.
   - Ao detectar assinatura inativa em revalidação online ou expiração da janela de 7 dias sem revalidação, bloquear imediatamente a reprodução offline, orientar o usuário a reconectar/renovar e remover automaticamente os arquivos de `audio_cache/`.

## Consequências

- **Experiência nativa no Mobile e leve na Web:** a UI compartilhada em `Liturg.UI.Razor` evita duplicação de componentes, enquanto cada plataforma usa o motor de mídia mais adequado.
- **Proteção de conteúdo pago no modo offline:** o armazenamento privado em `AppDataDirectory` aliado à janela de 7 dias validada em `SecureStorage` equilibra conveniência em viagens/modo avião com respeito ao modelo de assinatura.
- **Coerência com Offline-First:** a leitura textual da Liturgia Diária e do Desafio Bíblico permanece funcional offline mesmo para usuários gratuitos, mantendo o áudio como camada adicional para assinantes.
