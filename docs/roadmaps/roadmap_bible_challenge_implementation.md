# Roadmap de Implementação — Desafio de Leitura da Bíblia em 1 Ano (LITURG)

> **Escopo:** Jornada gratuita de leitura integral da **Bíblia Católica Apostólica Romana** (**73 livros**, **1.301 capítulos**, **34.746 versículos**) em **365 dias**, em **ordem canônica**, com leitura integrada no app, distribuição diária balanceada por volume de versículos, data de início configurável, recálculo de ritmo por compressão, histórico de ciclos e integração com o **Calendário Devocional** e **Conquistas**.  
> **Acesso:** Gratuito, exigindo **conta autenticada** para iniciar e registrar progresso (usuários deslogados visualizam tela de apresentação sóbria com CTA para `/conta`).  
> **Stack & Arquitetura:** .NET 10, Monólito Modular (`Liturg.slnx`), SQL Server 2025 (schema dedicado `bible`), `Result<T>` / `ProblemDetails`, Repository Pattern, TDD (xUnit, Testcontainers e bUnit), Blazor Web/PWA (`Liturg.Web` + `Liturg.Web.Client`) e .NET MAUI Blazor Hybrid (`Liturg.Mobile` + `Liturg.Client.Device`), documentação viva com ADRs, `<summary>` em PT-BR e OpenAPI/Scalar.

---

## Visão Geral das Fases

| Fase | Nome | Foco Principal | Entregável Chave |
| :--- | :--- | :--- | :--- |
| **Fase 0** | Governança, ADRs e Estrutura na Solution | Decisões arquiteturais, cânon compartilhado e esqueleto do módulo `Bible` | ADRs `0052–0054` aprovados e 4 projetos `Liturg.Modules.Bible.*` na `Liturg.slnx` |
| **Fase 1** | Texto Bíblico, Algoritmo de Balanceamento e Ingestão CLI | Modelo canônico no SQL Server, particionamento por versículos e CLI idempotente | Schema `bible`, subcomando `ingest-bible` no `Liturg.KnowledgeIngestor` e `08-bible.idempotent.sql` |
| **Fase 2** | Domínio e APIs do Desafio (`Liturg.Modules.Bible`) | Ciclos, progresso por capítulo, recálculo por compressão e endpoints autenticados | Endpoints `/api/v1/biblia/*` documentados no Scalar com TDD unitário e de integração |
| **Fase 3** | Integração com Calendário Devocional e Conquistas | Novo tipo `DESAFIO_BIBLIA` no calendário e marcos celebrativos em `/conta` | Registro idempotente em `/conta?aba=calendario` e conquistas do desafio em `/conta?aba=conquistas` |
| **Fase 4** | Interface `/biblia`, Navegação e Cache Local Inteligente | Leitura integrada, navegador de dias, progresso por livro e cache LRU (PWA/SQLite) | Experiência completa em *Pergaminho* e *Vigília* no Web/PWA e Mobile MAUI |
| **Fase 5** | Qualidade, Testes, CI/CD e Rollout | Cobertura ponta a ponta, fronteiras de arquitetura, CI e checklist de produção | Suíte TDD verde, 8 scripts SQL idempotentes no CI e procedimento de Go-Live |

---

## Decisões de Produto e Arquitetura Consolidadas

- **Plano único no MVP:** Ordem canônica católica completa (Gênesis `1` a Apocalipse `73`), com distribuição nos 365 dias **balanceada por volume de versículos** (~3 a 4 capítulos/dia, nunca dividindo um capítulo ao meio).
- **Granularidade de marcação:** Marcação individual por **capítulo**, com botão de atalho para concluir o dia inteiro.
- **Datas e recálculo de ritmo (compressão):**
  - Data de início configurável pelo usuário (padrão: data atual) e data final inicial `StartDate + 364 dias`.
  - Ao acionar **Recalcular ritmo**, todos os capítulos ainda não lidos (em ordem canônica) são redistribuídos de forma balanceada pelos dias restantes até a data final original (comprimindo o ritmo).
  - Se o prazo original já tiver vencido (`hoje > TargetEndDate`), o fluxo solicita uma nova data final para redistribuir os capítulos restantes.
