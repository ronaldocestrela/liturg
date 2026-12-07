# ADR-0026: Login social (Google, Microsoft e Apple) na página `/conta` para Web e Mobile

## Status

Aceito

## Contexto

O [ADR-0018](0018-identidade-jwt-e-dado-pessoal.md) definiu que o módulo `Account` suporta entrada social via Google, Microsoft e Apple convergindo na mesma conta por e-mail atestado, e o [ADR-0025](0025-pagina-conta-e-navegacao.md) promoveu a área de conta para a rota dedicada `/conta`. Contudo:

- A tela `/conta` (`AccountScreen`) exibia apenas e-mail e senha, sem os botões de Google, Microsoft e Apple.
- Não havia contrato HTTP para os clientes descobrirem a disponibilidade e os `ClientId`s públicos configurados no `Liturg.ApiHost` sem duplicar segredos ou exigir rebuild do cliente Web.
- O verificador `ConfiguredExternalIdentityVerifier` aceitava apenas tokens sintéticos `test:...`, sem validação criptográfica OIDC/JWKS real dos `id_token` emitidos por Google, Microsoft e Apple.

## Decisão

1. **Descoberta pública via HTTP (`GET /conta/provedores`):**
   - O módulo `Account.Api` expõe `GET /conta/provedores` (rate limit `anonimo`, documentado em OpenAPI/Scalar) retornando `provider`, `enabled` e `clientId` para `google`, `microsoft` e `apple`.
   - `ClientSecret` **nunca** é exposto ao cliente. Quando um provedor está com `Enabled=false` ou sem `ClientId`, `clientId` retorna `null`.
2. **Validação real OIDC/JWKS no backend (`ConfiguredExternalIdentityVerifier`):**
   - Em todos os ambientes, tokens JWT reais são validados contra as chaves JWKS / discovery OIDC do respectivo provedor (assinatura, emissor, audiência igual ao `ClientId` configurado e expiração).
   - O atalho `test:email|nome|subject` utilizado por testes de integração fica restrito a ambientes não produtivos (`!IHostEnvironment.IsProduction()`).
   - Falhas de validação, indisponibilidade de provedor ou erro de rede são convertidas em `Result<ExternalIdentityClaims>` (`AccountErrors.ProviderUnavailable` ou `AccountErrors.ProviderTokenInvalid`), sem exceções de controle de fluxo.
3. **Aquisição desacoplada por plataforma (`IExternalAuthProviderClient`):**
   - `Liturg.Client.Shared` define `IExternalAuthProviderClient`, mantendo os clientes isolados do backend (ADR-0005) e preservando o funcionamento offline-first (ADR-0003).
   - **Web (`Liturg.Web.Client`):** `WebExternalAuthProviderClient` aciona `window.liturgExternalAuth` sob demanda (sem scripts de terceiros no carregamento inicial): popup OIDC com `response_type=id_token` + página estática mesma-origem `/conta-callback.html` para Google e Microsoft, e SDK oficial da Apple (`appleid.auth.js` com `usePopup: true`) carregado sob demanda para Apple.
   - **Mobile (`Liturg.Mobile`):** `MauiExternalAuthProviderClient` utiliza `WebAuthenticator.Default.AuthenticateAsync` com callback `liturg://auth/callback`.
4. **Experiência na página `/conta` (`Liturg.UI.Razor`):**
   - Os botões **Continuar com Google**, **Continuar com Microsoft** e **Continuar com Apple** são exibidos tanto no modo **Entrar** quanto em **Criar conta**, respeitando integralmente os tokens visuais **Pergaminho** e **Vigília**. *(Atualizado pelo [ADR-0030](0030-exibicao-condicional-login-social-por-env.md): os botões e o divisor *"ou continue com"* só são exibidos quando o respectivo provedor está habilitado no `.env` e reportado ativo por `GET /conta/provedores`.)*
   - Quando um provedor está desabilitado no ambiente ou o dispositivo está offline, o clique retorna `Result.Failure` com mensagem amigável (*"Entrada social indisponível no momento."* ou *"Sem conexão com o servidor no momento..."*).

## Consequências

- Ativar ou desativar provedores sociais exige apenas ajustar as variáveis de ambiente do `Liturg.ApiHost` (`.env`), sem reconstruir a imagem do `Liturg.Web`.
- O carregamento inicial e o modo offline do PWA não são impactados por scripts de terceiros.
- Todos os fluxos de erro previsíveis (cancelamento, popup bloqueado, offline, provedor desabilitado, token inválido) trafegam em `Result<T>` e são cobertos por testes unitários, de integração e de UI (`bUnit`).
