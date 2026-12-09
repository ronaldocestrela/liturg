# Roadmap de Implementação — Gateway de Pagamento (Stripe Inicial) — LITURG

> **Escopo:** Implementação de ponta a ponta do gateway de pagamento para assinaturas recorrentes no LITURG, iniciando pela **Stripe** (Web/PWA) sobre uma arquitetura extensível de portas de gateway no módulo `Liturg.Modules.Subscriptions`, preservando compatibilidade futura com outros gateways (ex.: Google Play, Apple App Store, gateways locais).  
> **Stack & Arquitetura:** .NET 10, Monólito Modular (`Liturg.Modules.Subscriptions`, schema `subscriptions`), SQL Server 2025, `Result<T>`, `ProblemDetails`, TDD (xUnit, Integration Tests com Testcontainers, bUnit), Blazor Web/WASM (`Liturg.Web.Client` + `Liturg.Client.Shared` + `Liturg.UI.Razor`), Backoffice (`Liturg.Backoffice`), Stripe API **`2026-06-24.dahlia`** (Billing APIs + Checkout Sessions + Customer Portal).

---

## Diagnóstico do Estado Atual e Lacunas Endereçadas

O módulo `Liturg.Modules.Subscriptions` (ADR-0034) já entrega a fundação de *entitlements* (`Subscription`, `ProcessedWebhookEvents`, política `RequireActiveSubscription`, `GET /assinaturas/atual`, `POST /assinaturas/recibos/verificar`, `POST /assinaturas/webhooks/{provedor}` e `AssistantPaywall`). Porém, **ainda não constitui um gateway de pagamento funcional de ponta a ponta**:

1. **Ausência de criação dinâmica de Checkout Session (`WebSubscriptionPurchaseClient`):**
   - Hoje `WebSubscriptionPurchaseClient` apenas redireciona para uma URL estática (`Subscriptions:WebCheckoutUrl`), sem criar sessão autenticada no backend.
   - Isso impede vincular o `UserId` (`client_reference_id` / `subscription_data.metadata`), reutilizar um `StripeCustomerId`, oferecer múltiplos planos (Mensal/Anual), aplicar cupons ou garantir `success_url` com `{CHECKOUT_SESSION_ID}` sob controle do servidor.
2. **Ausência de `BillingCustomer` (`StripeCustomerId`) e Catálogo de Planos (`Prices`):**
   - O schema `subscriptions` não mapeia `UserId` ↔ `ExternalCustomerId` (`cus_...`). Sem esse vínculo, o mesmo usuário pode gerar clientes duplicados na Stripe e não consegue abrir o **Stripe Customer Portal**.
   - Não existe catálogo configurável de planos (`PlanCode` ↔ Stripe `PriceId` `price_...`, moeda, periodicidade, *trial* opcional) exposto aos clientes.
3. **Ausência de autogestão de assinatura (Customer Portal e aba em `/conta`):**
   - O assinante não possui fluxo no app para cancelar renovação, trocar cartão, alternar plano (mensal ↔ anual) ou baixar faturas/recibos.
4. **Lacunas de compatibilidade e segurança na integração Stripe atual:**
   - **Versão da API (`2026-06-24.dahlia`):** `ConfiguredSubscriptionReceiptVerifier` e `ConfiguredSubscriptionWebhookVerifier` leem `current_period_end` apenas na raiz do objeto `subscription`. Em versões recentes da API Stripe, `current_period_end` passou a residir em `items.data[0].current_period_end` (e em `invoice.paid`, em `lines.data[0].period.end` / `parent.subscription_details.subscription`).
   - **Eventos críticos ausentes ou incompletos:** `checkout.session.completed` cai em `Ignored` (se o usuário fechar o navegador antes de voltar à `success_url`, a assinatura não ativa via webhook). Além disso, `charge.refunded` e `charge.dispute.created` não carregam `subscription` diretamente no objeto `charge` — exigem resolução via `invoice`/`customer`.
   - **Validação de titularidade pós-checkout:** `VerifyAndSyncStoreReceiptCommand` verifica o `cs_...` na Stripe, mas ainda não confirma se `client_reference_id` / `metadata.user_id` pertence ao `userId` autenticado nem se `payment_status` é `paid` ou `no_payment_required`.
   - **Segurança de chaves:** `SubscriptionsOptions` e `.env.example` referenciam `sk_...` (*Secret Key*). A prática recomendada pela Stripe é usar **Restricted API Keys (`rk_...`)** com privilégio mínimo, `Idempotency-Key` em mutações e versão de API fixada.