- **Histórico de ciclos:** Ao concluir os 1.301 capítulos ou optar por reiniciar, o ciclo anterior é arquivado no histórico da conta e um novo ciclo pode ser iniciado, preservando conquistas e registros do Calendário Devocional.
- **Navegação:** Rota dedicada `/biblia` acessível via destaque/atalho na tela de **Liturgia** e/ou **Conta**, preservando os 5 itens na barra inferior mobile (`Liturgia`, `Terços`, `Orações`, `Assistente`, `Conta`).
- **Entrega do texto bíblico:** Texto ingerido no SQL Server a partir de `docs/data_fonts/biblia-catolica.json` (~6,9 MB, edição `"Bíblia Sagrada Católica (Edição D)"`), servido sob demanda pela API com cache local inteligente nos clientes (capítulos abertos + pré-carregamento dos próximos dias), sem inflar o download inicial do WASM.
- **Fora do escopo do MVP:** Atalho direto para o Assistente IA dentro do capítulo e painel analítico do desafio no Backoffice.

---

## Fase 0 — Governança, ADRs e Estrutura na Solution

**Objetivo:** Formalizar as decisões arquiteturais antes da implementação e preparar a estrutura modular na solution respeitando todas as regras de `agents.md`.

### Tarefas Detalhadas
1. **Criação dos ADRs em `docs/adr/`:**
   * **ADR-0052:** Criação do módulo `Bible` (`schema: bible`), compartilhamento do cânon católico de 73 livros e ingestão idempotente do texto integral via `tools/Liturg.KnowledgeIngestor`.
   * **ADR-0053:** Modelo de domínio do Desafio da Bíblia em 1 Ano — algoritmo determinístico de balanceamento por volume de versículos, recálculo por compressão e histórico de ciclos.
   * **ADR-0054:** Experiência `/biblia`, estratégia de cache local inteligente (PWA/SQLite) e integração com Calendário Devocional (`DESAFIO_BIBLIA`) e Conquistas.
2. **Compartilhamento limpo do Cânon Católico (73 livros):**
   * Avaliar a promoção de `CatholicBibleCanon` (hoje em `src/Modules/Assistant/Liturg.Modules.Assistant.Domain/Knowledge/CatholicBibleCanon.cs`) para `Liturg.SharedKernel` (ou manter tipo de domínio dedicado em `Bible.Domain` alinhado por teste de paridade), garantindo que `Bible` e `Assistant` não tenham dependência cruzada de `Infrastructure` ou `Domain`.
3. **Estruturação do novo módulo em `src/Modules/Bible/`:**
   * `Liturg.Modules.Bible.Domain`
   * `Liturg.Modules.Bible.Application`
   * `Liturg.Modules.Bible.Infrastructure`
   * `Liturg.Modules.Bible.Api`
   * Registrar os 4 projetos na `Liturg.slnx`, compor o módulo em `Liturg.ApiHost` e estender `ClientUiBoundaryTests` em `tests/Unit/Liturg.Tests.Unit/` para garantir isolamento da UI em relação a `Liturg.Modules.Bible.Infrastructure`.
4. **Conformidade inicial:**
   * Garantir tags `<summary>` em PT-BR em todos os contratos públicos e preparo para OpenAPI nativo + Scalar.

---

## Fase 1 — Texto Bíblico, Algoritmo de Balanceamento e Ingestão CLI

**Objetivo:** Estruturar a base canônica da Bíblia no schema `bible`, implementar o motor puro de distribuição equilibrada por versículos e disponibilizar a ingestão idempotente via CLI.

