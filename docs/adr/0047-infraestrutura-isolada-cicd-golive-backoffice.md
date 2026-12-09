# ADR-0047: Infraestrutura isolada, CI/CD e Go-Live do Backoffice

## Status

Aceito (complementa [ADR-0041](0041-modulo-backoffice-e-isolamento.md), [ADR-0042](0042-seguranca-administrativa-rbac-e-auditoria.md) e [ADR-0046](0046-aplicacao-web-separada-backoffice.md))

## Contexto

Com a conclusão do módulo backend `Liturg.Modules.Backoffice` (Fases 1–4) e da aplicação web independente `Liturg.Backoffice` em Blazor `InteractiveServer` (Fase 5), a **Fase 6** prepara a operação em produção de forma isolada do aplicativo devocional público (`Liturg.Web` / `Liturg.Mobile`).

Três riscos operacionais precisam ser mitigados estruturalmente antes do Go-Live:
1. **Exposição acidental da superfície administrativa:** publicar o container do Backoffice diretamente na internet sem camada de borda (Cloudflare Access / VPN / IP allowlist) ou permitir indexação por mecanismos de busca.
2. **Deriva de configuração e segredos:** subir o `Liturg.ApiHost` em produção com a chave JWT de desenvolvimento de `appsettings.json`, sem CORS administrativo configurado ou sem paridade entre `.env` local e Docker Compose.
3. **Regressão de empacotamento e migrations:** alterações futuras quebrarem o `Dockerfile` do Backoffice, o `docker-compose.prod.yml` ou a geração dos scripts SQL idempotentes (`04-account`, `06-assistant`, `07-backoffice`).

## Decisão

1. **Container dedicado e pronto para produção (`src/Client/Liturg.Backoffice/Dockerfile`):**
   - Publicar `Liturg.Backoffice` em imagem multi-stage (`mcr.microsoft.com/dotnet/sdk:10.0` → `mcr.microsoft.com/dotnet/aspnet:10.0`), executando como usuário não-root (`$APP_UID`), expondo a porta interna `8080` e com `curl` instalado apenas para o `healthcheck`.
   - Expor `GET /health` em `Liturg.Backoffice` retornando `200 OK` (`{"status":"ok"}`) e injetar o cabeçalho `X-Robots-Tag: noindex, nofollow` em todas as respostas HTTP.
   - Persistir as chaves de `DataProtection` em volume nomeado (`liturg-prod-backoffice-keys:/home/app/.aspnet/DataProtection-Keys`) para manter estabilidade de antiforgery e circuitos `InteractiveServer` entre reinícios.
2. **Endurecimento de rede e comunicação interna (`docker-compose.prod.yml`):**
   - Publicar o serviço `backoffice` com bind padrão restrito ao loopback do host (`${BACKOFFICE_BIND_ADDRESS:-127.0.0.1}:${BACKOFFICE_HTTP_PORT:-8082}:8080`), exigindo proxy reverso TLS com suporte a WebSockets (`/_blazor`) e controle de acesso de borda (Cloudflare Access, VPN ou IP allowlist).
   - Como `Liturg.Backoffice` é `InteractiveServer`, a comunicação com a API ocorre server-side pela rede interna do Compose (`Api__BaseUrl=${BACKOFFICE_API_BASE_URL:-http://api:8080}`), sem necessidade de embutir URL pública da API no build da imagem.
3. **Fail-fast de segredos e paridade `.env`:**
   - Exigir `BACKOFFICE_JWT_SIGNING_KEY` (chave independente de `JWT_SIGNING_KEY`) e `BACKOFFICE_PUBLIC_URL` no `docker-compose.prod.yml` via sintaxe `${VAR:?...}`, impedindo subida em produção com defaults de desenvolvimento.
   - Encaminhar `BACKOFFICE_ADMIN_SEED_EMAIL`, `BACKOFFICE_ADMIN_SEED_PASSWORD` e `BACKOFFICE_ADMIN_SEED_DISPLAY_NAME` para `Backoffice__BootstrapAdmin__*` (bootstrap idempotente e sem senha hardcoded) e limites `BACKOFFICE_RATE_LIMIT_PERMIT` / `BACKOFFICE_AUTH_RATE_LIMIT_PERMIT`.
   - Adicionar `AddBackofficeDotEnv` em `Liturg.Modules.Backoffice.Infrastructure` (registrado no `Liturg.ApiHost` fora de `IntegrationTesting`) para garantir paridade no fluxo local com `dotnet run`, preservando precedência de variáveis de ambiente do processo.
4. **Validação contínua no CI (`.github/workflows/ci-tests.yml`):**
   - Validar build/publish em `Release` de `Liturg.Backoffice`, suíte completa de testes (`Unit`, `UI`, `Integration`), presença e integridade dos 7 scripts SQL idempotentes (`01-liturgy` a `07-backoffice`), validação de `docker compose -f docker-compose.prod.yml config` e build da imagem `src/Client/Liturg.Backoffice/Dockerfile`.
5. **Runbook operacional (`docs/backoffice/rollout-checklist.md`):**
   - Padronizar critérios de Go/No-Go, hardening do proxy reverso, rotação pós-bootstrap de `BACKOFFICE_ADMIN_SEED_PASSWORD` e procedimento de rollback isolado.

## Consequências

- **Blast radius mínimo:** o container `backoffice` pode ser reiniciado, escalado ou revertido sem qualquer impacto sobre `Liturg.Web`, `Liturg.Mobile` ou `Liturg.ApiHost`.
- **Segurança por padrão:** o bind loopback (`127.0.0.1`) e a obrigatoriedade de `BACKOFFICE_JWT_SIGNING_KEY` impedem configurações inseguras silenciosas em produção.
- **Proteção contra regressão:** testes automatizados de guarda (`BackofficeDeploymentGuardTests`, `BackofficeDotEnvConfigurationTests`, `BackofficeHostHealthTests`) e o job `docker-validation` no CI validam continuamente a infraestrutura junto com o código.
