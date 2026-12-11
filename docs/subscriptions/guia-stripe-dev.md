# Guia Prático de Desenvolvimento e Testes E2E com Stripe CLI — LITURG

> **Referências:** [ADR-0049](../adr/0049-arquitetura-gateway-pagamento-subscriptions.md) · [ADR-0050](../adr/0050-integracao-stripe-checkout-portal-e-seguranca.md) · [ADR-0051](../adr/0051-observabilidade-reconciliacao-e-golive-stripe.md) · [Segurança de Webhooks](seguranca-webhooks-stripe.md)

Este guia descreve como validar o fluxo completo de assinaturas recorrentes (**Checkout Sessions → Verificação Pós-Compra → Webhooks `2026-06-24.dahlia` → Customer Portal → Reconciliação no Backoffice**) em ambiente local utilizando a **Stripe CLI**.

---

## 1. Pré-requisitos

- **.NET 10 SDK** e SQL Server local rodando (`docker compose up -d sqlserver`).
- **Stripe CLI** instalada (`npm i -g @stripe/cli` ou pacote nativo do SO) e autenticada (`stripe login`).
- Arquivo `.env` na raiz do repositório (copiado de `.env.example`, **nunca** versionado no Git).
- Hook local de proteção contra vazamento de chaves ativado:
  ```bash
  git config core.hooksPath .githooks
  ```

---

## 2. Criar Sandbox (ou usar Test Mode) e Credenciais

1. Crie um sandbox isolado na Stripe (ou selecione **Test mode** no Stripe Dashboard):
   ```bash
   stripe sandbox create
   ```
2. Crie uma **Restricted API Key (RAK)** de teste (`rk_test_...`) em *Developers → API keys → Create restricted key* com **apenas** as permissões mínimas recomendadas:
   - `Customers`: **Write**
   - `Checkout Sessions`: **Write**
   - `Subscriptions`: **Read** (ou **Write** se houver cancelamento/reconciliação via API)
   - `Billing Portal Sessions`: **Write**
   - `Prices` e `Products`: **Read**
   - `Invoices`, `Charges` e `Disputes`: **Read**

> [!IMPORTANT]
> Prefira sempre **Restricted API Keys (`rk_test_...`)** em vez de *Secret Keys* irrestritas (`sk_test_...`). Nunca faça commit de chaves reais — o script `./scripts/check-stripe-secrets.sh` bloqueia commits e pipelines no CI.

---

## 3. Criar Produto e Preços (Mensal e Anual em BRL)

Crie um produto recorrente e dois objetos **Price** (`price_...`) em BRL no Dashboard ou via Stripe CLI:

```bash
# 1. Criar o produto
stripe products create \
  --name="LITURG Assinatura" \
  --description="Acesso ao Assistente Bíblico e Catequético e experiência sem anúncios."

# 2. Criar Price Mensal (substitua prod_... pelo ID retornado acima)
stripe prices create \
  --product="prod_..." \
  --currency=brl \
  --unit-amount=1990 \
  --recurring[interval]=month

# 3. Criar Price Anual (substitua prod_... pelo ID retornado acima)
stripe prices create \
  --product="prod_..." \
  --currency=brl \
  --unit-amount=17900 \
  --recurring[interval]=year
```

Configure também o **Customer Portal** em *Settings → Billing → Customer portal* (Test mode), habilitando atualização de cartão, histórico de faturas, cancelamento ao final do ciclo (`cancel_at_period_end`) e troca entre os planos Mensal ↔ Anual.

---

## 4. Configurar `.env` e Encaminhar Webhooks com `stripe listen`

1. Inicie o túnel local de webhooks apontando para o `Liturg.ApiHost` (`http://localhost:5001`) com os 8 eventos da matriz (ou `--all-snapshot`):
   ```bash
   stripe listen --forward-to http://localhost:5001/assinaturas/webhooks/stripe --events checkout.session.completed,customer.subscription.created,customer.subscription.updated,customer.subscription.deleted,invoice.paid,invoice.payment_failed,charge.refunded,charge.dispute.created
   ```