### Tarefas Detalhadas
1. **Domain (`Liturg.Modules.Bible.Domain`):**
   * Modelo de leitura canônica:
     * `BibleBook` (`Order` 1..73, `Abbreviation`, `CanonicalName`, `Testament`, `IsDeuterocanonical`, `ChapterCount`, `VerseCount`).
     * `BibleChapter` (`CanonicalIndex` 1..1301, `BookOrder`, `BookAbbreviation`, `BookName`, `ChapterNumber`, `VerseCount`, `CorpusVersion`, `TranslationName`, `ContentHash`, `VersesJson` ou coleção `BibleVerse(int Number, string Text)`).
   * **Motor determinístico de balanceamento (`BibleReadingPlanScheduler`):**
     * Recebe a sequência ordenada de capítulos pendentes com seus respectivos `VerseCount` e a quantidade de dias disponíveis $D \ge 1$.
     * Particiona os $N$ capítulos contíguos em $D$ dias sem nunca quebrar um capítulo ao meio, minimizando o desvio em relação à média alvo de versículos/dia ($\text{TotalVerses} / D$) via programação dinâmica (ou busca binária no máximo de versículos por dia + ajuste guloso balanceado).
     * Regras de borda cobertas por testes unitários:
       * Plano inicial completo: $N = 1.301$ capítulos, $D = 365$ dias (todos os 365 dias preenchidos, nenhum capítulo duplicado ou omitido).
       * Compressão severa ($N \gg D$, ex.: 400 capítulos em 10 dias): distribui todos os capítulos sem falhar.
       * Poucos capítulos restantes ($N < D$, ex.: 3 capítulos em 10 dias): aloca 1 capítulo por dia nos primeiros $N$ dias (antecipando a conclusão).
   * Interfaces de repositório no domínio (`IBibleTextRepository`, `IBibleIngestionRepository`), nunca expondo `IQueryable<T>`.
2. **Infrastructure (`Liturg.Modules.Bible.Infrastructure`):**
   * `BibleDbContext` no schema `bible` (`HasDefaultSchema("bible")`), com configurações `IEntityTypeConfiguration<T>`, índice único em `(BookOrder, ChapterNumber)` e `CanonicalIndex`.
   * Migrations EF Core e atualização de `scripts/generate-migration-scripts.sh` para gerar `08-bible.idempotent.sql`.
3. **Ingestão CLI (`tools/Liturg.KnowledgeIngestor`):**
   * Adicionar o subcomando `ingest-bible --bible docs/data_fonts/biblia-catolica.json [--dry-run]`:
     * Leitura tolerante a **UTF-8 com BOM** (`biblia-catolica.json` possui BOM).
     * Normalização e **reordenação canônica obrigatória** (os livros em `biblia-catolica.json` não estão em ordem canônica; mapear via `CatholicBibleCanon` para atribuir `BookOrder` 1..73 e `CanonicalIndex` 1..1301).
     * Validação estrutural completa: 73 livros, 1.301 capítulos, 34.746 versículos, sem capítulos vazios ou lacunas.
     * Upsert idempotente por `ContentHash` (evitando reescritas desnecessárias em reexecuções).
4. **TDD (Fase 1):**
   * Testes unitários do `BibleReadingPlanScheduler` (invariantes de completude, ordem canônica preservada, equilíbrio de versículos com capítulos extremos como Salmo 119, casos $N < D$, $N = D$, $N \gg D$).
   * Testes de integração da ingestão idempotente em SQL Server via Testcontainers.

---

## Fase 2 — Domínio e APIs do Desafio (`Liturg.Modules.Bible`)

**Objetivo:** Implementar todo o ciclo de vida do desafio por usuário autenticado, progresso por capítulo, recálculo por compressão e histórico de ciclos via Minimal APIs.

