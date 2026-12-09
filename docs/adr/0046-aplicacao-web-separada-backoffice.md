# ADR-0046: Aplicação web separada `Liturg.Backoffice`

## Status

Aceito (complementa [ADR-0005](0005-clientes-somente-http.md), [ADR-0041](0041-modulo-backoffice-e-isolamento.md), [ADR-0042](0042-seguranca-administrativa-rbac-e-auditoria.md), [ADR-0044](0044-privacidade-lgpd-e-gestao-administrativa.md) e [ADR-0045](0045-apis-analiticas-custos-anomalias-llm.md))

## Contexto

Com as APIs administrativas sob `/api/v1/admin/*` concluídas nas Fases 2, 3 e 4 (`Liturg.Modules.Backoffice`), a **Fase 5** entrega a interface web operacional para análise de consumo/custos/anomalias de LLM, gestão 360° de usuários/assinaturas/cotas e consulta à trilha de auditoria.

Essa superfície precisa permanecer estritamente separada do aplicativo devocional público (`Liturg.Web`, `Liturg.UI.Razor`, `Liturg.Mobile`), sem PWA, sem AdSense, sem catálogos offline e sem qualquer acoplamento a projetos de `Infrastructure`, Entity Framework Core ou SQL Server.

## Decisão

1. **Projeto Blazor Web independente (`src/Client/Liturg.Backoffice`):**
   - Utilizar **Blazor Web App com modo `InteractiveServer`** em um único projeto (`net10.0`), evitando um projeto cliente WASM adicional, reduzindo o peso operacional e simplificando o container isolado na Fase 6.
   - Referenciar exclusivamente `Liturg.SharedKernel` (para `Result<T>`, `Error` e `IClock`), sem referências a `Liturg.Web`, `Liturg.UI.Razor`, `Liturg.Client.Shared`, `Infrastructure` ou pacotes EF Core/SQL Server — verificado automaticamente em `ClientUiBoundaryTests`.
   - Configurar portas de desenvolvimento `http://localhost:5250` e `https://localhost:7250`, já autorizadas em `Cors:BackofficeAllowedOrigins` no `Liturg.ApiHost`.
2. **Comunicação 100% HTTP com `Result<T>` e refresh rotativo automático:**
   - Centralizar chamadas em `IBackofficeApiClient` / `BackofficeApiClient` apontando para `Api:BaseUrl`, convertendo falhas HTTP (`ProblemDetails`) e erros de rede/timeout em `Result<T>` / `Result`.
   - Interceptar `401 Unauthorized` via `BackofficeAuthenticatedHttpMessageHandler` + `BackofficeSessionRefresher` (serializado com `SemaphoreSlim`) acionando `POST /api/v1/admin/auth/refresh`, com encerramento automático de sessão e redirecionamento para `/login` quando o refresh falhar por `400`/`401`/`403`.
   - Persistir a sessão do operador em `sessionStorage` do navegador (escopo da aba), sobrevivendo a recarregamentos (`F5`) e limpando credenciais ao encerrar a aba.
3. **Exportação CSV segura e privacidade (LGPD):**
   - Baixar `/api/v1/admin/llm/export.csv` via `BackofficeApiClient` (com cabeçalho `Authorization: Bearer`) e iniciar download no navegador via Blob JS (`backoffice.js`), sem jamais trafegar JWT em query strings.
   - Exibir apenas metadados operacionais, métricas agregadas e desfechos — nunca conteúdo textual de conversas do Assistente.
   - Aplicar renderização condicional por papel (`Analyst` somente leitura; `Support` para ciclo de vida, sessões e cotas; `Admin` para assinatura manual e alteração de papéis) e exigir motivo preenchido (`1..500` caracteres) em modal de confirmação para toda ação mutável.
4. **Identidade visual e observabilidade operacional:**
   - Reutilizar os tokens oficiais **Pergaminho** e **Vigília** e a tipografia **Cormorant Garamond** + **Plus Jakarta Sans** (`agents.md` §5) em folha própria `wwwroot/backoffice.css` com fontes locais embutidas e verificação automatizada contra cores proibidas.
   - Renderizar gráficos de série temporal em SVG puro (`LlmTimeseriesChart`), sem dependências externas de gráficos em JavaScript.

## Consequências

- **Isolamento preservado:** o Backoffice evolui e é implantado de forma independente do aplicativo devocional, com testes de fronteira impedindo regressões de acoplamento.
- **Segurança operacional:** tokens administrativos ficam restritos à aba (`sessionStorage`), renovam-se de forma transparente e nunca aparecem em URLs.
- **Testabilidade elevada:** contratos puros, cliente HTTP com `Result<T>` e componentes Razor desacoplados permitem cobertura abrangente em `Liturg.Tests.Unit` e `Liturg.Tests.Ui` (`bUnit`).