5. **Observabilidade, reconciliação e governança no Backoffice:**
   - Faltam métricas de funil de checkout/webhook, ferramenta administrativa de reconciliação direta com a Stripe no `Liturg.Backoffice` e checklist operacional de Go-Live.

---

## Decisão Arquitetural Base

- **Abstração multi-gateway no `Subscriptions`:** Introduzir portas na camada `Domain`/`Application` (`IPaymentCheckoutGateway`, `IPaymentCustomerPortalGateway`, `ISubscriptionReconciliationGateway`) resolvidas por `SubscriptionProvider`, com a **Stripe** como primeira implementação concreta (`StripePaymentGateway`). Novos gateways futuros plugam sem alterar casos de uso nem UI.
- **Stripe Billing + Checkout Sessions + Customer Portal:**
  - Contratação recorrente via **Checkout Sessions (`mode: "subscription"`)** usando **Prices** (`price_...`, nunca o objeto depreciado `Plan`).
  - **Dynamic Payment Methods obrigatório:** **nunca** enviar `payment_method_types` na criação de Checkout Sessions — deixar a Stripe determinar dinamicamente os meios elegíveis (cartão, Link, Pix/boleto quando habilitados no Dashboard ou via `payment_method_configurations`).
  - Autogestão (troca de cartão, cancelamento, upgrade/downgrade, faturas) delegada ao **Stripe Customer Portal** (zero coleta de dados de cartão no LITURG, preservando ADR-0018 e ADR-0034).
- **Segurança por padrão:**
  - Preferir **Restricted API Keys (`rk_...`)** com permissões mínimas necessárias, armazenadas exclusivamente em variáveis de ambiente / cofre de segredos (nunca no código-fonte nem em clientes Web/Mobile).
  - Verificação criptográfica obrigatória de `Stripe-Signature` com tolerância de timestamp e idempotência transacional em `subscriptions.ProcessedWebhookEvents`.
  - Fixar a versão da API Stripe (**`2026-06-24.dahlia`**) e enviar `Idempotency-Key` determinística em todas as chamadas mutáveis (`POST`).
- **Fronteiras do monólito preservadas (ADR-0002 / ADR-0005):** Clientes Web/PWA e Mobile falam apenas via HTTP com `Liturg.ApiHost`; nenhum projeto de UI referencia SDK da Stripe, `Infrastructure` ou EF Core.

---

## Visão Geral das Fases

| Fase | Nome | Foco Principal | Entregável Chave |
| :--- | :--- | :--- | :--- |
| **Fase 0** | ADRs, Catálogo de Planos e Segurança de Credenciais | Decisões arquiteturais, estrutura de planos, RAK (`rk_`) e SDK/API version | ADRs `0048`–`0049`, `Stripe.net` (ou cliente tipado `2026-06-24.dahlia`) e `.env.example` |
| **Fase 1** | Modelagem de Clientes de Cobrança e Portas de Gateway | Persistência `BillingCustomers`, catálogo de planos e interfaces multi-gateway | Migration `subscriptions`, `BillingCustomerEntity` e portas `IPayment*Gateway` |
| **Fase 2** | Fluxo de Checkout Dinâmico e Verificação Pós-Compra | `POST /assinaturas/checkout`, `GET /assinaturas/planos` e hardening do `cs_...` | Criação segura de Checkout Session com `Customer`, `metadata` e Dynamic Payment Methods |
| **Fase 3** | Webhooks Stripe Robustos e Ciclo de Vida Completo | Compatibilidade `2026-06-24.dahlia`, `checkout.session.completed`, falhas e estornos | Processamento confiável de todo o ciclo de vida + reconciliação de `charge.*` |
| **Fase 4** | Portal do Assinante (Customer Portal) e Gestão em `/conta` | `POST /assinaturas/portal`, troca de plano/cartão, cancelamento e faturas | Autogestão completa no Stripe Portal + aba/seção *Assinatura* em `/conta` |
| **Fase 5** | Experiência de Ponta a Ponta nos Clientes (Web/PWA & Mobile) | Paywall multi-plano, retorno pós-checkout, alertas de `GracePeriod` e conformidade Mobile | Fluxo Web/PWA completo + testes `bUnit` + política de lojas no MAUI |
| **Fase 6** | Observabilidade, Backoffice, Testes E2E (Stripe CLI) e Go-Live | Métricas, reconciliação no Backoffice, Stripe Tax/fiscal, testes com Stripe CLI e produção | Runbook de Go-Live, CI verde, scripts SQL idempotentes e checklist live-mode |

---

## Fase 0 — ADRs, Catálogo de Planos e Segurança de Credenciais

**Objetivo:** Formalizar as decisões de arquitetura do gateway de pagamento, padronizar a versão da API Stripe e estabelecer boas práticas de credenciais antes de escrever código.

