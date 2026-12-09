# ADR-0044: Privacidade (LGPD), visão 360° e overrides administrativos no Backoffice

## Status

Aceito (complementa [ADR-0034](0034-entitlements-assinaturas-e-provedores-pagamento.md), [ADR-0038](0038-orquestracao-rag-cotas-e-adaptador-chat.md), [ADR-0041](0041-modulo-backoffice-e-isolamento.md), [ADR-0042](0042-seguranca-administrativa-rbac-e-auditoria.md) e [ADR-0043](0043-ledger-imutavel-llm-e-ciclo-de-vida-conta.md))

## Contexto

Com a exposição das APIs administrativas de gestão de usuários, assinaturas, cotas de LLM e trilha de auditoria (`Fase 3` do Backoffice sob `/api/v1/admin/*`), é necessário formalizar:

1. **Conformidade com privacidade e LGPD:** operadores de suporte, análise e administração precisam diagnosticar contas, assinaturas e consumo do Assistente sem jamais ter acesso ao conteúdo textual das conversas espirituais/catequéticas dos fiéis ou a credenciais sensíveis (hashes de senha e tokens brutos).
2. **Concessão e revogação manual de assinaturas (cortesia/suporte):** o módulo `Subscriptions` suportava apenas provedores externos (`GooglePlay`, `AppleAppStore`, `Stripe`), sem mecanismo auditado para concessão manual de acesso nem vínculo de histórico de webhooks processados por conta de usuário.
3. **Ajuste temporário de cotas individuais de LLM:** as cotas diárias de mensagens e mensais de tokens em `AssistantAiOptions` eram exclusivamente globais, impedindo atendimento a casos específicos de suporte ou testes controlados sem alterar a configuração de toda a base.
4. **Proteção operacional contra auto-bloqueio e perda de administradores:** ações sensíveis de suspensão e alteração de papel precisam impedir auto-suspensão, auto-alteração de papel e rebaixamento do último administrador ativo.

## Decisão

1. **Privacidade estrita (LGPD) nas consultas administrativas:**
   - Os contratos `IAccountAdminService`, `ISubscriptionAdminService`, `IAssistantQuotaOverrideService` e os endpoints `/api/v1/admin/users` e `/api/v1/admin/users/{id}` expõem exclusivamente metadados operacionais, contagens agregadas (favoritos, conclusões, atividades devocionais, sessões ativas), status de assinatura, histórico de eventos de webhook e métricas de consumo/custo/cota LLM.
   - Conteúdo textual de `assistant.chat_messages`, hashes de senha e refresh tokens brutos **nunca** são retornados em APIs do Backoffice nem gravados em `backoffice.AdminAuditLogs.MetadataJson`.
2. **Assinatura manual auditada (`SubscriptionProvider.Manual = 4`) e histórico de webhooks por usuário:**
   - Adicionar `SubscriptionProvider.Manual = 4` ao módulo `Subscriptions`, restrito exclusivamente ao fluxo administrativo `ISubscriptionAdminService.ApplyManualOverrideAsync` (rejeitado nos endpoints públicos de recibo e webhook de loja).
   - Adicionar a coluna opcional `UserId` (`uniqueidentifier NULL`) e índice `(UserId, ProcessedAtUtc)` em `subscriptions.ProcessedWebhookEvents` via migration aditiva, permitindo consultar webhooks recentes vinculados ao usuário na visão 360°.
3. **Override temporário de cotas LLM (`assistant.LlmQuotaOverrides`):**
   - Criar a tabela `assistant.LlmQuotaOverrides` (chave primária `UserId`) armazenando `DailyMessageQuota`, `MonthlyTokenQuota`, `ExpiresAtUtc`, `Reason`, `UpdatedAtUtc` e `UpdatedByUserId`.
   - `StreamAssistantReplyQuery.PrepareAsync` passa a resolver as cotas efetivas consultando `IAssistantQuotaOverrideRepository`: overrides ativos (`ExpiresAtUtc is null || ExpiresAtUtc > nowUtc`) sobrescrevem os limites padrão de `AssistantAiOptions`; overrides expirados ou removidos retornam automaticamente aos limites globais.
4. **Isolamento inter-módulos e governança de mutações:**
   - `Liturg.Modules.Backoffice.Application` referencia apenas as camadas `Application` de `Account`, `Subscriptions` e `Assistant`. Filtros combinados em `GET /api/v1/admin/users` (ex.: `subscriptionStatus`, `provider`) são resolvidos via contratos de `Application` sem joins entre `DbContext`s.
   - Toda ação mutável exige `Reason` obrigatório (`<= 500` caracteres), passa por `AuditedAdminActionExecutor` e grava `AdminAuditLog`.
   - Operadores não podem suspender a si mesmos nem alterar o próprio papel, e o sistema impede o rebaixamento do último `Admin` ativo.

## Consequências

- **Conformidade LGPD by design:** a ausência de exposição de conteúdo de conversas é garantida tanto nos contratos de `Application` quanto nos testes automatizados.
- **Operação de suporte completa e auditável:** suporte e administração conseguem investigar contas, conceder cortesias, ajustar cotas com expiração automática e rastrear todas as ações via `GET /api/v1/admin/audit-logs`.
- **Evolução limpa das migrations:** as alterações de schema são estritamente aditivas em `subscriptions` (`05-subscriptions.idempotent.sql`) e `assistant` (`06-assistant.idempotent.sql`), sem impacto disruptivo em dados existentes.
