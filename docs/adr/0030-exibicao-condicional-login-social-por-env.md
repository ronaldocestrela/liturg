# ADR-0030: Exibição condicional de botões de login social conforme `.env`

## Status

Aceito (atualiza o item 4 do [ADR-0026](0026-login-social-conta-web-mobile.md))

## Contexto

O [ADR-0026](0026-login-social-conta-web-mobile.md) introduziu a descoberta de provedores via `GET /conta/provedores` e adicionou os botões de Google, Microsoft e Apple na tela `/conta`. Entretanto, os três botões eram renderizados incondicionalmente mesmo quando `GOOGLE_AUTH_ENABLED`, `MICROSOFT_AUTH_ENABLED` ou `APPLE_AUTH_ENABLED` estavam definidos como `false` no arquivo `.env` do `Liturg.ApiHost`, levando o usuário a clicar em opções indisponíveis e receber `account.provider_unavailable`.

## Decisão

1. **Consulta prévia via HTTP (`AccountSessionService.GetEnabledExternalProvidersAsync`):**
   - Mantendo o isolamento estrito entre Backend e Frontend (ADR-0005), nenhum projeto cliente lê `.env` diretamente.
   - `AccountSessionService` expõe `GetEnabledExternalProvidersAsync(CancellationToken)` retornando `Result<IReadOnlyList<string>>` a partir de `GET /conta/provedores`, filtrando apenas provedores com `enabled == true` e `clientId` não vazio.
   - Resultados bem-sucedidos são reaproveitados no cache em memória de provedores; falhas de rede/offline não são cacheadas para permitir nova tentativa quando a conexão retornar.
2. **Renderização condicional e fail-closed em `AccountScreen.razor`:**
   - `AccountScreenModel` recebe `EnabledSocialProviders` (padrão `null`, fail-closed).
   - `AccountPageView.razor` consulta os provedores ativos ao inicializar (quando não autenticado) e ao encerrar sessão (`SignOutAsync`), sem bloquear o render inicial do formulário de e-mail e senha.
   - `AccountScreen.razor` exibe apenas os botões cujos provedores estão presentes em `EnabledSocialProviders`. Quando nenhum provedor está ativo (todos `false` no `.env`, `ClientId` ausente ou dispositivo offline), o divisor *"ou continue com"* e o grupo de botões sociais são completamente ocultados.

## Consequências

- A visibilidade de cada botão social em Web/PWA e Mobile é controlada exclusivamente pelas flags `<PROVEDOR>_AUTH_ENABLED` (e respectivo `<PROVEDOR>_CLIENT_ID`) no `.env` do `Liturg.ApiHost`, sem necessidade de rebuild dos clientes.
- Em modo offline ou com todos os provedores desabilitados, a tela `/conta` apresenta uma interface limpa apenas com e-mail e senha, preservando a leitura offline de liturgia, terços e orações.
- A proteção de backend em `POST /conta/entrar/{provedor}` permanece intacta retornando `account.provider_unavailable` caso um cliente desatualizado tente autenticar com provedor desabilitado.
