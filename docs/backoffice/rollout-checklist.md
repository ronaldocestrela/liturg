# Checklist Operacional de Go-Live e Rollback — Backoffice LITURG

Este documento orienta a publicação segura e isolada do **Backoffice Administrativo (`Liturg.Backoffice` + `/api/v1/admin/*`)** em produção, cobrindo segredos, migrations SQL, endurecimento de rede no proxy reverso, critérios de Go/No-Go e procedimento de rollback.

---

## 1. Pré-requisitos de Configuração e Segredos (`.env` fora do Git)

- [ ] `BACKOFFICE_JWT_SIGNING_KEY` gerado com alta entropia (`openssl rand -base64 48`, mínimo 32 caracteres) e **diferente** de `JWT_SIGNING_KEY`.
- [ ] `BACKOFFICE_PUBLIC_URL` configurado com o subdomínio administrativo HTTPS (ex.: `https://admin.liturg.exemplo`).
- [ ] `BACKOFFICE_BIND_ADDRESS` mantido em `127.0.0.1` (ou IP de interface privada/VPN) e `BACKOFFICE_HTTP_PORT` definido (padrão `8082`).
- [ ] `BACKOFFICE_API_BASE_URL` apontando para `http://api:8080` na rede interna do Docker Compose.
- [ ] Para o **primeiro provisionamento** do administrador:
  - Definir `BACKOFFICE_ADMIN_SEED_EMAIL`, `BACKOFFICE_ADMIN_SEED_PASSWORD` (mínimo 8 caracteres) e `BACKOFFICE_ADMIN_SEED_DISPLAY_NAME`.
  - Após confirmar o primeiro login em `/login`, **remover `BACKOFFICE_ADMIN_SEED_PASSWORD`** do `.env` e reiniciar o serviço `api` (o bootstrap é idempotente e não regride o papel `Admin`).
- [ ] Limites de taxa administrativos revisados: `BACKOFFICE_RATE_LIMIT_PERMIT=120` e `BACKOFFICE_AUTH_RATE_LIMIT_PERMIT=10`.
- [ ] Certificados SSL/TLS válidos emitidos por autoridade certificadora confiável no proxy reverso (nenhum bypass de certificado em `Release`).

---

## 2. Endurecimento de Rede e Proxy Reverso

O serviço `backoffice` escuta em HTTP dentro do container (`8080`) com bind padrão restrito a `127.0.0.1:8082`. O proxy reverso (Nginx, Caddy ou Cloudflare Tunnel) **deve** garantir:

- [ ] **Controle de acesso na borda:** proteger `https://admin.liturg.exemplo` atrás de **Cloudflare Access (Zero Trust)**, **VPN corporativa** ou **IP allowlist** restrito aos operadores.
- [ ] **TLS obrigatório:** redirecionar HTTP → HTTPS com HSTS ativo e TLS 1.2+.
- [ ] **Suporte a WebSockets para Blazor `InteractiveServer`:** encaminhar `Upgrade` e `Connection: upgrade` na rota `/_blazor` (e timeout de leitura adequado, ex.: `>= 60s`).
- [ ] **Cabeçalhos de proxy encaminhados:** enviar `X-Forwarded-For`, `X-Forwarded-Proto` e `Host` (consumidos via `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`).
- [ ] **Bloqueio de indexação:** confirmar presença de `X-Robots-Tag: noindex, nofollow` nas respostas (já injetado pela aplicação e reforçável no proxy).
- [ ] **Restrição opcional de `/api/v1/admin/*` na API pública:** como `Liturg.Backoffice` se comunica com `api` pela rede interna Docker (`http://api:8080`), o proxy reverso da API pública (`api.liturg.exemplo`) pode bloquear externamente o prefixo `/api/v1/admin/` caso não haja clientes externos administrativos autorizados.

### Exemplo de referência (Nginx)

