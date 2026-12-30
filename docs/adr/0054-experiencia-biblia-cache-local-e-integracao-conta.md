# ADR-0054: Experiência `/biblia`, cache local inteligente e integração com Conta

## Status

Aceito (complementa [ADR-0005](0005-clientes-somente-http.md), [ADR-0024](0024-seo-ssr-e-meta-tags.md) e [ADR-0052](0052-modulo-bible-canon-compartilhado-e-ingestao-cli.md))

## Contexto

O texto integral da Bíblia Católica possui aproximadamente 6,9 MB em JSON. Carregar todo esse acervo no download inicial do Blazor WebAssembly degradaria o tempo de inicialização do PWA, ao mesmo tempo em que o leitor espera resposta rápida e resiliência para leitura offline dos capítulos do dia no Web/PWA e no Mobile (.NET MAUI).

Além disso, o LITURG já possui um **Calendário Devocional** e um sistema de **Conquistas** em `/conta`, bem como uma barra de navegação inferior mobile fixa com 5 itens (`Liturgia`, `Terços`, `Orações`, `Assistente`, `Conta`).

## Decisão

1. **Navegação e identidade visual (`/biblia`):**
   - Expor a rota dedicada `/biblia` com wrappers em `Liturg.Client.Shared` e `Liturg.Web.Client`, além de SSR SEO básico em `Liturg.Web` (conforme `ADR-0024`).
   - Preservar os 5 itens atuais na barra inferior mobile; o acesso ao desafio ocorre via cartão de destaque sóbrio na tela de **Liturgia** e atalho na tela de **Conta**.
   - Acesso gratuito com exigência de conta autenticada para iniciar e registrar progresso: usuários deslogados visualizam `BibleChallengeGuestScreen` com apresentação reverente e CTA para `/conta`.
   - Respeitar integralmente os tokens *Pergaminho* e *Vigília*, tipografia (*Cormorant Garamond* e *Plus Jakarta Sans*), largura máxima de leitura (`720px`), as 4 escalas de leitura (`0.92`, `1.0`, `1.15`, `1.3`) e formatação de datas em PT-BR sem depender de `CultureInfo("pt-BR")` (compatibilidade com WASM Invariant Globalization).
2. **Entrega sob demanda e cache local inteligente (`IBibleChapterCacheStore`):**
   - Os textos dos capítulos são servidos sob demanda pela API (`/api/v1/biblia/capitulos/{canonicalIndex}` e `/api/v1/biblia/desafio/dias/{dayNumber}`) com cache HTTP longo (`ETag` baseado em `ContentHash`).
   - Nos clientes, `IBibleChapterCacheStore` armazena capítulos lidos e pré-carrega em segundo plano os próximos **3 dias** no Web/PWA (`localStorage` com evicção LRU conservadora de ~25–30 capítulos para respeitar a cota do navegador) e **7 dias** no Mobile MAUI (`Liturg.Client.Device` com tabela SQLite `bible_chapter_cache`).
   - Quando offline, capítulos já presentes no cache local permanecem legíveis com o selo discreto `Modo offline`.
3. **Integração desacoplada com Calendário Devocional e Conquistas:**
   - Estender `DevotionalActivityRules` (`Liturg.Modules.Account.Domain`) com o tipo `DESAFIO_BIBLIA`.
   - Ao concluir todos os capítulos de um dia do desafio, o cliente registra a atividade em `IDevotionalActivityStore` usando um `Guid` determinístico derivado de `(CycleId, DayNumber)` e `ReferenceId = "biblia:{CycleId}:dia-{DayNumber}"`, garantindo idempotência absoluta entre múltiplos dispositivos e re-marcações.
   - Estender `AccountCalendarBuilder` e `AccountAchievementsEvaluator` para exibir `DESAFIO_BIBLIA` no calendário e avaliar os marcos celebrativos do desafio integrados ao `AchievementCelebrationService` existente.

## Consequências

- **Performance inicial preservada:** o download inicial do PWA não é inflado pelos 6,9 MB do texto bíblico, mantendo leitura instantânea nos dias correntes e futuros via pré-carregamento LRU.
- **Baixo acoplamento entre módulos:** `Liturg.Modules.Bible` não referencia `Liturg.Modules.Account`; a integração devocional reaproveita os contratos públicos já existentes de `/conta/atividades` e o fluxo de celebração do cliente.
- **Escopo enxuto no MVP:** ficam explicitamente fora do MVP o atalho direto para o Assistente IA dentro do capítulo e o painel analítico do desafio no Backoffice.
