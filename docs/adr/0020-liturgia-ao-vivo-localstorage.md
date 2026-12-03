# ADR-0020: Liturgia ao vivo no localStorage do PWA

## Status

Aceito

## Contexto

O roteiro de desempenho do PWA (Fase 3) exige que o navegador persista o JSON já resolvido da liturgia obtida da API (`LiturgyDayJson`, origem `AoVivo`), reutilize a mesma data sem novo GET e exiba o cache antes do timeout de 6 s. O ADR-0015 proíbe que o service worker trate resposta de API como fonte ao vivo; a persistência continua no contrato `ILiturgyDayCache` do cliente, como no mobile com SQLite (`SqliteLiturgyDayCache`). O ADR-0016 registrou cache nulo no WASM até haver implementação concreta.

## Decisão

- **`Liturg.Web.Client`** registra `LocalStorageLiturgyDayCache`, espelho de `SqliteLiturgyDayCache`, usando `liturgStorage` em `localStorage` com chave `liturg.liturgy.day.{yyyy-MM-dd}`. Só grava e relê documentos com `Origin == AoVivo`.
- O **`Liturg.Web`** (host) mantém `NullLiturgyDayCache`: sem prerender, quem carrega liturgia é o WASM (ADR-0014).
- **`LiturgContentService`** expõe `TryReadLiveAsync` para pintar o cache sem chamar HTTP. A ordem de `GetLiturgyAsync` permanece a do ADR-0016: API, cache ao vivo, catálogo embutido. `refresh: true` força rede e substitui o cache ao sucesso.
- **`LiturgyPageView`**: ao abrir um dia (`refresh: false`), aplica o cache local com `StateHasChanged` antes do await da API; troca de aba remapeia a tela sem novo GET; navegação de dia usa uma carga via parâmetro de rota.

## Consequências

- ADR-0016 fica parcialmente substituído quanto ao item de cache nulo no WASM e à pintura imediata do cache na página compartilhada (Web e Mobile beneficiam a mesma lógica em `LiturgyPageView`).
- Testes unitários cobrem round-trip do store, `TryReadLiveAsync` e comportamento da página (bUnit) sem depender do navegador real.
- Não há evicção automática de datas antigas nesta etapa; respostas da API não entram no Cache Storage do service worker.