### Tarefas Detalhadas
1. **Domain (`Liturg.Modules.Bible.Domain`):**
   * Agregado `BibleChallengeCycle`:
     * `Id` (`Guid`), `UserId` (`Guid`), `Status` (`Active`, `Completed`, `Archived`), `StartDate` (`DateOnly`), `TargetEndDate` (`DateOnly`), `CurrentScheduleVersion` (`int`), `RecalculationCount` (`int`), `StartedAtUtc`, `CompletedAtUtc`, `ArchivedAtUtc`, `UpdatedAtUtc`.
   * Entidade `BibleChallengeScheduleDay`:
     * `CycleId`, `DayNumber` (1..$D$), `ScheduledDate` (`DateOnly`), `ChapterIndicesJson` (ou faixa contígua `CanonicalChapterIndices` em ordem canônica — lista explícita permite lidar com leituras fora de ordem antes de uma compressão!), `TotalVerses`.
   * Entidade `BibleChapterCompletion`:
     * `CycleId`, `CanonicalChapterIndex` (1..1301), `CompletedOnDate` (`DateOnly`), `CompletedAtUtc` (`DateTimeOffset`).
     * Chave única `(CycleId, CanonicalChapterIndex)` garantindo idempotência na marcação.
   * Regras de domínio (retornando `Result` / `Result<T>`):
     * Apenas 1 ciclo `Active` por usuário (iniciar novo quando já existe ativo exige fluxo de reinício, que arquiva o anterior).
     * Conclusão automática do ciclo ao atingir 1.301 capítulos concluídos (`Status = Completed`, `CompletedAtUtc`).
     * Cálculo de métricas derivadas: percentual geral, capítulos lidos/restantes, progresso por livro (73 livros) e por Testamento (AT 46 / NT 27), status de ritmo (`EmDia`, `Adiantado`, `Atrasado`, `PrazoVencido`), dias em atraso e sequência atual (*streak* de dias consecutivos com leitura).
     * **Recálculo por compressão:**
       * Seleciona todos os `CanonicalChapterIndex` ainda não presentes em `BibleChapterCompletion`, preservando a ordem canônica.
       * Se `today > TargetEndDate` e `NewTargetEndDate` não foi informada, retorna `Result.Failure` (`ErrorType.Validation` / código `BibleChallenge.DeadlineExpired`) para a UI solicitar nova data final.
       * Caso contrário, calcula os dias restantes `today..effectiveTargetEndDate`, executa `BibleReadingPlanScheduler`, preserva dias já concluídos no histórico do cronograma e substitui os dias pendentes/futuros incrementando `CurrentScheduleVersion` e `RecalculationCount`.
2. **Application (`Liturg.Modules.Bible.Application`):**
   * `StartBibleChallengeCommand` (`StartDate` opcional, padrão hoje em timezone/data informada pelo cliente).
   * `GetActiveBibleChallengeQuery` (visão consolidada: ciclo ativo, dia de hoje, ritmo, streak, progresso por livro/Testamento e resumo de ciclos anteriores).
   * `GetBibleChallengeScheduleQuery` (lista paginada ou completa dos dias do cronograma com estado de cada capítulo para o navegador de dias).
   * `GetBibleChapterTextQuery` (retorna metadados + versículos de um capítulo específico por `CanonicalIndex` ou `BookAbbreviation + ChapterNumber`, permitindo cache HTTP longo).
   * `GetBibleDayReadingQuery` (retorna em lote os capítulos e textos de um `DayNumber` específico para reduzir round-trips na leitura diária).
   * `SetChapterCompletionCommand` (marca/desmarca 1 capítulo; retorna estado atualizado do dia, do ciclo e se o dia acabou de ser concluído).
   * `CompleteChallengeDayCommand` (conclui todos os capítulos pendentes de um `DayNumber` em uma única operação transacional).
   * `RecalculateBibleChallengePaceCommand` (`NewTargetEndDate` opcional para casos de prazo vencido; com modo opcional `PreviewOnly` para mostrar ao usuário a nova média de capítulos/dia antes de confirmar).
   * `RestartBibleChallengeCommand` (arquiva o ciclo ativo e cria um novo ciclo a partir de `StartDate`).
   * `ListBibleChallengeCyclesQuery` (histórico de ciclos concluídos e arquivados).
