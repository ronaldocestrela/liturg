# Aba Calendário em `/conta` — Funcionalidade e Abordagem de Implementação

Este documento descreve a funcionalidade da aba **Calendário** na página `/conta` do **LITURG**, bem como as decisões arquiteturais e a abordagem técnica adotada em conformidade com o [AGENTS.md](../agents.md) e o [ADR-0031](adr/0031-aba-calendario-e-atividades-devocionais.md).

---

## 1. Visão Geral da Funcionalidade

A aba **Calendário** (`/conta?aba=calendario`) oferece uma visão cronológica mensal da constância devocional do usuário, consolidando em um único lugar os três principais registros de atividades do aplicativo:

| Atividade | Origem do Registro | Forma de Acionamento | Cor de Acento (Pergaminho / Vigília) |
| --- | --- | --- | --- |
| **Terço rezado** | `RosaryPlayerPageView` (`IRosaryCompletionStore`) | **Automática** ao concluir o último passo do roteiro guiado | Terciária (`--liturg-tertiary`: Verde / Verde-vela) |
| **Leitura diária realizada** | `LiturgyPageView` (`IDevotionalActivityStore`) | **Explícita** via botão *"Marcar leitura concluída"* na tela de Liturgia | Primária (`--liturg-primary`: Bordô / Rosa-vela) |
| **Oração feita** | `PrayerDetailPageView` (`IDevotionalActivityStore`) | **Explícita** via botão *"Marcar como rezada"* no detalhe da Oração | Secundária (`--liturg-secondary`: Ouro / Ouro-vela) |

### Experiência na Tela (`/conta?aba=calendario`)

- **Navegação mensal:** controles de mês anterior, próximo mês e atalho *"Hoje"* quando o usuário navega para outro período.
- **Resumo mensal:** exibe a contagem de dias ativos no mês e os totais por tipo de atividade (leituras, terços e orações).
- **Grade semanal (Dom–Sáb):** cada dia exibe até três pontos indicadores discretos correspondentes às práticas realizadas naquela data, além de destaque visual para o dia atual e o dia selecionado.
- **Detalhe do dia selecionado:** abaixo do divisor sagrado (`SacredOrnamentDivider`), lista todas as atividades registradas na data (categoria, título e horário local) ordenadas da mais recente para a mais antiga, ou um estado vazio acolhedor (`EmptyState`) quando não há registros.

---

## 2. Abordagem Arquitetural

A implementação segue rigorosamente os pilares de engenharia definidos para o projeto:

### 2.1. Preservação de Compatibilidade e Histórico Legado
- O contrato existente `/conta/terco/conclusoes` (`IRosaryCompletionStore`) foi mantido intacto para não quebrar conquistas (`AccountAchievementsEvaluator`) nem exigir migração de dados legados.
- Foi criado um novo log append-only versionado dedicado em `/conta/atividades` (`IDevotionalActivityStore`) para **leituras diárias realizadas** (`LEITURA_DIARIA`) e **orações feitas** (`ORACAO`).
- No cliente, o serviço puro `AccountCalendarBuilder` unifica as duas fontes em tempo de leitura, deduplicando por `Id` e garantindo que todo o histórico anterior de terços rezados apareça imediatamente no calendário.

### 2.2. Fluxo de Dados (Offline-First + Sincronização Versionada)

