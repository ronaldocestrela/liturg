# Checklist Operacional de Go-Live e Rollback — Gateway Stripe (LITURG)

> **Referências:** [ADR-0049](../adr/0049-arquitetura-gateway-pagamento-subscriptions.md) · [ADR-0050](../adr/0050-integracao-stripe-checkout-portal-e-seguranca.md) · [ADR-0051](../adr/0051-observabilidade-reconciliacao-e-golive-stripe.md) · [Segurança de Webhooks](seguranca-webhooks-stripe.md)

Este documento orienta a entrada em produção (**Live Mode**) do gateway de pagamentos Stripe no **LITURG**, cobrindo segurança da conta, conformidade fiscal, configuração de webhooks, migrations SQL, critérios de Go/No-Go e rollback seguro.

---

## 1. Segurança da Conta Stripe e Gestão de Credenciais

- [ ] **Autenticação em Dois Fatores (2FA):** todos os operadores com acesso ao Stripe Dashboard utilizam **Passkey** ou **Authenticator App** (TOTP). **Nunca** depender de SMS como método principal.
- [ ] **Restricted API Key (`rk_live_...`):** gerada em Live Mode com princípio do menor privilégio:
  - `Customers`: Write
  - `Checkout Sessions`: Write
  - `Subscriptions`: Read/Write
  - `Billing Portal Sessions`: Write
  - `Prices` e `Products`: Read
  - `Invoices`, `Charges` e `Disputes`: Read
- [ ] **IP Allowlist na RAK de produção:** configurar restrição de IP na chave `rk_live_...` no Stripe Dashboard permitindo apenas o(s) IP(s) fixo(s) de saída do servidor onde roda o `Liturg.ApiHost`.
- [ ] **Cofre de segredos / `.env` fora do Git:** armazenar `SUBSCRIPTIONS_STRIPE_API_KEY` (`rk_live_...`) e `SUBSCRIPTIONS_STRIPE_WEBHOOK_SECRET` (`whsec_...`) exclusivamente no ambiente do servidor.
- [ ] **Varredura de segredos verde:** executar `./scripts/check-stripe-secrets.sh` e confirmar que o passo *Check for leaked Stripe secrets* passou no CI.

---

## 2. Tributação e Conformidade Fiscal (Brasil)

- [ ] Avaliar com a contabilidade o enquadramento fiscal da operação no Brasil para definir:
  - **Stripe Tax (`automatic_tax`):** manter `SUBSCRIPTIONS_STRIPE_TAX_ENABLED=false` até concluir o cadastro fiscal e validação de alíquotas; quando habilitado, configurar registros fiscais no Stripe Dashboard antes de ligar `SUBSCRIPTIONS_STRIPE_TAX_ENABLED=true`.
  - **Coleta de CPF/CNPJ (`tax_id_collection`):** avaliar necessidade para emissão de nota fiscal eletrônica (NFS-e) junto à prefeitura/emissor fiscal integrado.
- [ ] Confirmar publicação das páginas legais atualizadas (`/termos` e `/privacidade`) vinculadas no **Stripe Customer Portal** e no rodapé do app.

---

## 3. Configuração do Stripe Dashboard (Live Mode)

- [ ] Criar **Product** e **Prices** definitivos em **BRL** (Mensal e Anual) e alinhar os valores exibidos em `Subscriptions:Stripe:Plans` no `appsettings.json` com os `price_...` live configurados em:
  - `SUBSCRIPTIONS_STRIPE_PRICE_MONTHLY`
  - `SUBSCRIPTIONS_STRIPE_PRICE_ANNUAL`
- [ ] Configurar **Dynamic Payment Methods** no Dashboard (meios elegíveis habilitados para o Brasil) — o LITURG **nunca** envia `payment_method_types`.
- [ ] Configurar **Customer Portal** (Live Mode):
  - Branding coerente com a identidade visual do LITURG (cores, logotipo, links `/termos` e `/privacidade`);
  - Permitir atualização de cartão, download de faturas, cancelamento ao final do ciclo (`cancel_at_period_end`), reativação antes do término e troca entre planos Mensal ↔ Anual com *proration*;
  - Opcionalmente fixar `SUBSCRIPTIONS_STRIPE_PORTAL_CONFIGURATION_ID` (`bpc_...`).