3. **Api (`Liturg.Modules.Bible.Api`):**
   * Grupo `/api/v1/biblia` protegido com `RequireAuthorization()`, `RequireRateLimiting("autenticado")` e `Cache-Control: no-store` nas rotas de progresso pessoal:
     * `GET /api/v1/biblia/desafio` — estado consolidado do desafio ativo (ou `hasActiveChallenge: false` + histórico).
     * `POST /api/v1/biblia/desafio/iniciar` — inicia um novo ciclo.
     * `POST /api/v1/biblia/desafio/reiniciar` — arquiva o ciclo atual e inicia outro.
     * `GET /api/v1/biblia/desafio/cronograma` — dias do plano atual com status.
     * `GET /api/v1/biblia/desafio/dias/{dayNumber}` — detalhes e texto dos capítulos do dia.
     * `PUT /api/v1/biblia/desafio/capitulos/{canonicalIndex}` — marca/desmarca conclusão de um capítulo.
     * `POST /api/v1/biblia/desafio/dias/{dayNumber}/concluir` — conclui todos os capítulos do dia.
     * `POST /api/v1/biblia/desafio/recalcular` — pré-visualiza (`previewOnly`) ou aplica a compressão do ritmo.
     * `GET /api/v1/biblia/desafio/ciclos` — lista histórico de ciclos concluídos/arquivados.
     * `GET /api/v1/biblia/capitulos/{canonicalIndex}` — retorna o texto integral imutável do capítulo (com `Cache-Control: private, max-age=86400` e `ETag` baseado em `ContentHash`).
   * Metadados OpenAPI/Scalar completos (`WithName`, `WithSummary`, `WithDescription`, `Produces<T>`, `ProducesProblem`).
4. **TDD (Fase 2):**
   * Testes unitários de todas as transições do agregado `BibleChallengeCycle`, cálculo de streak/ritmo, compressão com leitura fora de ordem, prazo vencido e conclusão no 1.301º capítulo.
   * Testes de integração HTTP ponta a ponta (Testcontainers SQL Server) validando `401` deslogado, fluxo completo de início → leitura → conclusão de capítulo/dia → recálculo → reinício/histórico, concorrência e rate limit.

---

## Fase 3 — Integração com Calendário Devocional e Conquistas

**Objetivo:** Conectar organicamente o progresso do Desafio da Bíblia ao **Calendário Devocional** e ao sistema de **Conquistas** existentes em `/conta`, preservando o baixo acoplamento entre módulos.

### Tarefas Detalhadas
1. **Calendário Devocional (`Liturg.Modules.Account` + `Liturg.Client.Shared`):**
   * Estender `DevotionalActivityRules` (`src/Modules/Account/Liturg.Modules.Account.Domain/DevotionalActivityRules.cs`) para aceitar o novo tipo `DESAFIO_BIBLIA` (ao lado de `LEITURA_DIARIA` e `ORACAO`).
   * Ao concluir todos os capítulos de um dia do desafio (seja marcando o último capítulo ou clicando em "Concluir leitura do dia"), registrar a atividade no `IDevotionalActivityStore` (sincronizado via `POST /conta/atividades`):
     * `Id`: `Guid` determinístico derivado de `(CycleId, DayNumber)` (ex.: UUIDv5/hash determinístico), garantindo **idempotência absoluta** caso o usuário desmarque e marque o mesmo dia novamente ou acesse em múltiplos dispositivos.
     * `ActivityKind`: `"DESAFIO_BIBLIA"`.
     * `ReferenceDate`: data local da conclusão.
     * `ReferenceId`: `"biblia:{CycleId}:dia-{DayNumber}"`.
     * `Title`: ex.: `"Desafio da Bíblia — Dia 12 (Gn 37–40)"`.
   * Atualizar `AccountCalendarBuilder` (`src/Client/Liturg.Client.Shared/Services/AccountCalendarBuilder.cs`) e os componentes da aba `/conta?aba=calendario` para exibir o rótulo e o estilo visual sóbrio de *Desafio da Bíblia* (usando os tokens do design system, ex.: destaque Ouro/Verde).
2. **Conquistas e Modal Celebrativo (`Liturg.Client.Shared`):**
   * Estender `AccountAchievementsEvaluator` para receber opcionalmente o resumo de progresso do desafio (dias concluídos, maior sequência, livros concluídos por Testamento e ciclos concluídos) e avaliar deterministicamente os novos marcos:
     * **Primeiro Passo na Palavra** — concluir o 1º dia do desafio.
     * **Perseverança na Palavra** — 7 dias seguidos de leitura.
     * **Constância Bíblica** — 30 dias concluídos no desafio.
     * **Pentateuco Concluído** — concluir Gênesis a Deuteronômio (livros 1–5).
     * **Evangelhos Concluídos** — concluir Mateus a João (livros 47–50).
     * **Antigo Testamento Completo** — concluir os 46 livros do AT.
     * **Novo Testamento Completo** — concluir os 27 livros do NT.
     * **Bíblia em 1 Ano** — concluir 1 ciclo completo (1.301 capítulos).
   * Integrar com `AchievementCelebrationService` + `IAchievementCelebrationStore` para disparar automaticamente o modal celebrativo já existente no `AppShell.razor` sem duplicar celebrações.
