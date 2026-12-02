# ADR-0010: Catálogo de orações em records C# e porta no domínio

## Status

Aceito

## Contexto

ADR-0004 exige catálogos versionados no repositório; o protótipo mantém 16 orações em `PrayersCatalog.kt` em cinco categorias. A Fase 4.1 deve modelar oração, categorias e falha de não encontrado sem persistência no servidor. No protótipo, cinco orações reutilizam texto de `RosaryCatalog`; os módulos Liturgy e Rosary já portaram catálogo em records C# (ADR-0008 e ADR-0009).

## Decisão

- Textos vivem como **records C#** em `Liturg.Modules.Prayers.Domain` (`PrayerCatalog`, `PrayerPrayerTexts` para trechos copiados do terço), portados do protótipo Kotlin, sem JSON separado nesta fase.
- Porta **`IPrayerRepository`** no Domain: listar todas e obter por id estável. Implementação **`EmbeddedPrayerRepository`** na Infrastructure.
- Oração desconhecida devolve `Result<Prayer>` com `ErrorType.NotFound` e código `prayers.not_found`. O mapeamento HTTP `404` fica na subfase 4.3.
- O módulo Prayers **não** referencia Rosary; Pai-Nosso, Ave-Maria, Creio, Salve Rainha e oração a São José usam cópia literal das constantes já usadas no terço.
- Categorias: Essenciais, Marianas, Eucarísticas, Manhã e Noite, Santos, com os 16 ids do protótipo.

## Consequências

- Sem EF Core nem schema `prayers` nesta fase.
- Testes de caracterização travam ordem dos ids, categorias e trechos de abertura dos textos.
- Api não referencia Infrastructure; registro no host fica para fases posteriores.