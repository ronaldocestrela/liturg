# ADR-0025: Página dedicada de Conta na navegação principal

## Status

Aceito

## Contexto

Anteriormente, a seção de login e conta (`AccountSettingsSection`) e a resolução de conflitos de sincronização (`SyncConflictPanel`) ficavam embutidas dentro da gaveta modal de **Ajustes** (`SettingsPanel`) no `AppShell`. Isso misturava preferências locais de leitura/aparência com o fluxo de identidade do usuário e dificultava a descoberta do acesso à conta tanto no Web/PWA quanto no Mobile.

## Decisão

- Promover a área de conta para uma página dedicada na rota **`/conta`**, compartilhada entre Web (`Liturg.Web.Client`) e Mobile (`Liturg.Client.Shared`) por meio de `AccountPageView` e do componente visual `AccountScreen` em `Liturg.UI.Razor`.
- Adicionar **`Conta`** como 4º destino da navegação principal (`NavigationDestination.Conta` em `LiturgNavigation` e `AppShellNavigation`).
- Quando o usuário não está autenticado, `/conta` exibe as opções de acesso (**Entrar** e **Criar conta**), reforçando que a leitura básica de liturgia, terços e orações continua livre sem login e offline.
- Quando autenticado, `/conta` exibe as informações da conta (nome de exibição, e-mail, resumo de sincronização e eventuais conflitos via `SyncConflictPanel` — *removido no [ADR-0029](0029-sincronizacao-automatica-mais-recente-no-login.md) em favor da atualização automática para os dados mais recentes*) e a ação de encerrar sessão (**Sair**).
- Evoluir `AccountApiClient` e `AccountSessionService` para retornar `Result` (`Liturg.SharedKernel`), tratando falhas de validação, credenciais, conflito e ausência de rede/modo offline sem exceções de controle de fluxo.
- Marcar `/conta` com `noindex, nofollow` no `PageMetadataResolver` e `Disallow: /conta` em `robots.txt`.

## Consequências

- A gaveta de **Ajustes** (`SettingsPanel`) volta a ter responsabilidade única sobre preferências locais (tamanho do texto, aparência, vibração e cookies).
- O componente obsoleto `AccountSettingsSection` é removido, reduzindo duplicação.
- Clientes permanecem isolados do backend, comunicando-se exclusivamente via HTTP (ADR-0005), e a experiência offline permanece íntegra (ADR-0003).