### Tarefas Detalhadas
1. **Criação dos ADRs em `docs/adr/`:**
   - **ADR-0048:** Arquitetura extensível de Gateway de Pagamento no módulo `Subscriptions` (portas de Checkout, Portal e Reconciliação, tabela `BillingCustomers` e catálogo de planos desacoplado do provedor).
   - **ADR-0049:** Integração inicial com a Stripe (API `2026-06-24.dahlia`, Checkout Sessions `mode: subscription`, Dynamic Payment Methods sem `payment_method_types`, Customer Portal, Restricted API Keys `rk_...`, idempotência e matriz de eventos de webhook).
2. **Definição do Cliente Stripe (`Liturg.Modules.Subscriptions.Infrastructure`):**
   - Adotar o SDK oficial **`Stripe.net`** (gerenciado via `Directory.Packages.props`) ou encapsular um cliente HTTP tipado com cabeçalho fixo `Stripe-Version: 2026-06-24.dahlia`, retries seguros e `Idempotency-Key` automática.
   - *Recomendação:* usar **`Stripe.net`** encapsulado estritamente dentro de `Liturg.Modules.Subscriptions.Infrastructure/Providers/Stripe/`, nunca expondo tipos do SDK para `Domain`, `Application` ou `Api`.
3. **Configuração de Credenciais e Variáveis de Ambiente (`.env.example` e `SubscriptionsOptions`):**
   - Evoluir `StripeSubscriptionOptions` mantendo retrocompatibilidade com as variáveis existentes e documentando **Restricted API Key (`rk_...`)** como padrão:
     - `SUBSCRIPTIONS_STRIPE_ENABLED=false`
     - `SUBSCRIPTIONS_STRIPE_API_KEY=` (aceita `rk_test_...` / `rk_live_...`; manter fallback de leitura para `SUBSCRIPTIONS_STRIPE_SECRET_KEY` para não quebrar ambientes existentes)
     - `SUBSCRIPTIONS_STRIPE_WEBHOOK_SECRET=` (`whsec_...`)
     - `SUBSCRIPTIONS_STRIPE_WEBHOOK_TOLERANCE_SECONDS=300`
     - `SUBSCRIPTIONS_STRIPE_PRICE_MONTHLY=` (`price_...`)
     - `SUBSCRIPTIONS_STRIPE_PRICE_ANNUAL=` (`price_...`)
     - `SUBSCRIPTIONS_STRIPE_TRIAL_DAYS=0` (opcional)
     - `SUBSCRIPTIONS_STRIPE_ALLOW_PROMOTION_CODES=true`
     - `SUBSCRIPTIONS_STRIPE_TAX_ENABLED=false` (`automatic_tax`)
     - `SUBSCRIPTIONS_STRIPE_PORTAL_CONFIGURATION_ID=` (opcional, `bpc_...`)
   - Definir permissões mínimas recomendadas para a **RAK (`rk_...`)**:
     - `Customers`: Write
     - `Checkout Sessions`: Write
     - `Subscriptions`: Read (ou Write se houver cancelamento/reconciliação via API)
     - `Billing Portal Sessions`: Write
     - `Prices` / `Products`: Read
     - `Invoices` / `Charges` / `Disputes`: Read (para resolução de webhooks e reconciliação)
4. **Prevenção de vazamento de chaves:**
   - Garantir que logs estruturados e `ProblemDetails` nunca exponham `rk_`, `sk_` ou `whsec_`.
   - Adicionar verificação de segredos (ex.: hook de pre-commit / step no CI) bloqueando commits com padrões `sk_live_`, `sk_test_`, `rk_live_`, `rk_test_`, `whsec_`.

---

## Fase 1 — Modelagem de Clientes de Cobrança e Portas de Gateway

**Objetivo:** Preparar o domínio, a persistência SQL e as abstrações multi-gateway sem quebrar nenhum contrato existente.

### Tarefas Detalhadas
1. **Evolução do Domínio (`Liturg.Modules.Subscriptions.Domain`):**
   - Criar value objects: `ExternalCustomerId` (`cus_...`), `CheckoutSessionUrl`, `BillingPortalUrl`, `SubscriptionPlanOption` (`PlanCode`, `DisplayName`, `BillingInterval`, `AmountCents`, `Currency`, `TrialDays`, `IsHighlighted`).
   - Criar entidade/agregado `BillingCustomer`: vincula `UserId` + `SubscriptionProvider` ↔ `ExternalCustomerId` (`CreatedAtUtc`, `UpdatedAtUtc`).
   - Definir portas abstratas multi-gateway:
     - `IPaymentPlanCatalog`: lista planos habilitados para o provedor ativo e resolve `PlanCode` → `ProviderPriceId`.
     - `IPaymentCheckoutGateway`: cria sessão de checkout (`CreateSubscriptionCheckoutAsync`) garantindo criação/reuso do `ExternalCustomerId`.
     - `IPaymentCustomerPortalGateway`: cria sessão do portal de autogestão (`CreatePortalSessionAsync`).
     - `ISubscriptionReconciliationGateway`: consulta estado atual da assinatura diretamente no provedor externo.
   - Garantir que `Subscription` suporte consulta/auditoria de cancelamento agendado (`CancelAtPeriodEnd` ou derivado de `Status == Canceled && CurrentPeriodEndUtc > now`).