3. **TDD (Fase 3):**
   * Testes unitários em `Liturg.Tests.Unit` para `DevotionalActivityRules`, geração determinística do `Guid` de atividade, `AccountCalendarBuilder` e `AccountAchievementsEvaluator`.
   * Testes de integração confirmando persistência e sincronização de `DESAFIO_BIBLIA` em `POST /conta/atividades`.

---

## Fase 4 — Interface `/biblia`, Navegação e Cache Local Inteligente

**Objetivo:** Entregar uma experiência contemplativa de leitura bíblica no Web/PWA e no Mobile MAUI, fiel aos temas *Pergaminho* e *Vigília*, com cache local rápido e navegação integrada.

### Tarefas Detalhadas
1. **Clientes HTTP e Cache Local Inteligente (`Liturg.Client.Shared`, `Liturg.Web.Client`, `Liturg.Client.Device`):**
   * Criar `IBibleChallengeApiClient` e serviço de coordenação `BibleChallengeService` em `Liturg.Client.Shared`.
   * Criar abstração `IBibleChapterCacheStore` para cachear o texto dos capítulos localmente:
     * **Política de pré-carregamento e evicção (LRU):** ao abrir a leitura de hoje, armazena os capítulos do dia no cache local e dispara em segundo plano o pré-carregamento dos próximos **3 dias** (PWA) ou **7 dias** (Mobile), aplicando evicção LRU para manter o uso controlado (no `localStorage` do Web, limite conservador de ~25–30 capítulos recentes para respeitar com folga a cota de ~5 MB do navegador; no SQLite Mobile em `Liturg.Client.Device`, nova tabela `bible_chapter_cache` com capacidade maior).
     * **Fallback gracioso:** quando offline, se o capítulo já estiver no cache local, permite a leitura normalmente com selo discreto de `Modo offline` (exigindo reconexão para sincronizar a marcação ou enfileirando a marcação pendente caso desejado na iteração seguinte).
