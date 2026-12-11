# ADR-0050: Integração inicial com a Stripe (API 2026-06-24.dahlia, Checkout, Customer Portal e segurança de credenciais)

## Status

Aceito

## Contexto

Com a arquitetura multi-gateway formalizada na [ADR-0049](0049-arquitetura-gateway-pagamento-subscriptions.md), a **Stripe** será o primeiro gateway de pagamento completo em produção para assinaturas recorrentes Web/PWA do LITURG.

A integração precisa atender simultaneamente a requisitos de segurança financeira, conformidade com as versões recentes da API da Stripe e governança técnica do repositório (`agents.md`):
- Evitar o uso de chaves secretas irrestritas (`sk_...`) quando o princípio do menor privilégio pode ser aplicado;
- Fixar explicitamente a versão da API Stripe para impedir quebras silenciosas em payloads de assinatura e faturas (`items.data[0].current_period_end`, `parent.subscription_details.subscription`);
- Eliminar a coleta de dados de cartão no aplicativo e maximizar meios de pagamento elegíveis sem acoplamento manual;
- Impedir vazamento acidental de credenciais em código-fonte, logs estruturados, `ProblemDetails` ou histórico Git.

## Decisão

1. **SDK oficial `Stripe.net` encapsulado e API fixada em `2026-06-24.dahlia`:**
   - Adotar o pacote **`Stripe.net` (`52.1.0`)**, gerenciado centralmente em `Directory.Packages.props` e referenciado **exclusivamente** por `Liturg.Modules.Subscriptions.Infrastructure`.
   - Encapsular toda interação com o SDK dentro de `Liturg.Modules.Subscriptions.Infrastructure/Providers/Stripe/` (começando por `StripeClientFactory` e `StripeSecretRedactor`), utilizando `IHttpClientFactory` com timeout curto, retries seguros de rede e cabeçalho/versão fixada em **`2026-06-24.dahlia`**.
   - Enviar `Idempotency-Key` determinística em todas as operações mutáveis (`POST`) contra a Stripe.
2. **Checkout Sessions (`mode: subscription`), Dynamic Payment Methods e Customer Portal:**
   - Contratações recorrentes utilizam **Stripe Checkout Sessions** (`mode: "subscription"`) sobre objetos **Price** (`price_...`, nunca o objeto depreciado `Plan`), vinculadas ao `BillingCustomer` (`customer`), `client_reference_id` e `metadata` (`user_id`, `plan_code`).
   - **Proibição de `payment_method_types`:** nenhuma chamada à API da Stripe no LITURG enviará o parâmetro `payment_method_types`, habilitando **Dynamic Payment Methods** gerenciados pelo Stripe Dashboard (ou via `payment_method_configurations` / `excluded_payment_method_types` quando necessário).
   - Toda autogestão de assinatura (troca de cartão, faturas, alteração de plano Mensal ↔ Anual e cancelamento ao final do ciclo) é delegada ao **Stripe Customer Portal**.
3. **Restricted API Keys (`rk_...`) com princípio do menor privilégio:**
   - Padronizar `SUBSCRIPTIONS_STRIPE_API_KEY` para aceitar **Restricted API Keys (`rk_test_...` / `rk_live_...`)**, mantendo fallback de leitura para `SUBSCRIPTIONS_STRIPE_SECRET_KEY` apenas por retrocompatibilidade com ambientes existentes.
   - Permissões mínimas recomendadas para a RAK:
     - `Customers`: Write
     - `Checkout Sessions`: Write
     - `Subscriptions`: Read (ou Write quando houver cancelamento/reconciliação via API)
     - `Billing Portal Sessions`: Write
     - `Prices` e `Products`: Read
     - `Invoices`, `Charges` e `Disputes`: Read
   - Credenciais residem exclusivamente em variáveis de ambiente / cofre de segredos (nunca em `appsettings.json`, código-fonte ou clientes Web/Mobile).
4. **Segurança de webhooks e matriz de eventos:**
   - Manter validação obrigatória de `Stripe-Signature` com comparação em tempo constante (`CryptographicOperations.FixedTimeEquals`), janela de tolerância configurável (`SUBSCRIPTIONS_STRIPE_WEBHOOK_TOLERANCE_SECONDS`, padrão `300s`) e deduplicação transacional em `subscriptions.ProcessedWebhookEvents`.
   - Tratar integralmente os 8 eventos do ciclo de vida na versão `2026-06-24.dahlia`: `checkout.session.completed`, `customer.subscription.created`, `customer.subscription.updated`, `customer.subscription.deleted`, `invoice.paid`, `invoice.payment_failed`, `charge.refunded` e `charge.dispute.created`.
5. **Prevenção de vazamento de segredos em runtime e no repositório:**
   - Introduzir `StripeSecretRedactor` para mascarar padrões `rk_live_*`, `rk_test_*`, `sk_live_*`, `sk_test_*` e `whsec_*` em mensagens de diagnóstico/log antes de qualquer emissão.
   - Versionar o script `scripts/check-stripe-secrets.sh`, o hook local `.githooks/pre-commit` (`--staged`) e um passo obrigatório no CI (`.github/workflows/ci-tests.yml`) bloqueando commits que contenham chaves reais da Stripe (diferenciando-as de fixtures sintéticas curtas em `tests/`).

## Consequências

- **Redução drástica do raio de impacto:** o uso de RAK (`rk_...`) restringe o escopo de acesso caso uma credencial seja rotacionada ou comprometida, e o encapsulamento impede qualquer vazamento do SDK para o domínio ou clientes.
- **Compatibilidade garantida com `2026-06-24.dahlia`:** o `Stripe.net` `52.1.0` acompanha os contratos nativos dessa versão de API, reduzindo parsing manual frágil e facilitando a evolução das Fases 1 a 6.
- **Governança contínua:** desenvolvedores precisam ativar o hook local (`git config core.hooksPath .githooks`) para feedback imediato antes do commit, enquanto o CI atua como barreira obrigatória em todos os pushes e pull requests.