2. **Persistência SQL (`Liturg.Modules.Subscriptions.Infrastructure` — schema `subscriptions`):**
   - Criar `BillingCustomerEntity` mapeada para `subscriptions.BillingCustomers` com índice único em `(UserId, Provider)` e índice único em `(Provider, ExternalCustomerId)`.
   - Adicionar coluna opcional `ExternalCustomerId` (ou lookup via `BillingCustomers`) para acelerar reconciliação de webhooks de `invoice.*` e `charge.*`.
   - Gerar nova EF Core Migration em `Liturg.Modules.Subscriptions.Infrastructure/Migrations/` e atualizar o script idempotente via `./scripts/generate-migration-scripts.sh`.
3. **TDD (Fase 1):**
   - Unitários: invariantes de `BillingCustomer`, `ExternalCustomerId`, resolução de planos em `IPaymentPlanCatalog`.
   - Integração (Testcontainers/SQL Server): unicidade `(UserId, Provider)` e `(Provider, ExternalCustomerId)` em `subscriptions.BillingCustomers`.

---

## Fase 2 — Fluxo de Checkout Dinâmico e Verificação Pós-Compra

**Objetivo:** Substituir a URL estática (`Subscriptions:WebCheckoutUrl`) por criação dinâmica e autenticada de **Stripe Checkout Sessions**, com amarração criptográfica/identitária ao usuário LITURG.

### Tarefas Detalhadas
1. **Endpoints Minimal API (`Liturg.Modules.Subscriptions.Api`):**
   - `GET /assinaturas/planos` *(Público ou Autenticado, rate limit `anonimo`)*:
     - Retorna os planos disponíveis (`PlanCode`, nome, periodicidade, preço formatado/centavos, moeda, trial, se o gateway web está habilitado) — sem vazar `price_...` interno caso desnecessário.
   - `POST /assinaturas/checkout` *(Autenticado, rate limit `autenticado`)*:
     - Request: `{ "planCode": "liturg_mensal", "returnPath": "/assistente" }` (validando `returnPath` contra lista branca de rotas relativas internas `/assistente`, `/conta` para evitar *Open Redirect*).
     - Impede checkout duplicado quando o usuário já possui assinatura `Active` ou `GracePeriod` (retorna `409 Conflict` com orientação para abrir o Customer Portal).
     - Cria ou recupera o `BillingCustomer` (`cus_...`) na Stripe usando o e-mail da conta LITURG (via contrato interno `IAccountReadService` ou claim `email` + `sub` do JWT, respeitando o isolamento entre módulos do ADR-0002).
     - Cria a **Checkout Session** na Stripe com:
       - `mode = "subscription"`
       - **Sem `payment_method_types`** (Dynamic Payment Methods habilitado)
       - `customer = externalCustomerId`
       - `client_reference_id = userId.ToString()`
       - `line_items = [{ price = priceId, quantity = 1 }]`
       - `subscription_data.metadata = { "user_id": userId, "plan_code": planCode }`
       - `metadata = { "user_id": userId, "plan_code": planCode }`
       - `subscription_data.trial_period_days` (se configurado e elegível — evitar múltiplos trials para o mesmo usuário)
       - `allow_promotion_codes` (conforme configuração)
       - `automatic_tax = { enabled = true }` (quando `SUBSCRIPTIONS_STRIPE_TAX_ENABLED=true`)
       - `success_url = "{WEB_PUBLIC_URL}{returnPath}?session_id={CHECKOUT_SESSION_ID}"`
       - `cancel_url = "{WEB_PUBLIC_URL}{returnPath}?checkout=canceled"`
       - `Idempotency-Key` com janela curta por `(userId, planCode)` para evitar sessões duplicadas em duplo clique.
     - Response `200 OK`: `{ "checkoutUrl": "https://checkout.stripe.com/...", "sessionId": "cs_...", "provider": "stripe" }`.
