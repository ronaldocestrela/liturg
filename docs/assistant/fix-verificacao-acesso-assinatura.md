# Correção: Travamento em "Verificando acesso da sua conta..." no Assistente

## 1. Sintoma

Ao acessar a rota `/assistente` (especialmente em navegação direta, recarregamento da página ou retorno do checkout Stripe), a tela ficava permanentemente travada no estado de carregamento exibindo:

> `Verificando acesso da sua conta...`

O problema impedia o carregamento tanto do chat (para assinantes ativos) quanto do paywall (para contas sem assinatura), sem exibir mensagem de erro ou opção de nova tentativa.

---

## 2. Causas Raiz

A investigação revelou duas causas raiz combinadas no cliente Blazor (`Liturg.Client.Shared` e `Liturg.UI.Razor`):

### 2.1. Condição de corrida no ciclo de vida Blazor (`AppShell` × `AccountSessionService` × `AssistantPageView`)

```mermaid
sequenceDiagram
    participant AppShell
    participant AccountSession
    participant SubState as SubscriptionStateService
    participant Page as AssistantPageView

    AppShell->>AppShell: OnInitializedAsync() -> await Preferences.LoadAsync()
    Note over AppShell,Page: Blazor executa o 1º render enquanto AppShell aguarda
    Page->>Page: OnInitializedAsync() -> InitializeAssistantStateAsync()
    Page->>AccountSession: IsAuthenticated? -> false (ainda não inicializado)
    Page-->>Page: Retorna cedo sem chamar SubscriptionState.RefreshAsync()
    AppShell->>AppShell: OnAfterRenderAsync(firstRender=true) -> SyncSubscriptionAndAdsAsync()
    AppShell->>AccountSession: IsAuthenticated? -> false (ignora RefreshAsync)
    AppShell->>AccountSession: await AccountSession.InitializeAsync()
    AccountSession->>AccountSession: Restaura token salvo -> IsAuthenticated = true
    AccountSession-->>SubState: Dispara Changed (AppShell ainda não havia assinado)
    SubState->>SubState: OnAccountSessionChanged() -> IsLoaded = false, IsOffline = false
    SubState-->>Page: Dispara Changed
    Page->>Page: OnStateChanged() -> apenas StateHasChanged()
    Note over Page: IsAuthenticated=true, IsLoaded=false, IsOffline=false => Loading infinito
```

1. Em `src/Client/Liturg.Client.Shared/Layout/AppShell.razor`, a inscrição em `AccountSession.Changed` acontecia **somente após** `await Preferences.LoadAsync()` e `await AccountSession.InitializeAsync()`.
2. Durante o primeiro `await`, o Blazor montava `<AssistantPageView />` e executava `AppShell.OnAfterRenderAsync(firstRender: true)` enquanto `AccountSession.IsAuthenticated` ainda era `false`.
3. Quando `AccountSession.InitializeAsync()` concluía e disparava `Changed`:
   - `AppShell` ainda não estava inscrito em `AccountSession.Changed`;
   - `SubscriptionStateService.OnAccountSessionChanged()` definia `IsLoaded = false`;
   - `AssistantPageView` apenas executava `StateHasChanged()`, sem reacionar `InitializeAssistantStateAsync()`.
4. Com isso, `SubscriptionState.RefreshAsync()` nunca era chamado, deixando `BuildModel()` preso em `AssistantAccessState.Loading`. O mesmo comportamento ocorria ao retornar do checkout Stripe (`?session_id=...`) ou ao autenticar com a página aberta.

### 2.2. Falhas não-offline e não-401 mantinham `IsLoaded = false`

1. Em `src/Client/Liturg.Client.Shared/Services/SubscriptionStateService.cs`, `RefreshAsync` só atribuía `IsLoaded = true` em caso de sucesso, erro `subscriptions.offline` ou `ErrorType.Unauthorized`.
2. Qualquer outra falha retornada pela API (`500`, `502`, `503`, `404`, `429`, `403`, resposta inválida etc.) deixava `IsLoaded = false` e `IsOffline = false`.
3. Como `AssistantPageView.BuildModel()` priorizava `!SubscriptionState.IsLoaded` como `AssistantAccessState.Loading` e `AssistantScreen.razor` não exibia `ErrorMessage` nem botão de nova tentativa nesse estado, qualquer erro inesperado da API também congelava a tela em `Verificando acesso da sua conta...`.
4. Adicionalmente:
   - `SubscriptionsApiClient.SendAsync` não capturava `JsonException`/`NotSupportedException` durante `ReadFromJsonAsync<CurrentSubscriptionJson>` (por exemplo, se um proxy ou fallback SPA retornasse HTML com status `200 OK`);
   - `SubscriptionStateService.VerifyReceiptAndRefreshAsync` não atualizava `IsLoaded` quando a verificação do recibo falhava.

---

## 3. Como Foi Resolvido

### 3.1. Inicialização idempotente de sessão e ordem de eventos no `AppShell`

