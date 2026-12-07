# ADR-0027: Navegação por abas na página de Conta (Informações, Favoritos e Conquistas)

## Status

Aceito

## Contexto

Com a promoção da área de conta para a rota dedicada `/conta` (ADR-0025), a tela concentrava apenas o fluxo de autenticação, dados básicos do usuário autenticado e resolução de conflitos de sincronização. Entretanto, o usuário precisa de um espaço centralizado para consultar rapidamente suas orações favoritas e acompanhar sua constância devocional (conquistas/marcos de oração) sem perder o funcionamento offline-first nem exigir login obrigatório para o uso básico do aplicativo.

Além disso, o backend já dispõe dos endpoints versionados `GET /conta/terco/conclusoes` e `POST /conta/terco/conclusoes` (ADR-0019), mas o cliente ainda não persistia localmente o histórico de conclusões de terços nem o sincronizava.

## Decisão

- Organizar a página `/conta` (`AccountScreen` em `Liturg.UI.Razor` e `AccountPageView` em `Liturg.Client.Shared`) em **três abas navegáveis** acessíveis via `role="tablist"` e query string opcional `?aba=perfil|favoritos|conquistas`:
  1. **Informações (`perfil`, padrão):** Fluxo de acesso (Entrar, Criar conta e provedores sociais) quando deslogado; dados de perfil, resumo de sincronização, conflitos (`SyncConflictPanel`) e ação de sair quando autenticado.
  2. **Favoritos (`favoritos`):** Lista de orações favoritadas resolvidas a partir de `IFavoritesStore` e catálogo local/online, com navegação direta para `/oracoes/{id}` e remoção imediata de favoritos.
  3. **Conquistas (`conquistas`):** Marcos devocionais sóbrios calculados de forma determinística no cliente (`AccountAchievementsEvaluator`) a partir do histórico local/sincronizado de conclusões de terço e da contagem de orações favoritas.
- Manter as três abas acessíveis **mesmo sem login e em modo offline**, garantindo paridade entre Web/PWA e Mobile.
- Introduzir a abstração local `IRosaryCompletionStore` em `Liturg.Client.Shared` com implementações em `localStorage` (`WebRosaryCompletionStore` em `Liturg.Web.Client`) e SQLite (`SqliteRosaryCompletionStore` em `Liturg.Client.Device`), registrando conclusões no `RosaryPlayerPageView` quando o terço é concluído.
- Expandir `AccountApiClient` com `GetCompletionsAsync` e `AppendCompletionsAsync` retornando `Result<T>` (`Liturg.SharedKernel`), e `AccountSyncService` para sincronizar e mesclar conclusões de forma append-only (ADR-0019).
- Preservar integralmente o isolamento de `Liturg.UI.Razor` (referenciando apenas `Liturg.SharedKernel`, ADR-0013) e a separação HTTP-only entre clientes e backend (ADR-0005).

## Consequências

- O usuário acompanha suas orações favoritas e marcos devocionais em um único ponto (`/conta`), tanto offline quanto sincronizado entre dispositivos ao entrar na conta.
- Não há necessidade de novas migrações no SQL Server nem de novos endpoints no `Liturg.ApiHost`, pois o contrato append-only de `/conta/terco/conclusoes` já existia.
- Testes unitários, de armazenamento local (Web/SQLite) e de UI (`bUnit`) passam a cobrir o comportamento das abas, o avaliador de conquistas e a sincronização de conclusões.
