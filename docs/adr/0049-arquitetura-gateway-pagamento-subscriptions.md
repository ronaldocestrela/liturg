# ADR-0049: Arquitetura extensível de Gateway de Pagamento e catálogo de planos no módulo Subscriptions

## Status

Aceito

## Contexto

A [ADR-0034](0034-entitlements-assinaturas-e-provedores-pagamento.md) estabeleceu a fundação de *entitlements* no módulo `Liturg.Modules.Subscriptions` (`Subscription`, `ProcessedWebhookEvents`, política `RequireActiveSubscription`, verificação de recibos e webhooks). Contudo, o fluxo de contratação na Web ainda dependia de uma URL estática no cliente (`Subscriptions:WebCheckoutUrl`), sem criação autenticada de sessão de pagamento no servidor, sem vínculo persistido entre `UserId` e o identificador de cliente no provedor externo (`cus_...`), sem catálogo estruturado de planos e sem portal de autogestão.

Além disso, o LITURG distribui clientes em **Web/PWA**, **Android** e **iOS** e pode incorporar novos provedores de cobrança no futuro (Google Play Billing, Apple App Store / StoreKit ou gateways locais) sem acoplar casos de uso, domínio ou interface ao SDK de um provedor específico.

## Decisão

1. **Portas abstratas multi-gateway em `Domain`/`Application`:**
   - O módulo `Liturg.Modules.Subscriptions` evoluirá com portas desacopladas de qualquer SDK de pagamento, resolvidas por `SubscriptionProvider`:
     - `IPaymentPlanCatalog`: expõe os planos habilitados e resolve `PlanCode` para o identificador externo (`ProviderPriceId`).
     - `IPaymentCheckoutGateway`: cria sessões de contratação recorrente garantindo criação/reuso do identificador de cliente externo.
     - `IPaymentCustomerPortalGateway`: gera sessões de autogestão (troca de cartão, faturas, alteração de plano e cancelamento).
     - `ISubscriptionReconciliationGateway`: consulta o estado autoritativo da assinatura diretamente no provedor externo para reconciliação operacional e administrativa.
   - Todas as operações previsíveis das portas retornam `Result<T>` (`Liturg.SharedKernel`), nunca lançando exceções para fluxo esperado de validação, provedor desabilitado ou falha externa.
2. **Persistência de clientes de cobrança (`subscriptions.BillingCustomers`):**
   - O schema `subscriptions` manterá o mapeamento persistente `(UserId, Provider) ↔ ExternalCustomerId` com unicidade composta tanto em `(UserId, Provider)` quanto em `(Provider, ExternalCustomerId)`.
   - Esse vínculo impede criação de clientes duplicados no gateway, viabiliza o portal de autogestão e permite reconciliar webhooks assíncronos (`invoice.*`, `charge.*`) mesmo fora de ordem.
3. **Catálogo estático de planos com metadados em configuração (`appsettings.json` / `.env`):**
   - Os metadados de exibição dos planos (`PlanCode`, nome editorial em Português, periodicidade, valor em centavos, moeda `BRL`, dias de *trial* e destaque visual) são configurados estaticamente no servidor (`Subscriptions:Stripe:Plans`), vinculados aos respectivos identificadores externos (`PriceId`) injetados via variáveis de ambiente (`.env`).
   - Essa abordagem garante resposta determinística e sem latência externa em `GET /assinaturas/planos`, mantendo o controle de cobrança real centralizado no `PriceId` do provedor.
4. **Fronteiras estritas do monólito e dos clientes (ADR-0002 / ADR-0005):**
   - SDKs e clientes HTTP de gateways residem exclusivamente em `Liturg.Modules.Subscriptions.Infrastructure/Providers/<Provedor>/`.
   - Projetos de `Domain`, `Application`, `Api` e todos os clientes (`Liturg.Web`, `Liturg.Web.Client`, `Liturg.UI.Razor`, `Liturg.Client.Shared`, `Liturg.Client.Device`, `Liturg.Mobile`, `Liturg.Backoffice`) **nunca** referenciam SDKs de pagamento nem camadas `Infrastructure`. Essa fronteira é validada automaticamente por testes arquiteturais na suíte unitária.

## Consequências

- **Extensibilidade real:** novos gateways podem ser plugados implementando as portas de infraestrutura sem alterar casos de uso, contratos HTTP públicos ou componentes Razor.
- **Baixa latência e previsibilidade no catálogo:** a listagem de planos não depende de chamadas síncronas à rede externa para renderizar o paywall, exigindo apenas alinhamento operacional entre os valores exibidos em `appsettings.json` e os `Prices` cadastrados no provedor.
- **Privacidade preservada (ADR-0018 / ADR-0034):** nenhum dado de cartão de crédito, CVV ou dado bancário transita ou é persistido no LITURG — apenas identificadores opacos de cliente/assinatura (`ExternalCustomerId`, `ExternalSubscriptionId`) e estado de entitlement.