- **`src/Client/Liturg.Client.Shared/Services/AccountSessionService.cs`**
  - `InitializeAsync()` passou a ser idempotente e coalescida via `Task? _initializeTask`, permitindo que `AppShell` e `AssistantPageView` aguardem a mesma inicialização sem duplicar chamadas ao storage/sync.
  - Exposta a propriedade `IsInitialized` e garantida a limpeza de `_initializeTask` em caso de exceção para permitir nova tentativa.
- **`src/Client/Liturg.Client.Shared/Layout/AppShell.razor`**
  - Movida a inscrição dos eventos (`SettingsPanel.Changed`, `AchievementCelebration.Changed`, `AccountSession.Changed`, `SubscriptionState.Changed`, `Navigation.LocationChanged`) para **antes** dos `await` em `OnInitializedAsync()`.

### 3.2. Resiliência HTTP, deduplicação e estado explícito de erro na assinatura

- **`src/Client/Liturg.Client.Shared/Services/SubscriptionsApiClient.cs`**
  - Protegida a deserialização JSON com `try/catch` para `JsonException` e `NotSupportedException`, retornando `Result.Failure` com código `subscriptions.invalid_response`.
  - Capturado `OperationCanceledException` por timeout (quando `!ct.IsCancellationRequested`) no mesmo fluxo de `subscriptions.offline`.
- **`src/Client/Liturg.Client.Shared/Services/SubscriptionStateService.cs`**
  - Adicionada a propriedade `LastError` (`Error?`), limpa em `Apply`, `ResetState`, `MarkAccessRevoked` e `OnAccountSessionChanged`.
  - Implementada deduplicação de chamadas concorrentes em `RefreshAsync` (`_inFlightRefresh`) para evitar requisições duplicadas simultâneas de `AppShell` e `AssistantPageView`.
  - Todos os ramos de erro não-cancelados agora concluem o estado com `IsLoaded = true` e registram `LastError`, evitando travamento em `Loading`.
  - `VerifyReceiptAndRefreshAsync` passou a realizar fallback seguro em caso de falha, garantindo que `IsLoaded` não permaneça `false`.

### 3.3. Reação a mudanças de autenticação e exibição do estado de erro na UI

- **`src/Client/Liturg.UI.Razor/Models/AssistantAccessState.cs`**
  - Adicionado o valor `Error` ao enum `AssistantAccessState` para distinguir erro temporário de servidor de `Offline`, `Loading` e `Paywall` (evitando exibir paywall indevidamente para assinantes em caso de erro 500).
- **`src/Client/Liturg.Client.Shared/Pages/AssistantPageView.razor`**
  - `InitializeAssistantStateAsync()` aguarda `await AccountSession.InitializeAsync()` antes de verificar `AccountSession.IsAuthenticated` e o parâmetro `session_id` do Stripe, protegido contra reentrância por `_isInitializing`.
  - Criado o handler dedicado `OnAccountSessionChanged()`, que reaciona `InitializeAssistantStateAsync()` quando a sessão passa a ficar autenticada com `SubscriptionState.IsLoaded == false`.
  - `BuildModel()` resolve `AssistantAccessState.Error` quando `SubscriptionState.LastError is not null && !SubscriptionState.HasActiveAccess`.
- **`src/Client/Liturg.UI.Razor/Screens/AssistantScreen.razor`**
  - Adicionado bloco de renderização para `AssistantAccessState.Error` (`data-assistant-error="true"`), exibindo a mensagem de erro amigável e o botão **Tentar novamente** conectado a `OnRetryConnection`.

---

## 4. Validação e Testes

Foram adicionados testes cobrindo todos os cenários da correção:

- **`tests/Unit/Liturg.Tests.Unit/WebClient/AccountSessionServiceTests.cs`**
  - `InitializeAsync_coalesces_concurrent_and_repeated_calls`
- **`tests/Unit/Liturg.Tests.Unit/WebClient/SubscriptionsClientServicesTests.cs`**
  - `GetCurrentAsync_com_json_invalido_retorna_erro_previsivel_sem_excecao`
  - `RefreshAsync_em_erro_500_marca_IsLoaded_e_registra_LastError_sem_travar_loading`
  - `RefreshAsync_concorrente_dispara_apenas_uma_requisicao_http`
  - `VerifyReceiptAndRefreshAsync_em_falha_nao_deixa_IsLoaded_falso`
- **`tests/Unit/Liturg.Tests.Unit/WebClient/AssistantPageViewTests.cs`**
  - `Ao_restaurar_sessao_assincronamente_sai_de_loading_e_carrega_chat_ativo`
  - `Em_erro_500_exibe_estado_erro_e_permite_tentar_novamente`
- **`tests/Ui/Liturg.Tests.Ui/AssistantScreenTests.cs`**
  - `Estado_erro_exibe_mensagem_e_aciona_nova_tentativa`

### Resultados

- `Liturg.Tests.Ui` (filtro `Assistant`): **12/12 passaram**.
- `Liturg.Tests.Unit` (filtro `WebClient`): **158/158 passaram**.