```nginx
server {
    listen 443 ssl http2;
    server_name admin.liturg.exemplo;

    # Restringir acesso na borda (complementar ao Cloudflare Access / VPN)
    # allow 203.0.113.10;
    # deny all;

    add_header X-Robots-Tag "noindex, nofollow" always;
    add_header X-Frame-Options "DENY" always;
    add_header X-Content-Type-Options "nosniff" always;

    location / {
        proxy_pass http://127.0.0.1:8082;
        proxy_http_version 1.1;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection "upgrade";
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_read_timeout 120s;
    }
}
```

---

## 3. Migrations SQL Idempotentes e Deploy

- [ ] Pipeline `.github/workflows/ci-tests.yml` 100% verde (`unit-and-ui-tests`, `integration-tests`, `migration-scripts`, `docker-validation`).
- [ ] Backup completo do SQL Server realizado antes do rollout.
- [ ] Scripts idempotentes gerados via `./scripts/generate-migration-scripts.sh artifacts/migrations` revisados — atenção especial para:
  - `04-account.idempotent.sql` (campos de ciclo de vida e papel em `account.Users`)
  - `06-assistant.idempotent.sql` (ledger imutável `assistant.LlmUsageEvents`, overrides de cota e índices)
  - `07-backoffice.idempotent.sql` (`backoffice.BackofficeRefreshTokens` e `backoffice.AdminAuditLogs`)
- [ ] Subida dos containers em produção:

```bash
docker compose --env-file .env -f docker-compose.prod.yml up -d --build
docker compose -f docker-compose.prod.yml ps
```

> **Troubleshooting (volume de DataProtection criado anteriormente como `root`):** se o volume `liturg-prod_liturg-prod-backoffice-keys` já tiver sido criado antes da imagem pré-criar `/home/app/.aspnet/DataProtection-Keys` com `$APP_UID`, o Docker não sobrescreve as permissões de um volume existente. Recrie o volume vazio (ou ajuste o dono com `chown 1654:1654`):
> ```bash
> docker compose --env-file .env -f docker-compose.prod.yml rm -sf backoffice
> docker volume rm liturg-prod_liturg-prod-backoffice-keys
> docker compose --env-file .env -f docker-compose.prod.yml up -d --build backoffice
> ```

---

## 4. Critérios Objetivos de Go / No-Go

| Verificação | Critério de Aprovação | Como Validar |
| :--- | :--- | :--- |
| Saúde dos containers | `sqlserver`, `api`, `web` e `backoffice` em estado `healthy` | `docker compose -f docker-compose.prod.yml ps` |
| Healthcheck do Backoffice | `200 OK` com `{"status":"ok"}` e `X-Robots-Tag: noindex, nofollow` | `curl -i http://127.0.0.1:8082/health` |
| Isolamento de JWT | Token de usuário final (`liturg-clients`) recebe `401` em `/api/v1/admin/*` | Teste de fumaça + `BackofficeSecurityIntegrationTests` |
| Login e RBAC | Operador `Admin` autentica em `/login` e acessa `/llm`, `/usuarios`, `/auditoria` | Teste manual pós-deploy |
| Trilha de auditoria | Ação mutável de teste exige motivo e aparece em `/auditoria` | Consulta na tela `/auditoria` |
| Privacidade LGPD | Nenhum conteúdo textual de conversas do Assistente exibido | Inspeção do detalhe 360° e respostas JSON |
| App público intacto | `Liturg.Web` (`/`, `/liturgia`, `/conta`, `/assistente`) sem regressão | Smoke test no domínio público |

---

## 5. Plano de Rollback

1. **Desativação imediata da superfície administrativa (sem afetar usuários finais):**
   ```bash
   docker compose --env-file .env -f docker-compose.prod.yml stop backoffice
   ```
   O aplicativo público (`Liturg.Web` e `Liturg.Mobile`) continua operando normalmente.
2. **Rollback completo de versão:**
   - Reverter as imagens `liturg-api`, `liturg-web` e `liturg-backoffice` para a tag estável anterior e executar `docker compose --env-file .env -f docker-compose.prod.yml up -d`.
   - As migrations `04-account`, `06-assistant` e `07-backoffice` são aditivas e isoladas por schema, não exigindo rollback destrutivo no SQL Server durante a reversão da aplicação.