2. **Hardening de `POST /assinaturas/recibos/verificar` (`VerifyAndSyncStoreReceiptCommand` + `StripeReceiptVerifier`):**
   - Ao verificar `cs_...`, validar obrigatoriamente:
     - `session.Mode == "subscription"`
     - `session.PaymentStatus` em `["paid", "no_payment_required"]` (para trials)
     - Titularidade: `session.ClientReferenceId == userId` (ou `metadata["user_id"] == userId`, ou `session.CustomerId == billingCustomer.ExternalCustomerId`). Rejeitar com `403`/`422` se pertencer a outro usuário.
   - Persistir/atualizar `BillingCustomer` (`cus_...`) caso ainda não gravado.
   - Extrair `current_period_end` com fallback seguro para a estrutura da API **`2026-06-24.dahlia`** (`subscription.items.data[0].current_period_end`, com fallback para `subscription.current_period_end`).
   - Documentar todos os contratos com `<summary>` em português no OpenAPI/Scalar.
3. **TDD (Fase 2):**
   - Unitários: bloqueio de *Open Redirect* em `returnPath`, bloqueio de checkout duplicado para assinante ativo, validação de titularidade no `cs_...`, garantia em teste de contrato de que `payment_method_types` **nunca** é enviado no payload à Stripe.
   - Integração (Testcontainers + HTTP mock/double da Stripe): fluxo completo `POST /assinaturas/checkout` → `POST /assinaturas/recibos/verificar` → `GET /assinaturas/acesso` (`200 OK`).

---

## Fase 3 — Webhooks Stripe Robustos e Ciclo de Vida Completo

**Objetivo:** Garantir sincronização assíncrona 100% confiável e compatível com a Stripe API `2026-06-24.dahlia`, mesmo quando o usuário fecha o navegador durante o checkout ou ocorrem renovações, falhas de cobrança, trocas de plano, estornos e disputas.

### Tarefas Detalhadas
1. **Matriz Completa de Eventos Stripe (`POST /assinaturas/webhooks/stripe`):**

   | Evento Stripe | Ação no LITURG | Observações Técnicas (`2026-06-24.dahlia`) |
   | :--- | :--- | :--- |
   | `checkout.session.completed` | Ativa/cria `Subscription` + vincula `BillingCustomer` | Garante ativação mesmo se o cliente nunca retornar à `success_url`. Expandir/consultar `subscription` se necessário para obter `current_period_end`. |
   | `customer.subscription.created` | Cria ou sincroniza `Subscription` | Ler `current_period_end` em `items.data[0].current_period_end` (fallback raiz) e `metadata.user_id` / `BillingCustomers` via `customer`. |
   | `customer.subscription.updated` | Atualiza `PlanCode`, `CurrentPeriodEndUtc` e `Status` | Tratar `cancel_at_period_end = true` → `Canceled` (mantém acesso até o fim do ciclo); `status = past_due` → `GracePeriod`; `status = active/trialing` (incluindo reativação) → `Active`; `unpaid/incomplete_expired` → `Expired`. |
   | `customer.subscription.deleted` | Transiciona para `Expired` | Encerra acesso imediatamente após o término definitivo da assinatura. |
   | `invoice.paid` | Renova ciclo (`Active`) e atualiza `CurrentPeriodEndUtc` | Extrair `subscription` de `parent.subscription_details.subscription` (fallback `subscription`) e fim do ciclo de `lines.data[0].period.end`. |
   | `invoice.payment_failed` | Transiciona para `GracePeriod` | Mantém acesso durante retentativas (*Smart Retries* / *dunning* da Stripe) e exibe aviso na UI. |
   | `charge.refunded` | Avalia reembolso total → `Revoked` | Resolver assinatura via `invoice` → `subscription` (ou `customer` → `BillingCustomers`), já que `charge` não traz `subscription` diretamente. |
   | `charge.dispute.created` | Transiciona imediatamente para `Revoked` | Bloqueio imediato anti-chargeback; registrar log estruturado de alerta. |

2. **Regras de Resiliência e Ordem de Eventos:**
   - Manter deduplicação atômica por `(Provider, ExternalEventId)` em `subscriptions.ProcessedWebhookEvents`.
   - Tratar eventos fora de ordem (ex.: `invoice.paid` chegando antes de `checkout.session.completed`) resolvendo `UserId` via `metadata.user_id` ou lookup em `subscriptions.BillingCustomers` por `customer` (`cus_...`).
   - Retornar `200 OK` rapidamente para eventos irrelevantes ou já processados (evitando retentativas desnecessárias da Stripe) e `5xx` apenas em falhas transitórias reais de banco/infra.
   - Suportar enriquecimento sob demanda: quando um webhook não trouxer `current_period_end` ou `subscriptionId` completo (ex.: `checkout.session.completed` ou `charge.refunded`), consultar a API da Stripe server-side com timeout curto antes de gravar.
