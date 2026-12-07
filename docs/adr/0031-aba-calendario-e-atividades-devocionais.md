# ADR-0031: Aba Calendário em `/conta` e log append-only de atividades devocionais

## Status

Aceito

## Contexto

Com a consolidação da página `/conta` em abas (ADR-0027), o usuário acompanha suas orações favoritas e conquistas baseadas nas conclusões de terço. Entretanto, falta uma visão cronológica unificada da constância diária de oração que reúna em um calendário mensal todas as práticas devocionais realizadas:

- **Terços rezados** (já registrados automaticamente ao concluir o roteiro via `IRosaryCompletionStore` e `/conta/terco/conclusoes`);
- **Leituras diárias realizadas** (na tela de Liturgia);
- **Orações feitas** (na tela de detalhe de cada oração).

É necessário preservar integralmente o histórico existente de conclusões de terço, manter o funcionamento offline-first em Web/PWA e Mobile e sincronizar os novos registros entre dispositivos seguindo o padrão versionado da ADR-0019 e ADR-0029.

## Decisão

1. **Nova aba Calendário em `/conta`:**
   - Expandir `AccountTabKind` e `AccountTabNavigation` para incluir `Calendario` (`?aba=calendario`).
   - Exibir grade mensal navegável com indicadores visuais nas cores de acento do sistema Pergaminho/Vigília (primária para Leitura Diária, terciária para Terço, secundária para Oração), resumo mensal e lista detalhada das atividades do dia selecionado.
2. **Registro explícito na Liturgia e nas Orações:**
   - Na tela de Liturgia (`LiturgyScreen` / `LiturgyPageView`), disponibilizar ação explícita para marcar a leitura da data exibida como concluída.
   - Na tela de detalhe da Oração (`PrayerDetailScreen` / `PrayerDetailPageView`), disponibilizar ação explícita para marcar a oração como rezada no dia atual.
   - O registro de Terço rezado permanece automático ao concluir o último passo no player (`RosaryPlayerPageView`).
3. **Log append-only versionado de atividades (`/conta/atividades`):**
   - Manter `/conta/terco/conclusoes` intacto para preservar compatibilidade e histórico existente.
   - Adicionar ao módulo `Account` os contratos `DevotionalActivityEntry` (`Id`, `ActivityKind`, `ReferenceDate`, `ReferenceId`, `Title`, `CompletedAtUtc`) e `DevotionalActivityLog` (`Version`, `Entries`), persistidos em `account.DevotionalActivityLogs` no SQL Server.
   - Expor os endpoints autenticados `GET /conta/atividades` e `POST /conta/atividades` com semântica append-only, controle de versão (HTTP `422` em conflito), `Cache-Control: no-store`, rate limiting `"autenticado"` e metadados OpenAPI compatíveis com Scalar.
4. **Offline-first e unificação no cliente:**
   - Introduzir `IDevotionalActivityStore` em `Liturg.Client.Shared`, implementado com `localStorage` em `Liturg.Web.Client` (`WebDevotionalActivityStore`) e SQLite em `Liturg.Client.Device` (`SqliteDevotionalActivityStore`).
   - Expandir `AccountApiClient` e `AccountSyncService` para sincronizar e mesclar atividades automaticamente.
   - Unificar `IRosaryCompletionStore` e `IDevotionalActivityStore` no cliente por meio do serviço puro `AccountCalendarBuilder`.

## Consequências

- O histórico anterior de terços concluídos aparece imediatamente no calendário sem necessidade de migração de dados legados.
- O usuário pode registrar leituras diárias e orações mesmo sem conexão com a internet, sincronizando automaticamente ao retomar conectividade com sessão autenticada.
- A separação estrita entre Backend e Frontend via HTTP (ADR-0005) e o isolamento de `Liturg.UI.Razor` (ADR-0013) permanecem preservados.
