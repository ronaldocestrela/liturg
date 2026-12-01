# ADR-0006: Mapa HTTP de ErrorType no SharedKernel

## Status

Aceito

## Contexto

`agents.md` exige que falhas previsíveis voltem como `Result` / `Result<T>` com `Error` (`Code`, `Message`, `ErrorType`) e que a camada Api traduza isso para códigos HTTP com `ProblemDetails`. Na Fase 1 o roadmap fixa os cinco `ErrorType` e a necessidade de um mapa estável, sem espalhar regras de status em cada endpoint.

Os módulos Domain e Application já referenciam `Liturg.SharedKernel`. Foi escolhido expor o mapa HTTP como tipo público dentro do kernel (Domain e Application enxergam), em vez de um projeto separado só para Api nesta fase.

## Decisão

- O mapa vive em `Liturg.SharedKernel` como `ErrorHttpStatus`, com `From(ErrorType)`, `From(Result)` e `From<T>(Result<T>)`.
- Tabela fixa:
  - Sucesso → **200**
  - `Validation` → **400**
  - `NotFound` → **404**
  - `Conflict` → **422**
  - `ExternalFailure` → **400**
  - `RateLimit` → **429**
- `Validation` e `ExternalFailure` compartilham o código **400**; distinguem-se por `ErrorType` e por `Code` / `Message` no `ProblemDetails`.
- Endpoints da Fase 2 em diante usam este mapa na camada Api; não redefinem status por handler.
- O caso de uso de liturgia com timeout ou API indisponível **não** expõe `ExternalFailure` no `GET` de liturgia: o Application devolve conteúdo do catálogo offline com origem `CatalogoOffline` (ADR-0003). O tipo `ExternalFailure` permanece para falhas que o cliente deve tratar como erro HTTP (parâmetro inválido de integração, corpo inválido quando não houver fallback, etc.).

## Consequências

- Testes unitários no kernel travam um caso por status HTTP.
- Leitura de `Value` em falha e de `Error` em sucesso lança `InvalidOperationException` (erro de programação, não fluxo de negócio).
- `IClock` na Fase 1 é só abstração; implementação de sistema e fuso ficam para a Fase 5 (`Liturg.ApiHost`).