3. **Endurecimento de Segurança do Webhook:**
   - Manter validação de `Stripe-Signature` com comparação em tempo constante (`CryptographicOperations.FixedTimeEquals`) e janela de tolerância (`WebhookToleranceSeconds`).
   - Documentar configuração opcional de **IP allowlist dos IPs oficiais de webhook da Stripe** no proxy reverso (Cloudflare/Nginx) como defesa em profundidade.
4. **TDD (Fase 3):**
   - Unitários com fixtures JSON reais no formato `2026-06-24.dahlia` cobrindo todos os 8 eventos da matriz, incluindo `checkout.session.completed`, `invoice.paid` com `parent.subscription_details`, `charge.dispute.created`, assinatura inválida (`401`) e timestamp expirado.
   - Integração (Testcontainers): reenvio duplicado do mesmo `evt_...` (idempotência), sequência fora de ordem e transição `Active → GracePeriod → Active` (recuperação de pagamento) e `Active → Canceled → Expired`.

---

## Fase 4 — Portal do Assinante (Stripe Customer Portal) e Gestão em `/conta`

**Objetivo:** Permitir autogestão completa da assinatura sem construir formulários de cartão ou lógica manual de proration/cancelamento.

### Tarefas Detalhadas
1. **Backend — `POST /assinaturas/portal` (`Liturg.Modules.Subscriptions.Api`):**
   - Endpoint autenticado (`RequireAuthorization`, rate limit `autenticado`).
   - Request: `{ "returnPath": "/conta" }` (validado contra rotas relativas permitidas).
   - Localiza `BillingCustomer` (`cus_...`) do usuário autenticado. Se não existir (ex.: assinatura manual/cortesia ou mobile), retorna erro previsível `ProblemDetails` (`404`/`422`) com mensagem clara.
   - Cria sessão no **Stripe Billing Portal** (`billing_portal.sessions.create`) com `customer`, `return_url = "{WEB_PUBLIC_URL}{returnPath}"` e `configuration` (se `SUBSCRIPTIONS_STRIPE_PORTAL_CONFIGURATION_ID` estiver definido).
   - Response `200 OK`: `{ "portalUrl": "https://billing.stripe.com/..." }`.
2. **Configuração do Portal no Stripe Dashboard:**
   - Habilitar: atualização de método de pagamento, visualização/download de faturas, cancelamento ao final do período (`cancel_at_period_end`), reativação antes do vencimento e troca entre planos Mensal ↔ Anual com *proration* automática.
   - Configurar *branding* do portal alinhado à identidade visual do LITURG (cores, logotipo, link de termos e privacidade `/termos` e `/privacidade`).
3. **UI — Seção/Aba *Assinatura* em `/conta` (`Liturg.Client.Shared` + `Liturg.UI.Razor`):**
   - Exibir cartão de status da assinatura na página `/conta`:
     - **Sem assinatura:** resumo dos benefícios (Assistente Bíblico e Catequético + experiência sem anúncios) + botão **"Assinar plano LITURG"**.
     - **Ativa (`Active`):** nome do plano, provedor (`Stripe`, `Google Play`, `Apple` ou `Cortesia`), próxima renovação (`CurrentPeriodEndUtc`) e botão **"Gerenciar assinatura"** (abre o Stripe Customer Portal quando `Provider == Stripe`).
     - **Carência (`GracePeriod`):** banner de atenção informando falha na cobrança + botão prioritário **"Atualizar forma de pagamento"** apontando direto para o Customer Portal.
     - **Cancelada vigente (`Canceled` com acesso ativo):** exibe *"Acesso garantido até DD/MM/AAAA"* + botão **"Reativar assinatura"** no Portal.
     - **Expirada/Revogada:** exibe status encerrado + CTA para assinar novamente.
4. **TDD (Fase 4):**
   - Unitários e integração de `POST /assinaturas/portal` (sucesso, usuário sem `BillingCustomer`, assinatura `Manual` sem portal Stripe, validação de `returnPath`).
   - `bUnit`: renderização de cada estado (`Active`, `GracePeriod`, `Canceled`, `Expired`, sem assinatura) na UI de `/conta`.

---

## Fase 5 — Experiência de Ponta a Ponta nos Clientes (Web/PWA & Mobile)

**Objetivo:** Conectar `Liturg.Web.Client`, `Liturg.Client.Shared`, `Liturg.UI.Razor` e `Liturg.Mobile` aos novos endpoints com UX fluida e conformidade com as lojas mobile.

