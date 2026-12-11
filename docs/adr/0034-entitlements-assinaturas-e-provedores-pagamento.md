# ADR-0034: Controle de acesso de assinantes (*Entitlements*) no backend e integração com provedores de pagamento

## Status

Aceito

## Contexto

O Assistente de IA Conversacional do LITURG (ADR-0032) envolve custos variáveis de inferência por requisição e será disponibilizado exclusivamente para **assinantes pagos**, que também passam a usufruir da remoção de anúncios (`AdMob`/`AdSense`).

Validar o status de assinatura apenas nos clientes (Web/PWA ou Mobile) seria facilmente contornável por chamadas diretas à API. Da mesma forma, embutir o status de assinatura como claim estática dentro do JWT de acesso (que possui validade padrão de 15 minutos, conforme a [ADR-0018](0018-identidade-jwt-e-dado-pessoal.md)) introduziria atrasos indesejados tanto na liberação imediata após a compra quanto na revogação em casos de estorno ou expiração.

Além disso, o aplicativo distribui clientes em **Android** (Google Play), **iOS** (Apple App Store) e **Web/PWA**, exigindo conformidade com as políticas de cobrança in-app das lojas mobile sem abrir mão de checkout web e sem acoplar o domínio a um único gateway ou a um intermediário pago de terceiros.

## Decisão

1. **Fonte de verdade exclusiva no backend (`Liturg.Modules.Subscriptions`):**
   - Toda decisão de autorização sobre recursos pagos ocorre no servidor, por meio do contrato interno `ISubscriptionAccessService.HasActiveSubscriptionAsync(Guid userId, CancellationToken ct)` (retornando `Result<SubscriptionAccessDto>`) e do filtro/política `RequireActiveSubscription` no `Liturg.ApiHost`.
   - Requisições de usuários autenticados sem assinatura ativa recebem `403 Forbidden` padronizado via `ProblemDetails` (ADR-0006).
   - O estado de assinatura retornado aos clientes (`GET /assinaturas/atual` ou equivalente) serve apenas para controle de interface (paywall, botão de assinatura e ocultação de anúncios), nunca como prova de autorização.
2. **Entitlement vinculado à Conta LITURG (*cross-platform*):**
   - A assinatura é associada ao `UserId` autenticado do módulo `Account` (ADR-0018), exigindo login prévio antes de iniciar qualquer fluxo de compra.
   - Uma vez ativa no backend, a assinatura concede acesso ao Assistente e aos demais benefícios em todas as plataformas (Web, Android e iOS) onde o usuário estiver autenticado com a mesma conta.
3. **Integração direta com provedores atrás de abstrações configuráveis por `.env`:**
   - O módulo `Subscriptions` suportará os canais `GooglePlay` (Google Play Billing), `AppleAppStore` (StoreKit) e `Stripe` (Web) por meio de abstrações de infraestrutura (como `ISubscriptionReceiptVerifier` e manipuladores de webhook por provedor), sem depender de um agregador pago intermediário.
   - Seguindo o padrão da [ADR-0030](0030-exibicao-condicional-login-social-por-env.md), cada provedor será habilitado condicionalmente via configuração/variáveis de ambiente no `Liturg.ApiHost`, retornando falha previsível quando desabilitado ou não configurado e permitindo dublês determinísticos em testes unitários e de integração.
4. **Máquina de estados e sincronização dupla (Recibo + Webhook):**
   - A entidade `Subscription` modelará explicitamente os estados:
     - **Acesso permitido:** `Active`, `GracePeriod` (período de carência em retentativa de cobrança) e `Canceled` enquanto `CurrentPeriodEndUtc > now` (renovação desativada, mas ciclo já pago ainda vigente).
     - **Acesso negado (`403`):** `Expired` e `Revoked` (estorno/reembolso com revogação imediata).
   - A atualização do estado ocorrerá por duas vias complementares:
     - **Verificação síncrona pós-compra:** endpoint autenticado (`VerifyAndSyncStoreReceiptCommand`) valida o recibo/sessão junto ao provedor para liberar o acesso imediatamente após a confirmação da compra.
     - **Webhooks assíncronos e idempotentes:** endpoints dedicados recebem notificações de renovação, falha de pagamento, cancelamento e estorno com validação obrigatória de assinatura criptográfica (HMAC/JWS conforme o provedor) e deduplicação por identificador de evento.
5. **Isolamento modular e privacidade de dados financeiros:**
   - O módulo `Liturg.Modules.Subscriptions` manterá schema dedicado `subscriptions` no SQL Server. Outros módulos (como `Liturg.Modules.Assistant`) consumirão exclusivamente a interface `ISubscriptionAccessService`, preservando as fronteiras do monólito modular (ADR-0002) e o isolamento de clientes via HTTP (ADR-0005).
   - Em alinhamento com a [ADR-0018](0018-identidade-jwt-e-dado-pessoal.md), o LITURG **não armazena dados de cartão de crédito, CVV ou dados bancários**, persistindo apenas metadados de entitlement (`UserId`, `Provider`, `PlanCode`, `ExternalSubscriptionId`, `Status`, `CurrentPeriodEndUtc` e auditoria de atualização).

## Consequências

- **Segurança e consistência imediata:** compras são liberadas instantaneamente após validação do recibo e estornos/expirações bloqueiam o acesso sem depender da expiração do JWT de 15 minutos.
- **Portabilidade entre dispositivos:** o assinante paga uma única vez em qualquer canal suportado e usa o Assistente tanto no celular quanto na Web.
- **Menor custo recorrente, maior responsabilidade de manutenção:** integrar diretamente Google Play, App Store e Stripe elimina taxas de agregadores terceiros, mas exige manter os verificadores de recibo, validação de webhooks e testes de contrato de cada provedor atualizados conforme evoluções das APIs das lojas.
- **Testabilidade garantida:** o uso de abstrações de provedor permite cobrir integralmente transições de estado, webhooks idempotentes e bloqueios `403`/`200` nos testes unitários e de integração sem chamadas externas reais.
