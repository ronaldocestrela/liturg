# Segurança Operacional de Webhooks Stripe — LITURG

> **Referências:** [ADR-0050](../adr/0050-integracao-stripe-checkout-portal-e-seguranca.md) · [Stripe Webhook Security](https://docs.stripe.com/webhooks#verify-events) · [Stripe Official IPs](https://docs.stripe.com/ips)

## 1. Controles Obrigatórios na Aplicação (`Liturg.ApiHost`)

O endpoint `POST /assinaturas/webhooks/stripe` aplica as seguintes camadas de proteção nativas:

1. **Verificação criptográfica HMAC-SHA256 (`Stripe-Signature`):**
   - Valida a assinatura `v1` contra `SUBSCRIPTIONS_STRIPE_WEBHOOK_SECRET` (`whsec_...`) usando comparação em tempo constante (`CryptographicOperations.FixedTimeEquals`), prevenindo ataques de *timing*.
   - Aplica janela máxima de tolerância no timestamp `t` (`SUBSCRIPTIONS_STRIPE_WEBHOOK_TOLERANCE_SECONDS`, padrão `300s`), mitigando ataques de *replay*.
   - Qualquer falha de assinatura ou timestamp retorna `401 Unauthorized` com `ProblemDetails` e registra aviso estruturado sem expor o segredo.
2. **Idempotência transacional (`subscriptions.ProcessedWebhookEvents`):**
   - Deduplicação atômica por `(Provider, ExternalEventId)` garantindo processamento *at-most-once* mesmo sob entregas duplicadas ou concorrentes.
3. **Semântica HTTP correta para retentativas:**
   - `200 OK` para eventos processados, duplicados, irrelevantes (`Ignored`), reembolsos parciais ou transições obsoletas pós-revogação.
   - `503 Service Unavailable` exclusivamente em falhas transitórias de enriquecimento/infraestrutura para acionar o *exponential backoff* da Stripe.
4. **Rate Limiting dedicado:**
   - Política `webhook` do `RateLimiter` do ASP.NET Core (.NET 10) isolada das cotas de usuários finais.

---

## 2. Defesa em Profundidade: IP Allowlist no Proxy Reverso (Opcional)

Como camada complementar à verificação criptográfica de `Stripe-Signature`, é recomendável restringir o acesso ao caminho `/assinaturas/webhooks/stripe` no proxy reverso aos endereços IP oficiais de envio de webhooks da Stripe.

> [!IMPORTANT]
> **Nunca** confie apenas em IP allowlist: a verificação de `Stripe-Signature` continua obrigatória. Além disso, mantenha a lista sincronizada com o feed oficial da Stripe (`https://stripe.com/files/ips/ips_webhooks.json` / `https://stripe.com/files/ips/ips_webhooks.txt`), pois novos endereços podem ser anunciados periodicamente.

### Exemplo — Cloudflare WAF (Custom Rule)

Crie uma regra **Custom Rule** no Cloudflare WAF aplicada ao hostname da API (`api.liturg.app`):

- **Expressão:**
  ```text
  (http.request.uri.path eq "/assinaturas/webhooks/stripe") and not (ip.src in $stripe_webhook_ips)
  ```
- **Ação:** `Block`
- **Lista gerenciada (`$stripe_webhook_ips`):** populada a partir de `https://stripe.com/files/ips/ips_webhooks.txt` (atualizar via automação/CI ou revisão operacional antes de alterações anunciadas pela Stripe).

### Exemplo — Nginx (Reverse Proxy)

Crie um arquivo incluído `/etc/nginx/conf.d/stripe-webhook-ips.conf` gerado a partir de `https://stripe.com/files/ips/ips_webhooks.txt`:

```nginx
# /etc/nginx/conf.d/stripe-webhook-ips.conf
# Atualizar a partir de https://stripe.com/files/ips/ips_webhooks.txt
allow 3.18.12.63;
allow 3.130.192.231;
# ... demais IPs oficiais de webhook da Stripe ...
deny all;
```

E aplique apenas na rota do webhook da Stripe:

```nginx
location = /assinaturas/webhooks/stripe {
    include /etc/nginx/conf.d/stripe-webhook-ips.conf;

    proxy_pass http://liturg_api:8080;
    proxy_set_header Host $host;
    proxy_set_header X-Real-IP $remote_addr;
    proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
    proxy_set_header X-Forwarded-Proto $scheme;
}
```

---

## 3. Rotação Segura de `whsec_...` e Eventos Assinados

- **Eventos recomendados no Stripe Dashboard (versão `2026-06-24.dahlia`):**
  - `checkout.session.completed`
  - `customer.subscription.created`
  - `customer.subscription.updated`
  - `customer.subscription.deleted`
  - `invoice.paid`
  - `invoice.payment_failed`
  - `charge.refunded`
  - `charge.dispute.created`
- **Rotação de segredo:** ao rotacionar o *signing secret* no Stripe Dashboard, atualize `SUBSCRIPTIONS_STRIPE_WEBHOOK_SECRET` no cofre de segredos / variáveis de ambiente do `Liturg.ApiHost` durante a janela de transição e valide com um evento de teste.
- **Zero vazamento de credenciais:** nunca registre `whsec_...`, `rk_...` ou `sk_...` em arquivos versionados, logs ou `ProblemDetails` (verificado automaticamente por `./scripts/check-stripe-secrets.sh`).
