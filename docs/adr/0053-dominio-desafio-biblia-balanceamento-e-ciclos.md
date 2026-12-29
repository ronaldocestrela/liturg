# ADR-0053: Modelo de domínio do Desafio da Bíblia em 1 Ano, balanceamento e ciclos

## Status

Aceito (complementa [ADR-0001](0001-padrao-result-e-problem-details.md) e [ADR-0052](0052-modulo-bible-canon-compartilhado-e-ingestao-cli.md))

## Contexto

O Desafio de Leitura da Bíblia em 1 Ano precisa distribuir os 1.301 capítulos (34.746 versículos) da Bíblia Católica em 365 dias de leitura equilibrada, respeitando a ordem canônica (Gênesis `1` a Apocalipse `73`), sem jamais dividir um capítulo ao meio e lidando com variações extremas de tamanho (como o Salmo 119).

Além disso, fiéis frequentemente iniciam o desafio em datas diferentes de 1º de janeiro, atrasam alguns dias de leitura, leem capítulos fora de ordem ou concluem um ciclo anual e desejam iniciar uma nova jornada mantendo o histórico anterior.

## Decisão

1. **Plano único canônico no MVP com balanceamento por versículos:**
   - Implementar o motor determinístico puro `BibleReadingPlanScheduler` em `Liturg.Modules.Bible.Domain`.
   - Dado um conjunto ordenado de $N$ capítulos pendentes (com seus respectivos `VerseCount`) e $D \ge 1$ dias disponíveis, o algoritmo particiona os capítulos contíguos em $D$ dias sem quebrar capítulos, minimizando o desvio em relação à média alvo de versículos por dia ($\text{TotalVerses} / D$).
   - Casos de borda obrigatórios: plano integral ($N = 1.301, D = 365$), compressão severa ($N \gg D$) e poucos capítulos restantes ($N < D$, alocando 1 capítulo/dia nos primeiros $N$ dias).
2. **Granularidade de marcação e agregado `BibleChallengeCycle`:**
   - A marcação de progresso ocorre individualmente por capítulo (`BibleChapterCompletion` com chave única `(CycleId, CanonicalChapterIndex)`), com operação transacional de atalho para concluir todos os capítulos pendentes de um dia.
   - Cada usuário autenticado possui no máximo um ciclo `Active` por vez; ao atingir 1.301 capítulos concluídos, o ciclo transiciona automaticamente para `Completed`.
   - Cada dia do cronograma (`BibleChallengeScheduleDay`) armazena a lista explícita de índices canônicos atribuídos, suportando leituras feitas fora de ordem antes de uma compressão.
3. **Datas configuráveis e recálculo de ritmo por compressão:**
   - Data de início configurável pelo usuário (padrão: data atual) e data final inicial `StartDate + 364 dias`.
   - Ao acionar **Recalcular ritmo**, todos os capítulos ainda não concluídos (em ordem canônica) são redistribuídos de forma balanceada pelos dias restantes até a data final original, preservando os dias já concluídos e incrementando `CurrentScheduleVersion` e `RecalculationCount`.
   - Quando o prazo original já estiver vencido (`hoje > TargetEndDate`) e nenhuma nova data final for fornecida, o domínio retorna `Result.Failure` com `ErrorType.Validation` (`BibleChallenge.DeadlineExpired`) para que a UI solicite uma nova data final ao usuário.
   - Suporte a modo `PreviewOnly` para pré-visualização da nova média de capítulos/dia antes da confirmação.
4. **Histórico de ciclos:**
   - Ao reiniciar o desafio com um ciclo ativo, o ciclo atual é arquivado (`Status = Archived`, `ArchivedAtUtc`) e preservado no histórico da conta, sem apagar conquistas nem registros já gravados no Calendário Devocional.

## Consequências

- **Determinismo e testabilidade (TDD):** toda a lógica de particionamento, cálculo de ritmo (`EmDia`, `Adiantado`, `Atrasado`, `PrazoVencido`), sequência (*streak*) e compressão permanece pura no `Domain`, retornando `Result<T>` sem exceções de controle de fluxo.
- **Flexibilidade pastoral:** o usuário consegue recuperar atrasos sem perder a meta anual ou redefinir o prazo quando necessário, mantendo o histórico completo de suas leituras.
