# Guia de Correção para Agentes LLM — Adequação Google AdSense (LITURG)

> **Referência da Política:** `https://support.google.com/adsense/answer/10502938?hl=pt-BR`
> (Google Publisher Policies — *Google-served ads on screens without publisher-content* / Inventário de baixo valor e regras de exibição de anúncios).
>
> **Objetivo deste documento:** Instruir um agente LLM a auditar e aplicar as correções necessárias no repositório **LITURG** (`Liturg.Web`, `Liturg.Mobile`, `Liturg.UI.Razor` e `Liturg.ApiHost`), preservando a arquitetura, o TDD e a identidade visual (*Pergaminho* e *Vigília*).

---

## 1. Contexto Arquitetural Obrigatório

Antes de alterar qualquer arquivo, respeite as regras já definidas no `agents.md` do projeto:

* **Backend:** .NET 10, Monólito Modular (`Liturgy`, `Prayers`, `Rosary`, `SharedKernel`), EF Core + SQL Server, `Result<T>`, Repository Pattern e Minimal APIs com OpenAPI/Scalar.
* **Frontend compartilhado (`Liturg.UI.Razor`):** Componentes Blazor reutilizados por `Liturg.Web` (PWA/WASM) e `Liturg.Mobile` (.NET MAUI Blazor Hybrid).
* **Monetização separada por canal:**
  * `Liturg.Web` (PWA / Web pública) → **Google AdSense**.
  * `Liturg.Mobile` (.NET MAUI) → **Google AdMob** (nativo). **NUNCA** renderize scripts do AdSense dentro do `BlazorWebView`.
* **Testes (TDD):** Toda regra nova ou alterada em serviços de exibição de anúncios ou componentes `AdSlot` deve ser coberta por testes unitários (`xUnit`) e de componente (`bUnit`).
* **Identidade visual:** Mantenha os modos **Pergaminho** (claro) e **Vigília** (escuro), bordas suaves e zero sobreposição ao texto de leitura ou botões de 56 dp (como os do Terço).
* **Documentação viva:** Documente classes/métodos públicos com `<summary>` e registre a decisão em um novo ADR (ex.: `ADR-XXXX-politica-exibicao-anuncios-adsense.md`) se alterar contratos compartilhados.

---

## 2. Regras de Ouro da Política `10502938` (O que DEVE ser corrigido)

1. **Proibido exibir anúncios em telas sem conteúdo do editor**, incluindo:
   * Telas de carregamento (*loading* / *spinner* / *skeleton*).
   * Telas de erro (`404`, falha de API, exceção).
   * Estados vazios (ex.: calendário sem atividades, busca sem resultados).
   * Telas de transição, confirmação, *login*, cadastro, configurações ou `/conta`.
   * Estado **Modo offline** (quando não há rede ou a liturgia caiu no fallback local e o criativo do Google não pode ser carregado).
2. **Proibido anúncios dentro do `BlazorWebView` do `.NET MAUI` usando scripts do AdSense.**
3. **Proibido anúncios para assinantes pagos (`IsPremiumUser == true`).**
4. **Proibido layout que induza cliques acidentais:**
   * Nenhum anúncio colado em botões de ação (56 dp), navegação inferior ou contas do terço.
   * Nenhum anúncio sobrepondo texto de leitura contínua (Liturgia, Salmo, Evangelho, Orações).
5. **Presença obrigatória de páginas institucionais e arquivo `ads.txt`:**
   * `ads.txt` na raiz pública de `Liturg.Web`.
   * `app-ads.txt` na raiz do domínio vinculado às lojas para `Liturg.Mobile`.
   * Páginas públicas indexáveis e acessíveis pelo rodapé/menu: **Política de Privacidade**, **Termos de Uso**, **Sobre** e **Contato**.

---

## 3. Checklist de Execução (Passo a Passo para o Agente)

### Etapa 1 — Auditoria Inicial
1. Busque por todas as ocorrências de `adsbygoogle`, `googlesyndication`, `AdSlot`, `IAdService` e tags `<script>` de anúncios na solution.
2. Liste todas as rotas/páginas Blazor existentes em `Liturg.UI.Razor` e `Liturg.Web`.
3. Classifique cada rota em:
   * **Permitida para anúncio (com conteúdo real):** Listas/categorias de orações, páginas editoriais/guias, rodapé de páginas de conteúdo já carregadas.
   * **Bloqueada para anúncio:** `/conta`, `/login`, `/configuracoes`, `/ajustes`, `/erro`, `404`, telas de loading, estados vazios e telas de conclusão rápida.

### Etapa 2 — Refatoração do Contrato de Exibição (`IAdService` / `AdSlot`)
Garanta que o componente de anúncio (`AdSlot.razor` em `Liturg.UI.Razor`) **só renderize o slot** quando **todas** as condições abaixo forem verdadeiras:

```csharp
bool PodeExibirAnuncio =
    IsWebHost &&                // Bloqueia AdSense no .NET MAUI (BlazorWebView)
    !IsPremiumUser &&           // Bloqueia para assinantes pagos
    IsOnline &&                 // Bloqueia em Modo offline
    IsContentLoaded &&          // Bloqueia durante loading/spinner
    HasMeaningfulContent &&     // Bloqueia em estado vazio ou erro
    IsRouteAllowed;             // Bloqueia em /conta, /login, /ajustes, etc.
```

* Se qualquer condição for `false`, o componente **não deve renderizar nem o `<ins>` nem um espaço em branco reservado** (evitar "buracos" na UI).
* Garanta que `AdSlot.razor` receba um parâmetro explícito `HasContent` (`bool`) vindo da página pai, para impedir renderização acidental em falhas da API `liturgia.up.railway.app/v2/`.
* Adicione `<summary>` em todas as propriedades e métodos públicos criados/alterados.

### Etapa 3 — Limpeza do Host Mobile (`Liturg.Mobile`)
1. Verifique `Liturg.Mobile/wwwroot/index.html` (e equivalentes) e **remova qualquer script do AdSense** (`adsbygoogle.js`).
2. Garanta que a implementação de `IAdService` registrada em `Liturg.Mobile` retorne `CanShowWebAds = false` (usando apenas AdMob nativo quando habilitado).

### Etapa 4 — Isolamento no Host Web (`Liturg.Web`) e `ads.txt`
1. Em `Liturg.Web`, mova/valide o carregamento do script do AdSense apenas para o host web.
2. Verifique a existência de `Liturg.Web/wwwroot/ads.txt` (e `app-ads.txt` se o domínio for compartilhado). Caso não existam, crie placeholders documentados com comentário claro indicando onde inserir o `pub-id` real do Google.
3. Confirme que não há chamadas de anúncios em rotas de erro (`NotFound`, `Error.razor`).

### Etapa 5 — Páginas Institucionais e Valor de Conteúdo
1. Verifique se existem rotas públicas e acessíveis na navegação/rodapé do `Liturg.Web`:
   * `/privacidade` (Política de Privacidade)
   * `/termos` (Termos de Uso)
   * `/sobre` (Sobre o LITURG e propósito do projeto)
   * `/contato` (Canal de contato)
2. Caso alguma falte, crie o componente básico seguindo os modos **Pergaminho** e **Vigília**, com texto em Português do Brasil (sóbrio e acolhedor) e **sem anúncios** nessas páginas ou apenas com conteúdo claro e completo.
3. Se `Liturg.Web` usar carregamento puramente client-side (WASM), documente ou habilite *prerendering*/SSR para que crawlers do Google consigam ler o HTML inicial com conteúdo real (em vez de apenas um loader).

### Etapa 6 — Espaçamento e Prevenção de Cliques Acidentais (CSS / UI)
1. No CSS do componente `AdSlot`:
   * Aplique margem vertical mínima de `24px` (`1.5rem`) separando o anúncio de qualquer botão, link de navegação ou cartão interativo.
   * Garanta que o anúncio respeite o tema ativo (`Pergaminho` / `Vigília`) com um rótulo discreto (ex.: `"Publicidade"`) e borda sutil (`#E6DEC9` no claro / `#332B24` no escuro).
   * Não posicione `AdSlot` de forma fixa (`position: fixed`) sobrepondo texto ou botões de 56 dp.

### Etapa 7 — Testes Automatizados (TDD)
Escreva ou atualize testes em `bUnit` e `xUnit` cobrindo obrigatoriamente:
1. `AdSlot` **não renderiza** quando `IsPremiumUser == true`.
2. `AdSlot` **não renderiza** quando `IsOnline == false` (Modo offline).
3. `AdSlot` **não renderiza** quando `IsContentLoaded == false` ou `HasContent == false`.
4. `AdSlot` **não renderiza** quando o host for mobile (`IsWebHost == false`).
5. `AdSlot` **não renderiza** em rotas bloqueadas (ex.: `/conta`, `/login`, `/ajustes`, `/erro`).
6. `AdSlot` **renderiza corretamente** apenas quando todas as condições são satisfeitas em uma rota de conteúdo permitida.

---

## 4. Critérios de Aceite (Definition of Done)

O agente só deve considerar a tarefa concluída quando:
- [ ] Nenhum script do AdSense existir no projeto `Liturg.Mobile`.
- [ ] Nenhum anúncio for renderizado em telas de loading, erro, vazio, offline ou `/conta`.
- [ ] Assinantes pagos nunca visualizarem slots de anúncio.
- [ ] Existirem margens seguras entre anúncios e botões interativos (sem cliques acidentais).
- [ ] Páginas institucionais (`/privacidade`, `/termos`, `/sobre`, `/contato`) e `ads.txt` estiverem verificadas/criadas.
- [ ] Todos os testes unitários e `bUnit` passarem (`dotnet test`).
- [ ] Um resumo claro das alterações realizadas for apresentado ao final.