# ADR-0012: Contrato operacional do Liturg.ApiHost

## Status

Aceito

## Contexto

A Fase 5 exige um processo único servindo Liturgy, Rosary e Prayers com documentação OpenAPI, proteção contra abuso e preparação para o cliente Web/PWA. `agents.md` proíbe Swashbuckle e exige Scalar, rate limit nativo e CORS restrito.

## Decisão

- **OpenAPI:** `Microsoft.AspNetCore.OpenApi` com documento único; interface **Scalar** (`Scalar.AspNetCore`). Sem Swagger UI.
- **Health:** `GET /health` retorna `200` sem consultar SQL (apenas disponibilidade do processo).
- **CORS:** política `LiturgWeb`; em Development origens `http://localhost:5148` e `https://localhost:7066`; em produção lista em `Cors:AllowedOrigins`.
- **Rate limit:** política `anonimo`, janela fixa de 1 minuto, **60 pedidos por IP** (configurável via `RateLimiting:PermitLimit`). Endpoints de negócio (`/liturgia`, `/tercos`, `/oracoes`) exigem a política; health, OpenAPI e Scalar ficam isentos. Excesso retorna `429` com `ProblemDetails` e extensões `code` / `errorType` (`RateLimit`), alinhado ao mapa do SharedKernel.
- **Fase 9:** políticas `credencial` (10 req/min por IP em cadastro, entrada e refresh) e `autenticado` (60 req/min por usuário nas rotas `/conta/*` autenticadas), sem alterar os limites anônimos da leitura pública.

## Consequências

- Testes de integração podem reduzir `RateLimiting:PermitLimit` para disparar `429` de forma determinística.
- Clientes Web e PWA devem usar apenas origens configuradas em produção.