```mermaid
flowchart LR
  subgraph Telas["Telas Compartilhadas (Liturg.UI.Razor)"]
    LIT["LiturgyScreen\n(Marcar leitura concluída)"]
    ORA["PrayerDetailScreen\n(Marcar como rezada)"]
    TER["RosaryPlayerScreen\n(Conclusão automática)"]
    CAL["AccountScreen\n(Aba Calendário)"]
  end

  subgraph Cliente["Liturg.Client.Shared"]
    DAS["IDevotionalActivityStore"]
    RCS["IRosaryCompletionStore"]
    ACB["AccountCalendarBuilder"]
    SYNC["AccountSyncService"]
    HTTP["AccountApiClient\n(HTTP + Result<T>)"]
  end

  subgraph Local["Persistência Offline"]
    WEB["Web/PWA\nlocalStorage"]
    MOB["Mobile MAUI\nSQLite"]
  end

  subgraph Backend["Módulo Account (Liturg.ApiHost)"]
    API["AccountEndpoints\nGET/POST /conta/atividades"]
    APP["GetDevotionalActivities\nAppendDevotionalActivities"]
    REPO["IAccountRepository /\nSqlAccountRepository"]
    SQL[("SQL Server\naccount.DevotionalActivityLogs")]
  end

  LIT --> DAS
  ORA --> DAS
  TER --> RCS
  DAS --> ACB
  RCS --> ACB
  ACB --> CAL

  DAS --> WEB
  DAS --> MOB
  DAS --> SYNC
  SYNC --> HTTP
  HTTP -- "HTTP JSON" --> API
  API --> APP --> REPO --> SQL
```

### 2.3. Decisões Técnicas Principais

1. **Padrão `Result<T>` e Controle de Versão (ADR-0019 / ADR-0029):**
   - Validações de entrada (`DevotionalActivityRules`) e erros previsíveis retornam `Result` / `SyncWriteResult<T>`, sem exceções para controle de fluxo.
   - A escrita em `POST /conta/atividades` valida a versão enviada pelo cliente. Em caso de versão atrasada, a API retorna HTTP `422 Unprocessable Entity` com `ProblemDetails` contendo cópias de servidor e cliente; o `AccountSyncService` realiza automaticamente a busca da versão remota, mescla append-only por `Id` e reenvia.
2. **Offline-First em Web/PWA e Mobile:**
   - **Web (`Liturg.Web.Client`):** `WebDevotionalActivityStore` persiste em `localStorage` sob a chave `liturg.devotional.activities`.
   - **Mobile (`Liturg.Client.Device` / `Liturg.Mobile`):** `SqliteDevotionalActivityStore` persiste na tabela `devotional_activity_state` do banco SQLite local.
   - Ao marcar uma leitura ou oração sem internet, o registro é gravado imediatamente no dispositivo e sincronizado automaticamente na próxima sessão online.
3. **Isolamento de Módulos e UI (ADR-0005 / ADR-0013):**
   - Projetos de cliente comunicam-se com o backend exclusivamente via HTTP (`AccountApiClient`).
   - `Liturg.UI.Razor` permanece independente de módulos de domínio, recebendo apenas modelos imutáveis (`AccountCalendarModel`, `AccountCalendarDayModel`, `AccountCalendarActivityItemModel`).
4. **Globalização Invariante no WASM (ADR-0021):**
   - `AccountCalendarBuilder` utiliza tabelas explícitas de nomes de meses em Português do Brasil em vez de depender de `CultureInfo("pt-BR")`, garantindo formatação consistente em WebAssembly.
5. **Identidade Visual Pergaminho / Vigília:**
   - Todos os estilos em `liturg.css` utilizam exclusivamente os tokens semânticos existentes (`--liturg-surface-*`, `--liturg-border`, `--liturg-primary`, `--liturg-secondary`, `--liturg-tertiary`), sem branco puro (`#FFFFFF`) ou preto puro (`#000000`).

---

## 3. Contrato HTTP (`/conta/atividades`)

Os novos endpoints estão registrados no grupo autenticado do módulo `Account` (`RequireAuthorization()`, rate limiting `"autenticado"`, `Cache-Control: no-store` e metadados OpenAPI compatíveis com **Scalar**):

- **`GET /conta/atividades`** (`ObterAtividadesDevocionais`)
  - Retorna `200 OK` com `DevotionalActivitiesResponse` (`version`, `entries`).
