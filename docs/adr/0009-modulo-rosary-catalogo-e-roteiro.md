# ADR-0009: Catálogo de terço em records C#, roteiro e progresso como domínio

## Status

Aceito

## Contexto

ADR-0004 exige catálogos versionados no repositório; o protótipo mantém roteiros e mistérios em `RosaryCatalog.kt`. A Fase 3 deve expor mistérios do dia e roteiros dos três terços por HTTP, sem persistência no servidor. O cálculo dos mistérios por dia da semana permanece no módulo Rosary, não no SharedKernel.

## Decisão

- Textos e mistérios vivem como **records C#** em `Liturg.Modules.Rosary.Domain` (`RosaryPrayerTexts`, `RosaryMysteryCatalog`, `RosaryScript`), portados do protótipo Kotlin, sem JSON separado nesta fase.
- Porta **`IRosaryCatalog`** no Domain: definição do tipo, mistérios do conjunto, roteiro montado. Implementação **`EmbeddedRosaryCatalog`** na Infrastructure.
- Contrato HTTP:
  - `GET /tercos/misterios/{data}` — conjunto do dia e cinco mistérios.
  - `GET /tercos/{tipo}/roteiro?data=yyyy-MM-dd&conjunto=GOZOSOS` — `conjunto` opcional; sem ele, `data` é obrigatória e define o conjunto no Santo Terço; com `conjunto`, só o Santo Terço; para Misericórdia e São José, `conjunto` retorna **400**.
- Ids públicos: `SANTO_TERCO`, `DIVINA_MISERICORDIA`, `SAO_JOSE` e `GOZOSOS`, `DOLOROSOS`, `GLORIOSOS`, `LUMINOSOS`.
- **`RosaryProgress`** é regra de domínio pura, sem endpoint nesta fase. Índice fora do roteiro retorna `Result` com `ErrorType.Validation`; o protótipo usava `coerceIn` — aqui rejeitamos explicitamente.
- Progresso concluído zera o índice salvo; recuar da conclusão volta ao último passo.

## Consequências

- Sem EF Core, SQLite ou schema `rosary` nesta fase.
- Testes de caracterização travam contagem de passos (73 / 60 / 63) e ciclo semanal.
- Api não referencia Infrastructure; `Liturg.ApiHost` registra DI e endpoints.
- Persistência local do progresso fica nas Fases 7 e 8; sincronização na Fase 9.