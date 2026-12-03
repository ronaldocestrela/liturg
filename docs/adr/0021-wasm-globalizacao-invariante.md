# ADR-0021: Globalização invariante no Liturg.Web.Client

## Status

Aceito

## Contexto

O roteiro de desempenho do PWA (Fase 5) pede publicar o cliente Blazor WebAssembly sem o pacote ICU (`icudt*.dat`, cerca de 538 KB no shard padrão EFIGS). Com `<InvariantGlobalization>true</InvariantGlobalization>`, `CultureInfo.GetCultureInfo("pt-BR")` falha no navegador. Os rótulos de data do catálogo offline passam por `LiturgicalDateText` em `FallbackLiturgyCatalog` (ADR-0015). A liturgia ao vivo já chega com `FormattedDate` e `DayOfWeekLabel` formatados no servidor (ADR-0011). Busca de orações e datas `yyyy-MM-dd` usam comparação ordinal e cultura invariante, sem ordenação dependente de locale.

## Decisão

- **`Liturg.Web.Client`** define `InvariantGlobalization` como `true` no `.csproj`, em Debug e Release, para o `dotnet run` reproduzir o mesmo comportamento do publish.
- **`LiturgicalDateText`** no `Liturg.SharedKernel` deixa de usar `CultureInfo` e passa a montar mês e dia da semana com tabelas fixas em português do Brasil.
- **`Liturg.ApiHost`**, **`Liturg.Mobile`** e projetos de teste mantêm globalização completa; a flag não se aplica ao host `Liturg.Web` (não é assembly WASM).
- **AOT WASM** (`RunAOTCompilation`) e `BlazorWebAssemblyLoadAllGlobalizationData` permanecem desligados nesta fase.

## Consequências

- O publish de `Liturg.Web` deixa de incluir `icudt*.dat` em `wwwroot/_framework`; o tamanho do framework WASM diminui (valores anotados no PR da Fase 5).
- Servidor e cliente compartilham as mesmas strings de data via `LiturgicalDateText`; testes unitários cobrem meses e dias da semana.
- Suporte a novo locale no cliente exigiria ADR e tabelas ou outra estratégia explícita, não ICU no WASM.
- Prerender (ADR-0014) e cache de API no service worker (ADR-0015) não mudam.