- [ ] Configurar **Webhook Endpoint Live**:
  - URL: `https://api.liturg.exemplo/assinaturas/webhooks/stripe` (HTTPS válido com TLS 1.2+);
  - **Versão da API fixada:** **`2026-06-24.dahlia`**;
  - **Eventos assinados (exatamente os 8 da matriz):**
    1. `checkout.session.completed`
    2. `customer.subscription.created`
    3. `customer.subscription.updated`
    4. `customer.subscription.deleted`
    5. `invoice.paid`
    6. `invoice.payment_failed`
    7. `charge.refunded`
    8. `charge.dispute.created`
  - Opcionalmente aplicar **IP Allowlist oficial da Stripe** na rota `/assinaturas/webhooks/stripe` do proxy reverso conforme [seguranca-webhooks-stripe.md](seguranca-webhooks-stripe.md).

---

## 4. Migrations SQL e Deploy (`docker-compose.prod.yml`)

- [ ] Pipeline `.github/workflows/ci-tests.yml` 100% verde (`unit-and-ui-tests`, `integration-tests`, `migration-scripts`, `docker-validation`).
- [ ] Backup completo do SQL Server realizado antes do rollout.
- [ ] Aplicar o script idempotente **`05-subscriptions.idempotent.sql`** (artefato `liturg-sql-migrations` do CI) no banco de produção **antes** de ativar `SUBSCRIPTIONS_STRIPE_ENABLED=true`, garantindo a existência de `subscriptions.BillingCustomers` e `subscriptions.ProcessedWebhookEvents`.
- [ ] Validar interpolação do Compose antes do deploy:
  ```bash
  docker compose --env-file .env -f docker-compose.prod.yml config --quiet
  ```
- [ ] Subir os containers de produção:
  ```bash
  docker compose --env-file .env -f docker-compose.prod.yml up -d --build
  docker compose -f docker-compose.prod.yml ps
  ```

---

## 5. Teste Smoke em Produção e Critérios de Go / No-Go

Realizar **1 assinatura real** em produção (com cupom 100% de desconto ou cobrança simbólica seguida de reembolso integral) e validar todos os critérios abaixo:

| Verificação | Critério de Aprovação | Como Validar |
| :--- | :--- | :--- |
| Catálogo de planos | `GET /assinaturas/planos` retorna `webCheckoutEnabled: true` com Mensal e Anual | Paywall em `/assistente` |
| Checkout dinâmico | Redireciona para `checkout.stripe.com` com cliente vinculado e sem erro 4xx/5xx | Fluxo real em `/assistente` |
| Verificação e webhook | Retorno com `?session_id=` libera Assistente; webhook `checkout.session.completed` e `invoice.paid` respondem `200 OK` | Stripe Dashboard → Webhooks + `Liturg.Web` |
| Ocultação de anúncios | Anúncios (AdSense) ocultos imediatamente após ativação | Navegação em `Liturg.Web` |
| Customer Portal | Botão **Gerenciar assinatura** em `/conta` abre `billing.stripe.com` com branding correto | `/conta` → seção *Assinatura* |
| Backoffice 360° e reconciliação | `/usuarios/{Id}` exibe `cus_...`, `sub_...` e webhooks; ação **Reconciliar com Stripe** grava `user.subscription.reconcile` em `/auditoria` | `Liturg.Backoffice` |
| Revogação via estorno | Reembolso integral no Dashboard dispara `charge.refunded` e transiciona assinatura para `Revoked` | Stripe Dashboard + `/conta` |
| Observabilidade | Métricas do meter `Liturg.Subscriptions` emitidas e zero segredos (`rk_`, `whsec_`) nos logs | `dotnet-counters` / coletor OTel + logs `liturg-prod-api` |
| Conformidade Mobile | Binários Android/iOS sem link de checkout Stripe externo; entitlement sincronizado ao logar na mesma conta | App `Liturg.Mobile` |

---

## 6. Plano de Rollback

1. **Desativação imediata de novas vendas/portal (sem perder assinaturas já pagas):**
   - Alterar `SUBSCRIPTIONS_STRIPE_ENABLED=false` no `.env` de produção e recriar apenas o container `api`:
     ```bash
     docker compose --env-file .env -f docker-compose.prod.yml up -d api
     ```
   - Assinantes com `Status == Active` ou `GracePeriod` preservam o acesso normalmente até o fim do período pago (`CurrentPeriodEndUtc`), enquanto novos checkouts ficam pausados de forma limpa (`webCheckoutEnabled: false`).
2. **Rollback completo de versão:**
   - Reverter as imagens `liturg-api`, `liturg-web` e `liturg-backoffice` para a tag estável anterior e executar `docker compose --env-file .env -f docker-compose.prod.yml up -d`.
   - A migration `05-subscriptions.idempotent.sql` é puramente aditiva (`subscriptions.BillingCustomers`), não exigindo rollback destrutivo no SQL Server.
