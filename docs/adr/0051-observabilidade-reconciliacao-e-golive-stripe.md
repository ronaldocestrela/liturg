# ADR-0051: Observabilidade nativa, reconciliação auditada no Backoffice e Go-Live do gateway Stripe

## Status

Aceito

## Contexto

Com as Fases 0 a 5 concluídas ([ADR-0049](0049-arquitetura-gateway-pagamento-subscriptions.md) e [ADR-0050](0050-integracao-stripe-checkout-portal-e-seguranca.md)), o fluxo de assinaturas Stripe no LITURG cobre catálogo de planos, Checkout Sessions dinâmicas, webhooks compatíveis com `2026-06-24.dahlia`, Customer Portal e experiência nos clientes Web/PWA e Mobile.

Para operar a cobrança recorrente em produção com segurança, rastreabilidade e capacidade de atendimento ao usuário sem acessar o banco de dados manualmente, restam três requisitos operacionais:

1. **Observabilidade de funil e incidentes financeiros:** ausência de métricas nativas (`System.Diagnostics.Metrics`) e de logs estruturados padronizados em todo o ciclo de checkout, verificação, webhook, portal e reconciliação;
2. **Suporte operacional auditado no Backoffice:** operadores de suporte (`Support`/`Admin`) precisam visualizar o vínculo `ExternalCustomerId` (`cus_...`) na visão 360° (`/usuarios/{Id}`) e disparar reconciliação direta contra a API da Stripe quando um cliente relatar divergência de status, com motivo obrigatório registrado em `backoffice.AdminAuditLogs` ([ADR-0042](0042-seguranca-administrativa-rbac-e-auditoria.md), [ADR-0044](0044-privacidade-lgpd-e-gestao-administrativa.md));
3. **Empacotamento e Go-Live reproduzíveis:** o `docker-compose.prod.yml` precisa repassar todas as variáveis `SUBSCRIPTIONS_STRIPE_*` e `WEB_PUBLIC_URL` (`Subscriptions__WebPublicUrl`) ao serviço `api` sem segredos embutidos, acompanhado de guia de validação E2E com Stripe CLI e checklist de produção/rollback.

## Decisão

1. **Observabilidade nativa em `Liturg.Modules.Subscriptions`:**
   - Expor o `Meter` canônico `Liturg.Subscriptions` em `SubscriptionsTelemetry` (registrado como singleton em `AddSubscriptionsInfrastructure`), compatível com OpenTelemetry, Prometheus, Azure Monitor e `dotnet-counters`, com os contadores:
     - `liturg.subscriptions.checkout.created` (`provider`, `plan_code`)
     - `liturg.subscriptions.checkout.verified` (`provider`, `outcome`)
     - `liturg.subscriptions.webhook.received` (`provider`, `event_type`, `apply_status`)
     - `liturg.subscriptions.portal.created` (`provider`)
     - `liturg.subscriptions.reconciled` (`provider`, `outcome`)
   - Padronizar logs estruturados via `[LoggerMessage]` nos comandos de checkout, verificação, portal, webhook e reconciliação administrativa, garantindo ausência de PII sensível (e-mails, cartões) e de segredos (`rk_`, `sk_`, `whsec_`), com uso obrigatório de `StripeSecretRedactor` para mensagens externas.
2. **Visão 360° ampliada e reconciliação administrativa auditada (`Backoffice` ↔ `Subscriptions`):**
   - Estender o contrato de aplicação `ISubscriptionAdminService` (`Liturg.Modules.Subscriptions.Application.Contracts`) com:
     - `ExternalCustomerId` (`cus_...`) em `SubscriptionAdminDetail`;
     - `ReconcileSubscriptionAsync(Guid userId, CancellationToken ct)` consultando `ISubscriptionReconciliationGateway`, atualizando `Subscription` e garantindo o vínculo em `subscriptions.BillingCustomers`.
   - Expor `POST /api/v1/admin/users/{id:guid}/subscription/reconcile` no módulo `Backoffice` sob política `PolicySupport` (`Support` e `Admin`; `Analyst` recebe `403 Forbidden`), utilizando `AuditedAdminActionExecutor` com ação `user.subscription.reconcile` e motivo obrigatório em `backoffice.AdminAuditLogs`.
   - Retornar `404 Not Found` (`subscriptions.not_found`) quando a conta não possuir assinatura e `422 Unprocessable Entity` (`ErrorType.Conflict` / `subscriptions.reconciliation_not_supported`) quando a assinatura pertencer a provedor sem reconciliação server-side (`Manual`, `GooglePlay`, `AppleAppStore`).
   - Preservar estritamente o isolamento entre módulos e clientes ([ADR-0002](0002-monolito-modular.md), [ADR-0005](0005-clientes-somente-http.md), [ADR-0041](0041-modulo-backoffice-e-isolamento.md)): `Liturg.Backoffice` consome apenas HTTP (`/api/v1/admin/users/{id}` e `/api/v1/admin/users/{id}/subscription/reconcile`).
3. **Hardening de produção e documentação viva:**
   - Repassar as variáveis `SUBSCRIPTIONS_STRIPE_*` e `WEB_PUBLIC_URL` no serviço `api` de `docker-compose.prod.yml` com valores padrão seguros (`SUBSCRIPTIONS_STRIPE_ENABLED=false` e credenciais vazias).
   - Versionar `docs/subscriptions/guia-stripe-dev.md` (roteiro E2E local com Stripe CLI) e `docs/subscriptions/rollout-checklist.md` (tributação, 2FA, IP allowlist da RAK, webhook live `2026-06-24.dahlia`, script `05-subscriptions.idempotent.sql`, smoke test e rollback), validados continuamente por testes arquiteturais (`StripeDeploymentGuardTests`).

## Consequências

- **Operação financeira auditável:** toda reconciliação manual disparada pelo suporte fica registrada com ator, alvo, motivo, IP e timestamp na trilha imutável do Backoffice, reduzindo a necessidade de intervenções diretas em banco de dados.
- **Telemetria pronta para alertas:** o `Meter` `Liturg.Subscriptions` permite monitorar quedas de conversão no checkout, picos de assinatura inválida em webhooks e falhas de enriquecimento/reconciliação sem acoplar o módulo a um fornecedor específico de APM.
- **Deploy previsível e protegido por testes:** qualquer remoção acidental de variáveis Stripe no `docker-compose.prod.yml`, no `.env.example` ou nos artefatos de CI falha imediatamente na suíte unitária.
