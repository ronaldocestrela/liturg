# ADR-0028: Modal de celebração de conquistas devocionais offline-first

## Status

Aceito

## Contexto

Com a introdução da aba de Conquistas na página `/conta` (ADR-0027), os marcos devocionais passaram a ser avaliados de forma determinística no cliente (`AccountAchievementsEvaluator`) a partir do histórico de terços concluídos (`IRosaryCompletionStore`) e das orações favoritas (`IFavoritesStore`). Entretanto, o usuário só percebia que havia alcançado uma nova conquista quando navegava manualmente até `/conta?aba=conquistas`.

É necessário reconhecer o alcance de cada marco no momento em que ele acontece, exibindo um modal sóbrio e reverente parabenizando pela conquista, preservando o funcionamento offline-first, a paridade entre Web/PWA e Mobile (.NET MAUI) e o isolamento estrito entre UI, cliente compartilhado e backend.

## Decisão

- Criar o componente visual puro `AchievementCelebrationModal` em `Liturg.UI.Razor` (referenciando apenas `Liturg.SharedKernel`, ADR-0013), respeitando os tokens **Pergaminho** e **Vigília**, tipografia editorial (*Cormorant Garamond* e *Plus Jakarta Sans*), `SacredOrnamentDivider`, acessibilidade (`role="dialog"`, `aria-modal="true"`, fechamento por `Escape` e backdrop) e ausência de ruído visual ou emojis.
- Introduzir `AchievementCelebrationService` em `Liturg.Client.Shared` para:
  - Capturar o snapshot de conquistas desbloqueadas antes de mutações locais (`RosaryPlayerPageView` ao concluir um terço e `PrayerDetailPageView` ao favoritar orações);
  - Detectar transições `IsUnlocked: false -> true` após a mutação;
  - Gerenciar uma **fila FIFO** para casos em que uma única ação desbloqueia múltiplas conquistas simultaneamente (ex.: *Constância no Terço* e *Ciclo dos Mistérios*), exibindo-as em sequência com indicador discreto (`1 de N`).
- Introduzir a abstração local `IAchievementCelebrationStore` em `Liturg.Client.Shared`, com implementações em `localStorage` (`WebAchievementCelebrationStore` em `Liturg.Web.Client`) e SQLite (`SqliteAchievementCelebrationStore` e tabela `celebrated_achievements` em `Liturg.Client.Device`), garantindo idempotência (não reexibir o modal ao desfavoritar e favoritar novamente a 3ª oração nem disparar retroativamente em sincronizações de histórico antigo).
- Renderizar o modal globalmente no `AppShell.razor`, oferecendo as ações **"Continuar"** (ou **"Próxima conquista"**) e **"Ver conquistas"** (navegação direta para `/conta?aba=conquistas`).

## Consequências

- O usuário recebe reconhecimento imediato e coerente com a identidade do LITURG ao alcançar qualquer marco devocional, mesmo sem conexão com a internet e sem login.
- Não há necessidade de novas migrações no SQL Server nem de novos endpoints no `Liturg.ApiHost`.
- Testes unitários (serviço e persistência Web/SQLite) e de UI (`bUnit` para o modal e verificação de hexadecimais proibidos) garantem regressão zero.
