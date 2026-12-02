# AGENTS.md — Guia de Onboarding e Governança Técnica do Projeto LITURG

Este documento é a **fonte única de verdade** para agentes de IA (LLMs) e desenvolvedores que atuam no repositório **LITURG**. Leia-o integralmente antes de criar arquivos, propor refatorações ou escrever código.

## 1. Visão Geral do Produto

* **Nome do Produto:** **LITURG** (aplicativo católico de liturgia diária, terços guiados e orações tradicionais).
* **Tom e Voz:** Sóbrio, reverente, acolhedor e voltado à leitura sagrada (Português do Brasil). Evitar urgência comercial, emojis ou ruído visual.
* **Requisito Crítico de Produto (Offline-First com Fallback Automático):**
  * O aplicativo busca a liturgia diária em tempo real pela API pública **Liturgia Diária** (`https://liturgia.up.railway.app/v2/`), enviando dia, mês e ano selecionados para obter celebração, cor litúrgica, leituras, salmo, Evangelho e orações da Missa (com base no lecionário da CNBB).
  * Quando o dispositivo estiver sem conexão ou a API demorar a responder / falhar, o aplicativo deve acionar automaticamente um **catálogo local embutido** organizado por dia da semana e tempo litúrgico, exibindo o selo **"Modo offline"** no topo da tela para garantir que o usuário nunca fique sem as leituras.
* **Contas e Sincronização:** Haverá cadastro/autenticação de conta de usuário para sincronizar favoritos, progresso/histórico de oração e preferências entre dispositivos (Web/PWA e Mobile). A leitura básica de liturgia, orações e terço deve funcionar mesmo sem login.

## 2. Stack Tecnológica e Arquitetura da Solution