### Tarefas Detalhadas
1. **Cliente HTTP e Estado Compartilhado (`Liturg.Client.Shared`):**
   - Estender `SubscriptionsApiClient` com:
     - `GetPlansAsync(CancellationToken ct)` → `GET /assinaturas/planos`
     - `CreateCheckoutSessionAsync(string planCode, string returnPath, CancellationToken ct)` → `POST /assinaturas/checkout`
     - `CreatePortalSessionAsync(string returnPath, CancellationToken ct)` → `POST /assinaturas/portal`
   - Estender `SubscriptionStateService` e `ISubscriptionPurchaseClient` para aceitar `planCode` selecionado e abrir o Customer Portal.
2. **Atualização do `WebSubscriptionPurchaseClient` (`Liturg.Web.Client`):**
   - Substituir o redirecionamento estático por chamada a `SubscriptionsApiClient.CreateCheckoutSessionAsync(planCode, returnPath, ct)` e redirecionar o navegador para `checkoutUrl` (`NavigationManager.NavigateTo(url, forceLoad: true)`).
   - Remover a dependência obrigatória de `Subscriptions:WebCheckoutUrl` estático no `appsettings.json` do Web Client (o servidor decide se Stripe está habilitado via `GET /assinaturas/planos`).
3. **Evolução do Paywall (`AssistantPaywall.razor` + `AssistantPageView.razor`):**
   - Permitir seleção de plano (**Mensal** vs. **Anual** com destaque de economia) carregado dinamicamente de `GET /assinaturas/planos`.
   - Tratar todos os parâmetros de retorno na URL:
     - `?session_id=cs_...`: exibir estado *"Confirmando sua assinatura..."*, chamar `VerifyReceiptAndRefreshAsync("stripe", sessionId, ...)` e limpar o `session_id` da barra de endereço (`replace: true`) após confirmação; em caso de atraso do webhook/pagamento assíncrono, oferecer retentativa breve com botão *"Verificar novamente"*.
     - `?checkout=canceled`: exibir aviso discreto (*"Assinatura não concluída. Você pode tentar novamente quando desejar."*) e limpar a query string.
   - Garantir ocultação imediata de anúncios (`Google AdSense`) assim que `SubscriptionStateService.HasActiveAccess` tornar-se `true`.
4. **Conformidade Mobile (`Liturg.Mobile` — Android/iOS):**
   - Manter a arquitetura *cross-platform* de entitlements (ADR-0034): quem assina na Web via Stripe já recebe acesso automático no app Mobile ao logar na mesma conta.
   - Não exibir links de checkout Stripe externo dentro dos binários Android/iOS enquanto as políticas da Google Play / App Store exigirem cobrança in-app nativa (manter `MauiSubscriptionPurchaseClient` desacoplado e pronto para plugar Google Play Billing / StoreKit em fase dedicada).
5. **TDD (Fase 5):**
   - `bUnit`: seleção de plano no `AssistantPaywall`, fluxo de retorno com `?session_id=` e `?checkout=canceled`, banner de `GracePeriod`, e verificação de fronteiras em `ClientUiBoundaryTests` (zero referência a `Stripe.net` ou `Infrastructure` nos projetos de cliente).

---

## Fase 6 — Observabilidade, Backoffice, Testes E2E (Stripe CLI) e Go-Live

**Objetivo:** Tornar a operação financeira auditável, testada de ponta a ponta em sandbox com Stripe CLI e segura para ir ao ar em produção.

### Tarefas Detalhadas
1. **Observabilidade Nativa (`Liturg.Modules.Subscriptions`):**
   - Métricas (`System.Diagnostics.Metrics`, meter `Liturg.Subscriptions`):
     - `liturg.subscriptions.checkout.created` (tags: `provider`, `plan_code`)
     - `liturg.subscriptions.checkout.verified` (tags: `provider`, `outcome`)
     - `liturg.subscriptions.webhook.received` (tags: `provider`, `event_type`, `apply_status`)
     - `liturg.subscriptions.portal.created` (tags: `provider`)
   - Logs estruturados via `[LoggerMessage]` (sem PII sensível nem chaves), destacando alertas de `charge.dispute.created`, `invoice.payment_failed` e assinatura de webhook inválida.
2. **Integração com o Backoffice (`Liturg.Modules.Backoffice` + `Liturg.Backoffice`):**
   - Exibir `ExternalCustomerId` (`cus_...`), `ExternalSubscriptionId` (`sub_...`) e últimos webhooks processados na visão 360° do usuário (`/usuarios/{Id}` → aba *Assinatura*).
   - Adicionar ação auditada (papel `Support`/`Admin`, com motivo obrigatório em `AdminAuditLogs`): `POST /api/v1/admin/users/{id}/subscription/reconcile` para forçar sincronização do status diretamente na API da Stripe em casos de atendimento.