2. Copie o *webhook signing secret* (`whsec_...`) exibido no terminal e preencha o `.env` local:
   ```dotenv
   WEB_PUBLIC_URL=http://localhost:5148
   SUBSCRIPTIONS_STRIPE_ENABLED=true
   SUBSCRIPTIONS_STRIPE_API_KEY=rk_test_...
   SUBSCRIPTIONS_STRIPE_WEBHOOK_SECRET=whsec_...
   SUBSCRIPTIONS_STRIPE_WEBHOOK_TOLERANCE_SECONDS=300
   SUBSCRIPTIONS_STRIPE_PRICE_MONTHLY=price_...
   SUBSCRIPTIONS_STRIPE_PRICE_ANNUAL=price_...
   SUBSCRIPTIONS_STRIPE_TRIAL_DAYS=0
   SUBSCRIPTIONS_STRIPE_ALLOW_PROMOTION_CODES=true
   SUBSCRIPTIONS_STRIPE_TAX_ENABLED=false
   SUBSCRIPTIONS_STRIPE_PORTAL_CONFIGURATION_ID=
   ```
3. Suba a API e o cliente Web em terminais separados:
   ```bash
   dotnet run --project src/Host/Liturg.ApiHost
   dotnet run --project src/Client/Liturg.Web
   ```

---

## 5. Roteiro E2E no Navegador

1. Acesse `http://localhost:5148/conta`, crie/entre com uma conta de teste e navegue até `http://localhost:5148/assistente`.
2. No paywall (`AssistantPaywall`), confirme que os planos **Mensal** e **Anual** são carregados dinamicamente de `GET /assinaturas/planos`.
3. Selecione um plano e clique para assinar:
   - Verifique que o navegador é redirecionado para `https://checkout.stripe.com/...` com meios de pagamento dinâmicos (sem `payment_method_types` fixado).
   - Conclua o pagamento usando um cartão de teste da Stripe (ex.: `4242 4242 4242 4242`, validade futura, CVC `123`).
4. No retorno (`http://localhost:5148/assistente?session_id=cs_test_...`):
   - Confirme a transição de *"Confirmando sua assinatura..."* para acesso liberado ao Assistente e a limpeza do `session_id` da URL.
   - Confirme no terminal do `stripe listen` o retorno `200 OK` para `checkout.session.completed`, `customer.subscription.created` e `invoice.paid`.
5. Acesse `http://localhost:5148/conta` → seção **Assinatura**:
   - Verifique status `Active`, próxima renovação e clique em **Gerenciar assinatura** para abrir o **Stripe Customer Portal**.
   - Teste cancelamento ao final do ciclo e confirme que a UI exibe *"Acesso garantido até DD/MM/AAAA"* com botão **Reativar assinatura**.

---

## 6. Simular Eventos de Borda com `stripe trigger`

Com `stripe listen` ativo, dispare os eventos críticos do ciclo de vida:

```bash
# Falha de cobrança -> assinatura entra em GracePeriod e exibe banner de atenção em /conta
stripe trigger invoice.payment_failed

# Recuperação / renovação de pagamento -> retorna para Active
stripe trigger invoice.paid

# Encerramento definitivo -> transiciona para Expired
stripe trigger customer.subscription.deleted

# Disputa / chargeback -> revogação imediata (Revoked) + log estruturado de alerta
stripe trigger charge.dispute.created
```

---

## 7. Inspecionar Logs, Métricas e Reconciliação no Backoffice

1. **Validar permissões da RAK e payloads na Stripe:**
   ```bash
   stripe logs tail
   ```
   Confirme que nenhuma chamada retorna `403 Forbidden` (permissão ausente na RAK) e que o cabeçalho `Stripe-Version` corresponde a `2026-06-24.dahlia`.
2. **Monitorar métricas nativas em tempo real (`Liturg.Subscriptions`):**
   ```bash
   dotnet-counters monitor --name Liturg.ApiHost --counters Liturg.Subscriptions
   ```
   Confirme os incrementos em `liturg.subscriptions.checkout.created`, `liturg.subscriptions.checkout.verified`, `liturg.subscriptions.webhook.received`, `liturg.subscriptions.portal.created` e `liturg.subscriptions.reconciled`.
3. **Testar visão 360° e reconciliação no Backoffice:**
   - Acesse `/usuarios/{Id}` → aba **Assinatura** com operador `Support` ou `Admin`;
   - Verifique a exibição de `ExternalCustomerId` (`cus_...`), `ExternalSubscriptionId` (`sub_...`) e histórico de webhooks;
   - Clique em **Reconciliar com Stripe**, informe um motivo de teste e confirme o registro `user.subscription.reconcile` em `/auditoria`.