- **`POST /conta/atividades`** (`AcrescentarAtividadesDevocionais`)
  - Recebe `DevotionalActivitiesPostRequest` (`version`, `entries`).
  - Cada entrada possui: `id` (`Guid`), `activityKind` (`LEITURA_DIARIA` ou `ORACAO`), `referenceDate` (`DateOnly`), `referenceId` (`string?`), `title` (`string`) e `completedAtUtc` (`DateTimeOffset`).
  - Respostas: `200 OK` (log atualizado com versão incrementada), `400 Bad Request` (entrada inválida), `401 Unauthorized` ou `422 Unprocessable Entity` (conflito de versão).

---

## 4. Mapa de Arquivos por Camada

### Backend (`src/Modules/Account`)
- **Domain:** `SyncSnapshots.cs`, `DevotionalActivityRules.cs`, `AccountErrors.cs`, `IAccountRepository.cs`
- **Application:** `GetDevotionalActivities.cs`, `AppendDevotionalActivities.cs`
- **Infrastructure:** `AccountEntities.cs`, `AccountDbContext.cs`, `SqlAccountRepository.cs`, `AccountInfrastructureServiceCollectionExtensions.cs`, Migration `AddDevotionalActivityLog`
- **API:** `AccountContracts.cs`, `AccountEndpoints.cs`

### Cliente (`src/Client`)
- **Shared (`Liturg.Client.Shared`):** `IDevotionalActivityStore.cs`, `AccountJson.cs`, `AccountApiClient.cs`, `AccountSyncService.cs`, `AccountTabNavigation.cs`, `AccountCalendarBuilder.cs`, `AccountPageView.razor`, `LiturgyPageView.razor`, `PrayerDetailPageView.razor`
- **UI (`Liturg.UI.Razor`):** `AccountTabKind.cs`, `AccountCalendarModel.cs`, `AccountScreenModel.cs`, `LiturgIconKind.cs`, `LiturgIconPaths.cs`, `AccountScreen.razor`, `LiturgyScreen.razor`, `PrayerDetailScreen.razor`, `wwwroot/liturg.css`
- **Web (`Liturg.Web.Client`):** `WebDevotionalActivityStore.cs`, `Program.cs`
- **Mobile (`Liturg.Client.Device` & `Liturg.Mobile`):** `LiturgSqliteDatabase.cs`, `SqliteDevotionalActivityStore.cs`, `MauiProgram.cs`

---

## 5. Estratégia de Testes (TDD)

A funcionalidade foi desenvolvida e validada em três camadas de testes:

1. **Testes Unitários (`tests/Unit/Liturg.Tests.Unit`):**
   - `Account/DevotionalActivityUseCaseTests.cs`: validação de entradas, mescla append-only sem duplicação e detecção de conflito de versão (`422`).
   - `WebClient/AccountCalendarBuilderTests.cs`: construção da grade mensal, unificação de terços/leituras/orações, contadores mensais e filtragem do dia selecionado.
   - `WebClient/AccountTabsAndAchievementsTests.cs`: parsing e roteamento da aba `?aba=calendario`.
   - `Device/SqliteDevotionalActivityStoreTests.cs`: persistência e mescla append-only no SQLite local.
2. **Testes de UI (`tests/Ui/Liturg.Tests.Ui`):**
   - `AccountScreenTests.cs`: exibição da aba Calendário, ocultação quando deslogado, navegação de mês, seleção de dia e renderização de atividades.
   - `ActivityRegistrationScreenTests.cs`: botões *"Marcar leitura concluída"* (`LiturgyScreen`) e *"Marcar como rezada"* (`PrayerDetailScreen`).
3. **Testes de Integração (`tests/Integration/Liturg.Tests.Integration`):**
   - `Account/AccountEndpointTests.cs`: autenticação obrigatória (`401`), convergência de `GET/POST /conta/atividades` entre clientes e conflito de versão (`422`).