3. **Testes Ponta a Ponta em Ambiente Local com Stripe CLI:**
   - Documentar guia prático (`docs/subscriptions/guia-stripe-dev.md`):
     1. Criar sandbox instantâneo (ou usar conta test-mode): `stripe sandbox create`
     2. Criar Product + Prices (Mensal/Anual) em BRL no modo teste e preencher `SUBSCRIPTIONS_STRIPE_PRICE_*` no `.env`.
     3. Encaminhar webhooks para a API local:
        ```bash
        stripe listen --forward-to http://localhost:5001/assinaturas/webhooks/stripe
        ```
     4. Copiar o `whsec_...` gerado para `SUBSCRIPTIONS_STRIPE_WEBHOOK_SECRET` no `.env`.
     5. Executar o fluxo real no navegador (`http://localhost:5148/assistente` → Checkout Stripe com cartão de teste `4242...` → retorno com `session_id` → acesso liberado ao Assistente → `/conta` → Customer Portal → cancelamento).
     6. Disparar eventos de borda com `stripe trigger invoice.payment_failed`, `stripe trigger invoice.paid`, `stripe trigger customer.subscription.deleted`.
     7. Inspecionar chamadas e validar permissões da RAK (`rk_test_...`) com `stripe logs tail`.
4. **Impostos, Conformidade e Go-Live em Produção (`docs/subscriptions/rollout-checklist.md`):**
   - **Tributação:** avaliar habilitação de **Stripe Tax** (`automatic_tax`) ou coleta de CPF/CNPJ (`tax_id_collection`) conforme enquadramento fiscal da operação no Brasil.
   - **Segurança da Conta Stripe:** exigir 2FA via **Passkey ou Authenticator App** (evitar SMS) para todos os operadores do Dashboard; configurar **IP allowlist** na RAK de produção (`rk_live_...`) restringindo ao IP de saída do servidor do `Liturg.ApiHost`.
   - **Ambiente de Produção (`docker-compose.prod.yml`):**
     - Repassar novas variáveis `SUBSCRIPTIONS_STRIPE_*` ao container `api`.
     - Configurar endpoint de webhook live no Stripe Dashboard (`https://api.liturg.exemplo/assinaturas/webhooks/stripe`) assinando apenas os eventos da matriz da Fase 3, na versão **`2026-06-24.dahlia`**.
     - Aplicar `05-subscriptions.idempotent.sql` gerado pelo CI antes de ligar `SUBSCRIPTIONS_STRIPE_ENABLED=true`.
   - **Teste Smoke em Produção:** realizar 1 assinatura real com cupom 100% (ou valor simbólico + reembolso), validar ativação, acesso ao Assistente, Customer Portal e revogação via webhook `charge.refunded`.

---

## Checklist de Conclusão (Definition of Done)

- [ ] ADRs `0048` e `0049` documentados em `docs/adr/`.
- [ ] Portas de gateway (`IPaymentCheckoutGateway`, `IPaymentCustomerPortalGateway`, `IPaymentPlanCatalog`, `ISubscriptionReconciliationGateway`) desacopladas de tipos do SDK Stripe.
- [ ] Tabela `subscriptions.BillingCustomers` criada via migration e refletida em `05-subscriptions.idempotent.sql`.
- [ ] `POST /assinaturas/checkout` cria Checkout Session (`mode: subscription`) **sem `payment_method_types`** (Dynamic Payment Methods), com `customer`, `client_reference_id`, `metadata` e `Idempotency-Key`.
- [ ] `POST /assinaturas/recibos/verificar` valida titularidade (`userId`) e `payment_status` antes de ativar o entitlement.
- [ ] `POST /assinaturas/webhooks/stripe` compatível com API **`2026-06-24.dahlia`**, tratando todos os 8 eventos da matriz de forma idempotente e com validação criptográfica de `Stripe-Signature`.
- [ ] `POST /assinaturas/portal` e seção *Assinatura* em `/conta` permitindo gerenciar cartão, faturas, troca de plano e cancelamento.
- [ ] Chaves configuradas como **Restricted API Keys (`rk_...`)** exclusivamente em variáveis de ambiente/cofre, nunca em código ou clientes.
- [ ] Fluxo ponta a ponta validado com **Stripe CLI** (`stripe listen` / `stripe trigger`) e suíte `dotnet test Liturg.slnx` (Unit, UI e Integration) 100% verde no CI.
- [ ] Checklist de Go-Live em produção (`docs/subscriptions/rollout-checklist.md`) validado com teste smoke real.
