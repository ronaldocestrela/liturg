# ADR-0029: Sincronização automática para os dados mais recentes no login

## Status

Aceito

## Contexto

Anteriormente, conforme o [ADR-0019](0019-sincronizacao-versionada.md) e o [ADR-0025](0025-pagina-conta-e-navegacao.md), quando o cliente enviava `PUT /conta/favoritos` após o login ou restauração de sessão e o servidor estava em uma versão mais recente (`422 UnprocessableEntity`), o cliente abria um estado de conflito (`IAccountConflictState`) e exibia o painel manual `SyncConflictPanel` na página `/conta`, pedindo que o usuário escolhesse entre *"Manter aparelho"* ou *"Manter conta"*.

Na prática, ao entrar em um dispositivo novo ou retomar a sessão em outro aparelho, o usuário espera que o aplicativo converja automaticamente para os dados mais recentes da sua conta (favoritos, preferências de tema/escala e conclusões de terço), sem fricção nem caixas de decisão manual abaixo do perfil.

## Decisão

- **Atualização automática no login e na restauração de sessão:** ao autenticar (`SignInAsync`, `RegisterAsync`, `SignInWithExternalAsync`) ou restaurar sessão (`InitializeAsync`), o `AccountSyncService` sincroniza automaticamente para os dados mais recentes:
  - **Favoritos:** consulta `GET /conta/favoritos`. Se `servidor.Version > local.Version`, aplica automaticamente a cópia do servidor (`ApplyRemoteAsync`). Se `servidor.Version == 0` (conta recém-criada ou ainda sem favoritos remotos) e houver favoritos locais salvos offline, envia `PUT /conta/favoritos` para preservá-los na conta.
  - **Preferências (`tema` e `escala`):** consulta `GET /conta/preferencias`. Se `servidor.Version > 0`, aplica `Appearance` e `ReadingScale` localmente preservando `HapticsEnabled` do aparelho (mantendo a regra do ADR-0019) e atualiza a versão conhecida. Se `servidor.Version == 0`, envia as preferências locais via `PUT`.
  - **Conclusões de terço:** mantém a mescla *append-only* automática em `TrySyncCompletionsAsync`.
- **Resolução automática de conflitos `422` em edições:** se um `PUT` de favoritos ou preferências receber `422` (`ErrorType.Conflict`) porque outro dispositivo gravou uma versão mais recente, o cliente adota automaticamente a cópia mais recente do servidor via `GET`, sem exibir painel manual.
- **Contrato com `Result<T>`:** as chamadas de sincronização de favoritos e preferências em `AccountApiClient` passam a retornar `Result<T>` (`Liturg.SharedKernel`), tratando rede indisponível, timeout, `422` e `429` sem exceções de controle de fluxo.
- **Remoção da UI e estado de conflito manual:** removem-se `SyncConflictPanel`, `IAccountConflictState`, `AccountConflictState`, os campos de conflito em `AccountScreenModel` e os callbacks `OnKeepDevice`/`OnKeepAccount` em `AccountScreen` e `AccountPageView`.
- **Preservação do backend:** o controle de concorrência otimista por `version` e a resposta `422` no módulo `Account` permanecem inalterados para impedir sobrescritas por clientes obsoletos.

## Consequências

- A experiência de login torna-se direta e sem ruído visual na página `/conta`, alinhada ao tom sóbrio do LITURG.
- Clientes permanecem estritamente isolados do backend (comunicação exclusiva via HTTP, ADR-0005) e o funcionamento offline permanece íntegro (ADR-0003).
- Este ADR complementa e atualiza a estratégia de resolução de conflitos no cliente descrita em [ADR-0019](0019-sincronizacao-versionada.md) e [ADR-0025](0025-pagina-conta-e-navegacao.md).