2. **Design System e Telas Puras (`Liturg.UI.Razor`):**
   * Criar ViewModels imutáveis e telas desacopladas de módulos em `Liturg.UI.Razor/Screens/`:
     * **`BibleChallengeGuestScreen.razor` (usuário deslogado):** apresentação sóbria do desafio (73 livros, 365 dias, ritmo flexível, acompanhamento por livro, gratuito) com botão principal *"Entrar ou criar conta gratuita"* apontando para `/conta`.
     * **`BibleChallengeSetupScreen.razor` (logado sem ciclo ativo):** seleção da data de início (padrão: hoje), exibição da data prevista de término (`+364 dias`) e botão *"Iniciar desafio"*.
     * **`BibleChallengeScreen.razor` (ciclo ativo):**
       * **Cabeçalho de ritmo:** percentual concluído (`X / 1.301 capítulos`), sequência (*streak*), indicador sóbrio de status (`Em dia`, `X dias adiantado`, `X dias em atraso` ou `Prazo encerrado`) e botão **"Recalcular ritmo"** (abre modal de prévia mostrando a nova média de capítulos/dia — ou seletor de nova data final quando o prazo venceu).
       * **Sub-abas internas:**
         1. **Leitura de Hoje:** lista dos capítulos do dia com texto bíblico completo renderizado (título do livro/capítulo em *Cormorant Garamond*, versículos numerados em *Plus Jakarta Sans*, largura máxima `720px`, respeitando as 4 escalas de leitura `0.92`, `1.0`, `1.15`, `1.3` e temas *Pergaminho*/*Vigília* sem `#FFFFFF`/`#000000`), checkbox individual por capítulo e ação rápida *"Concluir leitura do dia"*.
         2. **Dias do Plano:** navegador dos dias (filtro por pendentes/concluídos/todos, salto rápido para o dia atual e abertura da leitura de qualquer dia).
         3. **Livros (73):** visão agrupada em *Antigo Testamento (46)* e *Novo Testamento (27)* com barra de progresso por livro e acesso rápido aos capítulos, além de seção discreta de **Histórico de ciclos** e ação **Reiniciar desafio** (com confirmação).
   * **WASM Invariant Globalization:** formatar datas, meses e nomes em PT-BR exclusivamente via tabelas explícitas (sem depender de `CultureInfo("pt-BR")`).
3. **Rotas e Pontos de Entrada na Navegação:**
   * Adicionar wrappers `@page "/biblia"` em `Liturg.Client.Shared/Pages/BibleChallengePage.razor` (Mobile) e `Liturg.Web.Client/Pages/BibleChallengePage.razor` (Web WASM), delegando para `BibleChallengePageView.razor`.
   * Configurar SSR SEO básico para `/biblia` em `Liturg.Web` (seguindo ADR-0024).
   * Adicionar **cartão de destaque/atalho** sóbrio para o Desafio da Bíblia na tela de **Liturgia** (exibindo a leitura do dia para quem já iniciou ou convite discreto para quem ainda não começou) e atalho na aba de perfil em **Conta**, mantendo os 5 itens atuais na barra de navegação principal.
4. **TDD de UI (`tests/Ui/Liturg.Tests.Ui` com bUnit):**
   * Renderização do estado deslogado (apresentação + CTA `/conta`) vs. setup inicial vs. ciclo ativo.
   * Marcação de capítulo individual, conclusão do dia inteiro e atualização visual do progresso.
   * Fluxo do modal de **Recalcular ritmo** (compressão normal vs. prazo vencido pedindo nova data final).
   * Renderização do navegador de dias, progresso dos 73 livros e ausência de cores proibidas nos temas *Pergaminho* e *Vigília*.

---

## Fase 5 — Qualidade, Segurança, CI/CD e Rollout

**Objetivo:** Garantir estabilidade ponta a ponta, conformidade com o pipeline de CI e publicação segura em produção.

### Tarefas Detalhadas
1. **Validação da Suíte Completa:**
   * `dotnet build Liturg.slnx`
   * `dotnet test tests/Unit/Liturg.Tests.Unit/Liturg.Tests.Unit.csproj` (incluindo `ClientUiBoundaryTests` e testes de regras de arquitetura).
   * `dotnet test tests/Ui/Liturg.Tests.Ui/Liturg.Tests.Ui.csproj`
   * `dotnet test tests/Integration/Liturg.Tests.Integration/Liturg.Tests.Integration.csproj`
2. **Pipeline CI (`.github/workflows/ci-tests.yml`):**
   * Atualizar a verificação do job *Generate Idempotent SQL Migration Scripts* para validar os **8** arquivos `.idempotent.sql` (incluindo `08-bible.idempotent.sql`).
   * Garantir validação de build em `Release` para `Liturg.ApiHost`, `Liturg.Web`, `Liturg.Web.Client` e `Liturg.Mobile`.
3. **Checklist de Rollout em Produção (`docs/bible/rollout-checklist.md`):**
   * Aplicar a migration idempotente `08-bible.idempotent.sql` no SQL Server 2025 (quando `DATABASE_AUTO_MIGRATE=false`).
   * Executar a ingestão oficial do texto bíblico em produção (primeiro com `--dry-run`, depois efetiva):
     ```bash
     dotnet run --project tools/Liturg.KnowledgeIngestor -- ingest-bible \
       --bible docs/data_fonts/biblia-catolica.json --dry-run
     dotnet run --project tools/Liturg.KnowledgeIngestor -- ingest-bible \
       --bible docs/data_fonts/biblia-catolica.json
     ```
   * Smoke tests pós-deploy: `/biblia` deslogado, início de desafio autenticado, leitura de capítulo com cache HTTP, conclusão de dia refletindo em `/conta?aba=calendario` e `/conta?aba=conquistas`, e recálculo de ritmo.
   * Atualizar o `README.md` com o 8º módulo (`Bible`), rotas `/api/v1/biblia/*`, rota `/biblia`, novos ADRs e status do roteiro.
