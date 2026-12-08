# ADR-0036: Extensão de `ErrorType` com `Unauthorized` (401) e `Forbidden` (403)

## Status

Aceito (estende a [ADR-0006](0006-mapa-http-no-shared-kernel.md))

## Contexto

A [ADR-0006](0006-mapa-http-no-shared-kernel.md) definiu o mapa inicial de `ErrorType` em `Liturg.SharedKernel` com cinco classificações (`Validation`, `NotFound`, `Conflict`, `ExternalFailure` e `RateLimit`).

Com a implementação do módulo `Liturg.Modules.Subscriptions` ([ADR-0034](0034-entitlements-assinaturas-e-provedores-pagamento.md)) e o futuro módulo `Liturg.Modules.Assistant` ([ADR-0032](0032-rag-fidelidade-doutrinaria-biblia-catecismo.md)), surgiram duas necessidades previsíveis de fluxo que devem continuar trafegando por `Result` / `Result<T>` e `ProblemDetails` sem exceções:

1. **Bloqueio de acesso pago (`403 Forbidden`):** quando um usuário autenticado tenta consumir um recurso exclusivo de assinantes sem possuir assinatura ativa.
2. **Falha de autenticação/assinatura criptográfica (`401 Unauthorized`):** quando um webhook recebido de provedor de pagamento apresenta assinatura criptográfica (HMAC/JWS) ausente, expirada ou inválida.

## Decisão

Estender `ErrorType` e `ErrorHttpStatus` em `Liturg.SharedKernel` mantendo integralmente os mapeamentos anteriores da ADR-0006 e adicionando:

- `Unauthorized` → **401** (`401 Unauthorized`)
- `Forbidden` → **403** (`403 Forbidden`)

Todos os módulos de `Api` continuam usando `ErrorHttpStatus.From(...)` para produzir respostas `ProblemDetails` uniformes com `code` e `errorType`.

## Consequências

- A tabela de `ErrorHttpStatus` passa a cobrir integralmente os cenários de autorização por assinatura e verificação criptográfica de webhooks sem regras ad-hoc nos endpoints.
- Nenhuma quebra de compatibilidade nos mapeamentos existentes da ADR-0006.
- Os testes unitários em `ErrorHttpStatusTests` travam explicitamente os códigos `401` e `403`.
