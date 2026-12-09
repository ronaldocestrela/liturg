# ADR-0042: Segurança administrativa, RBAC, autenticação segregada e trilha de auditoria imutável

## Status

Aceito (complementa [ADR-0018](0018-identidade-jwt-e-dado-pessoal.md), [ADR-0041](0041-modulo-backoffice-e-isolamento.md) e [ADR-0043](0043-ledger-imutavel-llm-e-ciclo-de-vida-conta.md))

## Contexto

O `Liturg.ApiHost` emite tokens JWT para usuários finais com audiência `liturg-clients` e política CORS/rate limiting voltada ao aplicativo público. Para expor rotas administrativas sob `/api/v1/admin/*`, reutilizar o mesmo esquema JWT ou os mesmos refresh tokens criaria risco de confusão de privilégios, exposição indevida de endpoints administrativos a clientes comuns e ausência de rastreabilidade sobre ações sensíveis.

Além disso, o provisionamento inicial do primeiro administrador não pode depender de credenciais hardcoded no código-fonte ou em arquivos versionados.

## Decisão

1. **Autenticação JWT segregada (`BackofficeBearer`):**
   - Configurar um segundo esquema `JwtBearer` nomeado `BackofficeBearer` no `Liturg.ApiHost` com `ValidIssuer = "liturg"`, `ValidAudience = "liturg-backoffice"`, chave de assinatura independente (`Backoffice:Jwt:SigningKey`), TTL curto de acesso (padrão `15` minutos) e claim `role` (`Analyst`, `Support`, `Admin`).
   - Manter refresh tokens administrativos em tabela dedicada `backoffice.BackofficeRefreshTokens` (TTL padrão de `7` dias), impedindo reuso cruzado com `account.RefreshTokens`.
   - Expor `POST /api/v1/admin/auth/login`, `POST /api/v1/admin/auth/refresh`, `POST /api/v1/admin/auth/logout` e `GET /api/v1/admin/auth/me` com `Cache-Control: no-store`.
2. **Matriz RBAC e bloqueio imediato de contas suspensas:**
   - Registrar três políticas de autorização no `Liturg.ApiHost` vinculadas exclusivamente ao esquema `BackofficeBearer`:
     - `BackofficeRead`: `Analyst`, `Support`, `Admin`;
     - `BackofficeSupport`: `Support`, `Admin`;
     - `BackofficeAdmin`: `Admin`.
   - Aplicar filtro de endpoint pós-autenticação (`BackofficeActiveOperatorEndpointFilter`) nas rotas autenticadas de `/api/v1/admin/*` consultando `IBackofficeIdentityService.FindOperatorByIdAsync` para bloquear imediatamente (`403 Forbidden` em `ProblemDetails`) operadores suspensos ou rebaixados para `AccountRole.User`, mesmo com JWT ainda dentro do prazo de expiração.
3. **Bootstrap seguro do primeiro administrador:**
   - Ler a configuração `Backoffice:BootstrapAdmin` (`Email`, `Password`, `DisplayName`) exclusivamente de variáveis de ambiente/configuração externa na subida do host.
   - Operar de forma idempotente: se `Email` estiver vazio, não faz nada; se a conta existir, promove `Role` para `Admin` sem sobrescrever senha; se não existir, exige `Password` válida conforme `AccountInputRules` (sem jamais usar senha padrão hardcoded).
4. **Trilha de auditoria imutável (`backoffice.AdminAuditLogs`):**
   - Persistir `AdminAuditLog` de forma append-only (`Id`, `OccurredAtUtc`, `ActorUserId`, `ActorEmail`, `Action`, `TargetType`, `TargetId`, `Reason`, `MetadataJson`, `IpAddress`) com índices em `(OccurredAtUtc)`, `(ActorUserId, OccurredAtUtc)`, `(TargetType, TargetId, OccurredAtUtc)` e `(Action, OccurredAtUtc)`.
   - Exigir `Reason` preenchido e validado (`<= 500` caracteres) em toda ação administrativa mutável por meio de `AuditedAdminActionExecutor`.
5. **Proteção de borda segregada no `Liturg.ApiHost`:**
   - Política CORS dedicada `LiturgBackoffice` lendo `Cors:BackofficeAllowedOrigins` aplicada ao grupo `/api/v1/admin`.
   - Políticas de rate limiting dedicadas `backoffice` e `backoffice_auth` retornando `429 Too Many Requests` em `application/problem+json`.

## Consequências

- **Defesa em profundidade:** tokens `liturg-clients` recebem `401 Unauthorized` em `/api/v1/admin/*` e tokens `liturg-backoffice` recebem `401 Unauthorized` nas rotas públicas/do app.
- **Rastreabilidade completa:** acessos administrativos, bootstraps e ações mutáveis ficam registrados de forma imutável para auditoria e conformidade LGPD.
- **Custo operacional mínimo:** a validação em tempo real de status do operador adiciona uma consulta leve por chave primária em `account.Users` nas rotas administrativas, aceitável pelo baixo volume operacional do Backoffice.