* **Plataforma:** **.NET 10** (C# 14), solution moderna no formato `.slnx` (`Liturg.slnx`).
* **Arquitetura Backend:** **Monólito Modular** com persistência em **SQL Server** via **Entity Framework Core**.
* **Arquitetura Frontend:**
  * UI compartilhada em **Razor Class Library (`Liturg.UI.Razor`)**.
  * Cliente Web/PWA em **Blazor (`Liturg.Web`)**.
  * Cliente Mobile (Android/iOS) em **.NET MAUI Blazor Hybrid (`Liturg.Mobile`)** com banco local **SQLite** e catálogo embutido para modo offline.
* **Isolamento entre Backend e Frontend:** Backend e Frontend residem na **mesma solution**, porém em **projetos estritamente separados**, comunicando-se exclusivamente via **requisições HTTP** (APIs REST/Minimal APIs). Projetos de UI **nunca** referenciam projetos de `Infrastructure`, `EF Core` ou `SQL Server`.

### Estrutura Obrigatória de Pastas

```text
Liturg/
├── Liturg.slnx
├── agents.md
├── docs/
│   └── adr/                                      # Architecture Decision Records (obrigatório)
├── src/
│   ├── BuildingBlocks/
│   │   └── Liturg.SharedKernel/                  # Result<T>, Error, abstrações e constantes litúrgicas
│   ├── Modules/
│   │   ├── Liturgy/
│   │   │   ├── Liturg.Modules.Liturgy.Domain/
│   │   │   ├── Liturg.Modules.Liturgy.Application/
│   │   │   ├── Liturg.Modules.Liturgy.Infrastructure/
│   │   │   └── Liturg.Modules.Liturgy.Api/
│   │   ├── Rosary/
│   │   │   ├── Liturg.Modules.Rosary.Domain/
│   │   │   ├── Liturg.Modules.Rosary.Application/
│   │   │   ├── Liturg.Modules.Rosary.Infrastructure/
│   │   │   └── Liturg.Modules.Rosary.Api/
│   │   └── Prayers/
│   │       ├── Liturg.Modules.Prayers.Domain/
│   │       ├── Liturg.Modules.Prayers.Application/
│   │       ├── Liturg.Modules.Prayers.Infrastructure/
│   │       └── Liturg.Modules.Prayers.Api/
│   ├── Host/
│   │   └── Liturg.ApiHost/                       # Host ASP.NET Core, OpenAPI + Scalar, Rate Limit, SQL Server
│   └── Client/
│       ├── Liturg.UI.Razor/                      # Componentes Razor, tokens Pergaminho/Vigília, estados
│       ├── Liturg.Client.Shared/                 # Páginas, HTTP, mapeamento e fallback Domain (Web + Mobile)
│       ├── Liturg.Client.Device/                 # Persistência SQLite (Mobile; não referenciado pelo WASM)
│       ├── Liturg.Web/                           # Host Blazor Web/PWA (casca, manifesto, service worker)
│       ├── Liturg.Web.Client/                    # Cliente WASM (localStorage, interop JS)
│       └── Liturg.Mobile/                        # .NET MAUI Blazor Hybrid (SQLite, háptica, compartilhar nativo)
└── tests/
    ├── Unit/                                     # Testes unitários (xUnit) — Domain, Application, SharedKernel
    ├── Integration/                              # Testes de integração — Repositories (SQL Server) e Endpoints
    └── Ui/                                       # Testes de componentes Blazor (bUnit)
```

## 3. Regras Inegociáveis de Engenharia

### 3.1. Padrão `Result<T>`

* **Nunca** utilize exceções para controlar fluxos esperados de domínio, validação ou falhas previsíveis de integração externa (ex.: liturgia não encontrada, timeout da API pública `liturgia.up.railway.app/v2/`, parâmetro inválido, conflito de sincronização).
* Toda operação de `Application` e contratos de falha previsível devem retornar `Result` ou `Result<T>` (definidos em `Liturg.SharedKernel`), contendo `IsSuccess`, `IsFailure`, `Value` e `Error` (`Code`, `Message`, `ErrorType`).
* Na camada `Api`, traduza `Result<T>` de forma padronizada para códigos HTTP semânticos (`200`, `400`, `404`, `422`, `429`) utilizando `ProblemDetails` no formato JSON padrão.

### 3.2. Padrão `Repository`

* Cada módulo define suas interfaces de repositório na camada **`Domain`** (ex.: `ILiturgyRepository`, `IPrayerRepository`, `IRosaryRepository`), orientadas ao agregado e às consultas reais do domínio.
* **Proibido** expor `IQueryable<T>` fora da camada `Infrastructure`.
* As implementações concretas ficam em `Infrastructure` usando **EF Core + SQL Server** (com isolamento por schema no banco, ex.: `liturgy`, `rosary`, `prayers`).
* No cliente offline (`Liturg.Mobile` / `Liturg.Web`), abstrações equivalentes de acesso local (SQLite / cache / catálogo embutido) devem isolar a UI da origem dos dados e gerenciar o acionamento do modo offline.

### 3.3. Isolamento de Módulos

* O projeto inicia com os três módulos de domínio (`Liturgy`, `Rosary`, `Prayers`) apoiados pelo `Liturg.SharedKernel`.
* Um módulo **não** pode acessar diretamente o `DbContext`, entidades internas ou repositórios privados de outro módulo.
* Comunicação entre módulos deve ocorrer apenas via contratos públicos da camada `Application` ou eventos de domínio/integração.

### 3.4. Metodologia TDD (Test-Driven Development)

* **Nenhuma funcionalidade ou correção deve ser implementada sem testes correspondentes.**
* Ciclo obrigatório: **Red (teste falhando) → Green (implementação mínima) → Refactor (limpeza mantendo testes verdes)**.
* **Cobertura esperada:**
  * `tests/Unit`: Regras puras de domínio (ex.: cálculo automático dos mistérios do terço por dia da semana: Gozosos seg/sáb, Dolorosos ter/sex, Gloriosos qua/dom, Luminosos qui; seleção do catálogo offline por dia da semana e tempo litúrgico), `Result<T>` e handlers de `Application`.
  * `tests/Integration`: Repositórios contra SQL Server, políticas de rate limiting e contratos HTTP via `WebApplicationFactory`.
  * `tests/Ui`: Componentes em `Liturg.UI.Razor` via `bUnit` (alternância de temas, escalas de fonte, exibição do selo `Modo offline`, progressão das contas do terço).

### 3.5. Integração Externa, Rate Limiting e Segurança SSL/TLS

* **API Pública Liturgia Diária (`liturgia.up.railway.app/v2/`):**
  * Configurar `HttpClient` tipado com **timeout curto** para que lentidão ou indisponibilidade da API externa não trave a navegação e acione rapidamente o fallback do catálogo local embutido.
  * Tratar respostas inválidas, timeouts e erros HTTP convertendo-os em `Result<T>` e sinalizando na resposta/estado se o conteúdo veio da fonte online (`CNBB • Atualizado`) ou do catálogo local (`Modo offline`).
* **Rate Limiting na API (`Liturg.ApiHost`):**
  * Configurar políticas nativas de `RateLimiter` do ASP.NET Core (.NET 10) protegendo endpoints públicos e autenticados contra abuso, retornando status `429 Too Many Requests` com `ProblemDetails`.
* **Certificados SSL/TLS (Web e .NET MAUI):**
  * **Produção (`Release`):** É **estritamente proibido** desabilitar ou ignorar a validação de certificados SSL/TLS (`ServerCertificateCustomValidationCallback`). Utilize sempre certificados válidos emitidos por autoridade certificadora confiável.
  * **Desenvolvimento (`DEBUG`):** No emulador Android/iOS do `.NET MAUI`, utilize certificado de desenvolvimento confiável (`dotnet dev-certs https --trust`) ou tráfego HTTP local (`10.0.2.2`) isolado estritamente sob diretivas `#if DEBUG`. Nunca deixe bypass de certificado compilável em `Release`.

### 3.6. Documentação da API com OpenAPI e Scalar

* O `Liturg.ApiHost` deve expor a especificação **OpenAPI** nativa do .NET 10 (`Microsoft.AspNetCore.OpenApi`) e utilizar **Scalar** (`Scalar.AspNetCore`) como interface interativa de documentação e testes da API.
* **Não** utilizar Swashbuckle/Swagger UI legado.
* Todo endpoint Minimal API deve declarar explicitamente metadados OpenAPI (`WithName`, `WithSummary`, `WithDescription`, `Produces<T>`, `ProducesProblem`).

## 4. Documentação Viva, ADRs e Padrão de Comentários

### 4.1. Architecture Decision Records (ADRs) — Obrigatório

* Toda decisão arquitetural relevante (ex.: estratégia de fallback offline, sincronização de contas, políticas de rate limit, schema de banco, mudança de contrato entre módulos) deve ser registrada como um ADR em `docs/adr/NNNN-titulo-curto.md`.
* **Formato padrão de ADR:**
  1. **Título e Número** (`ADR-0001: ...`)
  2. **Status** (`Proposto`, `Aceito`, `Substituído por ADR-XXXX`)
  3. **Contexto** (qual problema técnico ou de negócio motivou a decisão)
  4. **Decisão** (o que foi decidido de forma objetiva)
  5. **Consequências** (ganhos, trade-offs e impactos no código/testes)
* Antes de alterar uma decisão existente, leia os ADRs vigentes em `docs/adr/` e crie um novo ADR superseding o anterior quando aplicável.

### 4.2. Uso Obrigatório de XML Docs (`<summary>`) e Comentários no Código

* **Todas** as classes públicas, interfaces, records, enums, propriedades de contrato/DTO e métodos públicos de `Domain`, `Application`, `SharedKernel`, `Api` e componentes reutilizáveis de `Liturg.UI.Razor` **devem** possuir documentação XML com a tag `<summary>` clara e objetiva em Português do Brasil.
* Utilize `<param>`, `<returns>` e `<remarks>` sempre que a assinatura ou regra de negócio exigir contexto adicional.
* **Comentários inline (`//`):** Use comentários dentro de métodos **apenas quando necessário** para explicar o *"porquê"* de uma regra litúrgica, cálculo de calendário, política de fallback offline ou decisão de segurança — nunca para repetir o que o código já diz literalmente.

```csharp
/// <summary>
/// Obtém os mistérios do Santo Terço correspondentes ao dia da semana informado.
/// </summary>
/// <param name="date">Data de referência para determinação do ciclo semanal.</param>
/// <returns>Um <see cref="Result{T}"/> contendo o conjunto de mistérios do dia.</returns>
public Result<MysterySet> GetByDate(DateOnly date)
{
    // Quinta-feira é reservada aos Mistérios Luminosos conforme tradição instituída por São João Paulo II.
    return date.DayOfWeek switch
    {
        DayOfWeek.Monday or DayOfWeek.Saturday => Result.Success(MysterySet.Joyful),
        DayOfWeek.Tuesday or DayOfWeek.Friday => Result.Success(MysterySet.Sorrowful),
        DayOfWeek.Wednesday or DayOfWeek.Sunday => Result.Success(MysterySet.Glorious),
        DayOfWeek.Thursday => Result.Success(MysterySet.Luminous),
        _ => Result.Failure<MysterySet>(RosaryErrors.InvalidDate)
    };
}
```

## 5. Identidade Visual e Diretrizes de UI (Blazor & MAUI)

Ao construir ou alterar interfaces em `Liturg.UI.Razor`, `Liturg.Web` e `Liturg.Mobile`, respeite rigorosamente o sistema visual do produto:

* **Modos de Tema:**
  * **Pergaminho (Claro):** Fundo `#FAF6EE`, superfícies `#FDFBF6` / `#F5EFE3` / `#EBE2D0`, texto principal `#1F1A17`, secundário `#5D534A`, bordas `#E6DEC9` (1px).
  * **Vigília (Escuro):** Fundo `#14110F`, superfícies `#191512` / `#1E1916` / `#2B241F`, texto principal `#F4ECE0`, secundário `#C4B8A8`, bordas `#332B24` (1px).
  * **Sistema:** Segue automaticamente a preferência do sistema operacional.
  * **Proibido:** Usar branco puro (`#FFFFFF`), preto puro (`#000000`) ou cores legadas de template (`#6200EE`, `#03DAC5`) como superfícies.
* **Cores de Acento:**
  * Primária (ações, seleções, capitular): Bordô `#7A1C2E` (Pergaminho) / Rosa-vela `#E5A1AD` (Vigília). Fundo do ícone da marca: `#5A1422`.
  * Secundária (kickers, divisores, progresso, ornamentos): Ouro `#966F24` (Pergaminho) / Ouro-vela `#E1BC6B` (Vigília).
  * Terciária (terços devocionais): Verde `#2B5B44` (Pergaminho) / Verde-vela `#91C9AC` (Vigília).
  * Cores do Tempo Litúrgico (apenas no ponto de 10px do selo): Verde `#2A6647`, Roxo `#5D347A`, Branco/Ouro `#C59B38`, Vermelho `#9F1D2C`, Rosa `#B55D77`.
* **Tipografia:**
  * **Cormorant Garamond:** Títulos editoriais (`display*`, `headline*`, `titleLarge`) e letra capitular da Escritura (1,9× o corpo, cor primária).
  * **Plus Jakarta Sans:** Corpo de leitura, títulos médios/pequenos, rótulos, chips e navegação.
  * **Escala de Leitura Ajustável pelo Usuário:** `0.92`, `1.0`, `1.15`, `1.3`.
* **Forma, Ornamentos e Navegação:**
  * Cantos arredondados generosos (`18px` a `32px`), elevação quase plana com bordas de `1px` em vez de sombras pesadas.
  * Largura máxima de leitura: `720px` (`680px` no player do terço e detalhe de oração).
  * Navegação inferior abaixo de `600px`; trilho lateral a partir de `600px`.
  * **Badges de status no topo da liturgia:** Pílula escura translúcida com texto ouro `#F3E2BC` indicando `"CNBB • Atualizado"` quando online ou `"Modo offline"` quando usando o catálogo local embutido.
  * **Únicos ornamentos permitidos:** Logo do LITURG (cruz latina reta em ouro cercada por contas de terço sobre `#5A1422`), divisor sagrado (linha fina ouro com cruz latina central) e arco de contas do terço.

## 6. Checklist Antes de Concluir Qualquer Tarefa

Antes de finalizar uma entrega, verifique:

1. [ ] Os testes unitários, de integração e de UI (`dotnet test`) estão passando?
2. [ ] O fluxo segue TDD e utiliza `Result<T>` para falhas de domínio, validação e integrações externas?
3. [ ] Existe separação estrita entre Backend e Frontend (comunicação apenas via HTTP)?
4. [ ] O fallback automático para o catálogo local embutido e o selo `Modo offline` estão preservados?
5. [ ] Todas as classes, interfaces, métodos públicos e DTOs possuem `<summary>` em Português?
6. [ ] Novos endpoints possuem metadados OpenAPI compatíveis com **Scalar** e respeitam o Rate Limiting?
7. [ ] Nenhuma validação de certificado SSL foi desabilitada fora de `#if DEBUG`?
8. [ ] Alguma decisão arquitetural relevante foi documentada em `docs/adr/`?
9. [ ] A UI respeita os tokens **Pergaminho** e **Vigília**, tipografia e funcionamento offline?