# Roteiro inicial de implementação — LITURG

Este documento ordena a **implementação inicial** do LITURG a partir de duas fontes:

- `agents.md` — arquitetura, regras de engenharia e identidade visual obrigatórias.
- `first_version/` — protótipo Android (Jetpack Compose) que já exercita o produto: liturgia diária com fallback, três terços guiados e catálogo de orações.

A implementação inicial entrega o mesmo uso básico do protótipo — ler a liturgia, rezar o terço e consultar orações, online e offline, na Web/PWA e no mobile — sobre a solution .NET descrita em `agents.md`. Conta e sincronização entram no fim deste roteiro, porque a leitura não depende de login.

`first_version/` permanece como referência de comportamento e de conteúdo. Não é portada como projeto Kotlin, nem entra na solution `Liturg.slnx`.

## O que o protótipo já faz

| Capacidade | Onde está | O que preservar |
| --- | --- | --- |
| Liturgia do dia, ontem e amanhã | `LiturgyRepository`, `LiturgyScreen` | Consulta `GET https://liturgia.up.railway.app/v2/?dia&mes&ano` com timeout de 6s. Se a rede falhar ou a 1ª leitura e o Evangelho vierem vazios, usa o catálogo local e marca a origem. |
| Catálogo offline | `FallbackLiturgyCatalog` | Um texto por dia da semana. O tempo litúrgico é aproximado por mês e dia (Advento, Natal, Quaresma, Pascal, Comum) e define o título e a cor. Domingo traz 2ª leitura; os demais dias, não. |
| Selo de origem e cor | `SacredComponents`, `DailyLiturgy.isLiveSource` | “CNBB • Atualizado” quando a fonte é ao vivo; “Modo offline” no catálogo. Ponto de 10px só para a cor litúrgica. |
| Abas da liturgia | `LiturgyTab` | 1ª Leitura, Salmo, 2ª Leitura (só quando existir), Evangelho, Orações da Missa. Meditação acompanha o catálogo local. |
| Terços | `RosaryCatalog`, hub e player | Santo Terço (mistérios do dia), Terço da Misericórdia e Terço de São José. Passo a passo, arco de contas, retomada do progresso e tela de conclusão. |
| Mistérios do dia | `RosaryCatalog.todayMysterySet` | Gozosos seg/sáb, Dolorosos ter/sex, Gloriosos qua/dom, Luminosos qui. |
| Orações | `PrayersCatalog` | 16 orações em cinco categorias, busca, detalhe e título latino opcional. |
| Preferências locais | `UserPreferencesRepository` | Tema Sistema / Pergaminho / Vigília, escala 0,92 / 1,0 / 1,15 / 1,3, háptica e progresso do terço. |
| Navegação | `OremusApp` | Três destinos: Liturgia, Terços, Orações. Barra inferior abaixo de 600px; trilho lateral a partir daí. |
| Compartilhar | telas de liturgia e oração | Texto puro encerrado com a assinatura do app. |
| Identidade | `IDENTIDADE_VISUAL.md`, fontes e heróis | Pergaminho, Vigília, Cormorant Garamond, Plus Jakarta Sans, logo, três imagens de capa. |

O protótipo **não** tem conta, banco, testes de regra de negócio, PWA nem backend. A chave Gemini do template do AI Studio não é usada pelo app e não entra no LITURG.

A marca visível no protótipo é **Oremus**. Em `agents.md` o produto se chama **LITURG**. A wordmark e a assinatura de compartilhamento ficam em aberto até o ADR da Fase 0.

## Como executar

Cada subfase segue o ciclo do `agents.md`: teste falhando, implementação mínima, refatoração com a suíte verde. Falha previsível de domínio ou de integração volta como `Result` / `Result<T>`, nunca como exceção de controle de fluxo. UI não referencia Infrastructure, EF Core nem SQL Server. Decisão de arquitetura nova vira ADR em `docs/adr/` antes de se espalhar pelo código.

Contratos públicos, DTOs e componentes reutilizáveis levam `<summary>` em português do Brasil.

## Mapa

| Fase | Nome | Depende de | Resultado visível |
| --- | --- | --- | --- |
| 0 | Fundação | — | Solution compilando, testes vazios verdes, ADRs de base |
| 1 | SharedKernel | 0 | `Result<T>`, relógio e regras litúrgicas puras testadas |
| 2 | Módulo Liturgy | 1 | API da liturgia do dia com fonte ao vivo e fallback |
| 3 | Módulo Rosary | 1 | API do roteiro dos três terços e dos mistérios do dia |
| 4 | Módulo Prayers | 1 | API do catálogo, filtro e busca |
| 5 | ApiHost | 2, 3, 4 | Host único com OpenAPI, Scalar, rate limit e SQL Server |
| 6 | UI Razor | 1 | Biblioteca visual Pergaminho / Vigília, sem dados de rede |
| 7 | Web / PWA | 5, 6 | Leitura, terço e orações no navegador, com modo offline |
| 8 | Mobile | 6, 7 | O mesmo fluxo em MAUI, com SQLite e háptica |
| 9 | Conta e sincronização | 5, 7, 8 | Favoritos, progresso e preferências entre dispositivos |

As fases 2, 3 e 4 podem avançar em paralelo depois da Fase 1. A Fase 6 pode começar junto com elas. Web e mobile só fecham quando o host e a UI compartilhada existirem.

---

## Fase 0 — Fundação da solution

Objetivo: o repositório passa a ter a árvore obrigatória de `agents.md`, com referências válidas e nenhum atalho entre UI e persistência.

### 0.1 Solution e projetos

- Criar `Liturg.slnx` com `src/BuildingBlocks`, `src/Modules/{Liturgy,Rosary,Prayers}`, `src/Host/Liturg.ApiHost` e `src/Client/{Liturg.UI.Razor,Liturg.Web,Liturg.Mobile}`.
- Cada módulo nasce com Domain, Application, Infrastructure e Api.
- Projetos de teste em `tests/Unit`, `tests/Integration` e `tests/Ui`, em xUnit. UI usa bUnit.
- `Directory.Build.props` único: nullable habilitado, documentação XML gerada nos projetos de contrato, avisos tratados como erro nos projetos de produção.

### 0.2 Fronteiras de referência

- Domain não referencia Application, Infrastructure nem Api.
- Application referencia Domain e SharedKernel.
- Infrastructure referencia Application e Domain.
- Api referencia Application. Não referencia Infrastructure de outro módulo.
- `Liturg.UI.Razor`, `Liturg.Web` e `Liturg.Mobile` não referenciam Infrastructure, EF Core nem SQL Server.
- O host é o único projeto que compõe os três módulos.

### 0.3 ADRs de base

Registrar, no formato de `agents.md`, antes de escrever regra de negócio:

1. Nome público do produto e assinatura de compartilhamento (LITURG no guia; Oremus no protótipo).
2. Monólito modular com três módulos e schemas `liturgy`, `rosary` e `prayers`.
3. Liturgia online com timeout curto e fallback para catálogo embutido, com selo de origem.
4. Catálogos de terço, orações e liturgia offline como conteúdo versionado no repositório, não como texto solto em serviços de UI.
5. Web e mobile falam com o backend só por HTTP. O catálogo offline mora no cliente para o caso sem rede.

### 0.4 Pronto quando

`dotnet build` e `dotnet test` passam. Um teste de arquitetura (ou revisão explícita no ADR) impede projeto de UI de referenciar Infrastructure.

---

## Fase 1 — SharedKernel

Objetivo: tipos e regras puras que os três módulos vão reutilizar, cobertos por teste unitário.

### 1.1 Resultado de operação

- `Result`, `Result<T>`, `Error` (`Code`, `Message`, `ErrorType`) e os tipos de erro usados pelo guia: validação, não encontrado, conflito, falha externa, limite de taxa.
- Mapear `ErrorType` para HTTP sem expor esse mapa fora da camada Api (`400`, `404`, `422`, `429`, e `200` no sucesso). Timeout e corpo inválido da API pública são falha externa, não exceção que sobe até o endpoint.

### 1.2 Tempo e calendário

- Abstração de relógio (`IClock`) para fixar “hoje” nos testes.
- `DateOnly` como data litúrgica. Rótulos de data em pt-BR (“1 de dezembro de 2026”, nome do dia da semana).
- Normalização da cor litúrgica a partir do texto cru da API, na mesma ordem do protótipo: roxo/violeta, branco/dourado, vermelho, rosa; o restante cai em verde.

### 1.3 Regras já fechadas no protótipo

Ficam no SharedKernel somente o que mais de um módulo precisa. O cálculo dos mistérios do dia permanece no módulo Rosary (Fase 3), porque é regra daquele domínio. O que entra aqui:

- Escalas de leitura permitidas: `0.92`, `1.0`, `1.15`, `1.3`.
- Nomes estáveis das cores do tempo: Verde, Roxo, Branco, Vermelho, Rosa, com o hex do ponto de 10px definido em `agents.md`.

### 1.4 Pronto quando

Testes unitários cobrem sucesso e falha de `Result<T>`, o mapa de cor (incluindo texto vazio e “dourado”) e a rejeição de escala fora da lista.

---

## Fase 2 — Módulo Liturgy

Objetivo: dado um dia, devolver a celebração, a cor, as leituras, o salmo, o Evangelho e as orações da Missa, dizendo se a origem foi a API CNBB ou o catálogo local.

### 2.1 Domínio

- Agregado de leitura do dia, alinhado a `DailyLiturgy`: chave `yyyy-MM-dd`, data formatada, rótulo do dia, título da celebração, cor, 1ª leitura, salmo (referência, refrão, texto), 2ª leitura opcional, Evangelho, orações (antífona de entrada, coleta, oferendas, antífona e oração depois da comunhão), meditação e origem (`AoVivo` ou `CatalogoOffline`).
- Interface `ILiturgyRepository` no Domain, orientada a “obter por data”. Sem `IQueryable`.
- Tempo litúrgico aproximado do protótipo, com a tabela atual de `detectLiturgicalSeason`, extraída para função pura e testada nas bordas (29 de novembro, 24 e 25 de dezembro, 12 de janeiro, 10 e 11 de abril, 24 e 25 de maio, um dia de Tempo Comum). Registrar no ADR que esta aproximação **não** é o calendário oficial da CNBB; ela só rotula o fallback.

### 2.2 Catálogo embutido

- Converter os sete modelos de `FallbackLiturgyCatalog` (um por dia da semana) para conteúdo versionado, consumido pelo domínio.
- Domingo inclui 2ª leitura. Nos outros dias a 2ª leitura é ausente, não uma string vazia.
- `isLiveSource` do catálogo é sempre offline. A meditação vem só do catálogo, como no protótipo, até existir meditação na API.

### 2.3 Aplicação

- Caso de uso “obter liturgia da data”.
- Ordem, igual ao repositório Kotlin: cache da data; se não houver ou se o cliente pedir atualização, chamar a fonte ao vivo; se a 1ª leitura ou o Evangelho vierem em branco, ou se a chamada falhar, devolver o catálogo e não tratar isso como erro HTTP.
- Completar campos vazios da resposta ao vivo com o equivalente do catálogo (título, referências, salmo, antífonas e orações), como `LiturgyRepository` já faz.
- Timeout curto do `HttpClient` (o protótipo usa 6 segundos em conexão e leitura). Lentidão vira fallback, não tela travada.

### 2.4 Infraestrutura

- Cliente HTTP tipado para `https://liturgia.up.railway.app/v2/`, com `dia`, `mes` e `ano`.
- Mapeamento do JSON real (`liturgia`, `cor`, `oracoes`, `leituras`, `antifonas`) para o modelo de domínio.
- Cache em memória por data nesta fase. A tabela SQL do cache entra na Fase 5 se o ADR de persistência confirmar que o servidor guarda liturgia já obtida.
- Repositório do catálogo lê o conteúdo embutido. A UI nunca escolhe a fonte; quem decide é o caso de uso.

### 2.5 API do módulo

- `GET` da liturgia por data, com opção de forçar atualização.
- Metadados OpenAPI (`WithName`, `WithSummary`, `WithDescription`, `Produces`, `ProducesProblem`).
- Sucesso `200` com um campo de origem para o cliente pintar “CNBB • Atualizado” ou “Modo offline”.
- Data impossível ou parâmetro inválido vira `ProblemDetails`, não corpo ambíguo.

### 2.6 Testes

- Unidade: tempo litúrgico aproximado, cor, escolha da aba quando não há 2ª leitura, montagem do fallback por dia da semana.
- Unidade de aplicação: API saudável, corpo incompleto, timeout e exceção de rede, todos com o relógio fixo.
- Integração: endpoint com fonte externa substituída por um handler falso, mais um caso que devolve o catálogo.

### 2.7 Pronto quando

Para uma data fixa de teste, a suíte prova as duas origens e o cliente consegue distinguir o selo sem inspecionar exceção.

---

## Fase 3 — Módulo Rosary

Objetivo: montar o passo a passo dos três terços e informar os mistérios do dia.

### 3.1 Domínio

- Tipos: Santo Terço, Terço da Misericórdia, Terço de São José, com título, subtítulo e duração estimada do protótipo.
- Conjuntos: Gozosos, Dolorosos, Gloriosos, Luminosos, com os cinco mistérios (título, referência, fruto, meditação) já escritos em `RosaryCatalog`.
- Passo: índice, seção, título, texto, espécie da conta, número da dezena, índice da Ave na dezena e mistério opcional.
- Regra do dia, testada para os sete dias da semana: Gozosos na segunda e no sábado, Dolorosos na terça e na sexta, Gloriosos na quarta e no domingo, Luminosos na quinta.
- `IRosaryRepository` (ou porta equivalente de catálogo) no Domain. Sem `IQueryable`.

### 3.2 Roteiros

Portar `buildSteps` com o mesmo miolo de orações (sinal da cruz, oferecimento, Creio, Pai-Nosso, Ave-Maria, Glória, jaculatória de Fátima, Salve Rainha, fórmulas da Misericórdia e de São José).

Testes de caracterização, gerados a partir do comportamento atual, devem travar:

- a ordem das espécies de conta do Santo Terço (cruz, introdução, anúncio, Pai-Nosso, dez Ave-Marias, Glória, encerramento);
- cinco dezenas;
- o mistério anunciado em cada dezena conforme o conjunto pedido;
- roteiros próprios da Misericórdia e de São José, sem mistérios marianos.

### 3.3 Progresso

- Modelo de progresso: tipo do terço, conjunto de mistérios e índice do passo.
- Nesta fase o progresso é contrato de domínio e estado de cliente. Persistência local fica nas fases 7 e 8. Sincronização entre dispositivos fica na Fase 9.
- Avançar no último passo conclui e zera o progresso. Recuar da conclusão volta ao último passo. Índice fora do roteiro é rejeitado com `Result`.

### 3.4 API do módulo

- Mistérios do dia para uma data.
- Roteiro de um tipo, com conjunto explícito ou o conjunto do dia.
- OpenAPI e `ProblemDetails` no mesmo padrão da liturgia.

### 3.5 Pronto quando

Os testes do ciclo semanal e da contagem de passos passam sem depender de relógio real, e o endpoint devolve o roteiro do Santo Terço de uma quinta-feira como Luminosos.

---

## Fase 4 — Módulo Prayers

Objetivo: expor o catálogo tradicional já reunido no protótipo.

### 4.1 Domínio

- Categorias: Essenciais, Marianas, Eucarísticas, Manhã e Noite, Santos.
- Oração: id estável, título, subtítulo, categoria, título latino opcional e texto.
- Portar as 16 orações de `PrayersCatalog`, mantendo os ids (`pai_nosso`, `ave_maria`, `creio`, `salve_rainha`, `angelus`, `vinde_espirito_santo`, `alma_de_cristo`, `comunhao_espiritual`, `sao_miguel`, `consagracao_nossa_senhora`, `oferecimento_manha`, `oracao_noite`, `anjo_da_guarda`, `ato_contricao`, `sao_francisco`, `sao_jose_oracao`).
- Oração desconhecida devolve falha de não encontrado.

### 4.2 Consulta

- Listar todas, filtrar por categoria e buscar em título, subtítulo e texto, sem diferenciar maiúsculas, como `PrayersUiState`.
- A busca vazia com categoria nula devolve o catálogo inteiro.

### 4.3 API do módulo

- Lista com filtro e termo opcionais.
- Detalhe por id.
- OpenAPI e `ProblemDetails`.

### 4.4 Pronto quando

Um teste de lista confere as cinco categorias e os 16 ids, a busca encontra “Salve” e um id inexistente produz `404`.

---

## Fase 5 — Host, documentação e persistência

Objetivo: um processo ASP.NET Core serve os três módulos com o contrato operacional do guia.

### 5.1 Composição

- `Liturg.ApiHost` registra os três módulos, o relógio do sistema e o `HttpClient` da liturgia.
- CORS liberado apenas para a origem do `Liturg.Web` em desenvolvimento e para a origem configurada em produção.
- Health check simples para o cliente saber se deve tentar a rede.

### 5.2 OpenAPI e Scalar

- Especificação nativa do .NET 10 (`Microsoft.AspNetCore.OpenApi`).
- Interface Scalar. Sem Swashbuckle e sem Swagger UI.
- Cada endpoint das fases 2 a 4 já nasce com metadados; esta subfase só publica o documento único.

### 5.3 Rate limiting

- Política nativa do ASP.NET Core para anônimos e, quando a Fase 9 existir, para autenticados.
- Excesso responde `429` com `ProblemDetails`.
- Teste de integração dispara a política com limite reduzido e confere o status.

### 5.4 SQL Server

- EF Core no host, com schema por módulo (`liturgy`, `rosary`, `prayers`).
- A migração inicial pode conter só o que o ADR de persistência tiver aceitado para esta etapa (cache de liturgia obtida da API, se for o caso). Catálogo estático continua embutido; não se duplica oração e mistério no banco só para cumprir a existência do SQL Server.
- Repositórios concretos ficam na Infrastructure de cada módulo. Nenhum módulo abre o `DbContext` de outro.
- Teste de integração sobe o repositório contra SQL Server (instância local ou container) e lê de volta o que gravou.

### 5.5 Pronto quando

Subir o host abre o Scalar, os três módulos respondem pela mesma origem, o teste de `429` passa e a validação de certificado não é desligada em nenhum código de produção.

---

## Fase 6 — Biblioteca visual

Objetivo: `Liturg.UI.Razor` reproduz a identidade de `IDENTIDADE_VISUAL.md` e de `agents.md`, ainda sem chamar a API.

### 6.1 Fundações

- Tokens de cor Pergaminho e Vigília, mais o modo Sistema. Sem `#FFFFFF`, `#000000`, `#6200EE` ou `#03DAC5` como superfície.
- Acentos: bordô / rosa-vela, ouro / ouro-vela, verde / verde-vela, e as cinco cores de selo.
- Cormorant Garamond e Plus Jakarta Sans a partir dos arquivos já presentes em `first_version/app/src/main/res/font/`.
- Raios, largura máxima de leitura (720px; 680px no player e no detalhe) e borda de 1px no lugar de sombra pesada.
- Escala de leitura aplicada ao corpo da Escritura e das orações.

### 6.2 Ativos

- Logo (`ic_oremus_logo.jpg`) e heróis de liturgia, terços e orações, com os véus escuros descritos na identidade.
- O nome escrito na interface espera o ADR da Fase 0. Até lá, componentes recebem o título por parâmetro em vez de gravar “Oremus” no meio do Razor.

### 6.3 Componentes

Portar o comportamento, não a estrutura Compose:

- Divisor sagrado (linha de ouro com cruz latina central).
- Selo “Cor Litúrgica” com ponto de 10px.
- Pílula de origem: “CNBB • Atualizado” e “Modo offline”.
- Cartão de leitura com kicker, título em serifa, capitular na primeira letra da Escritura e corpo em Jakarta.
- Aclamação (“Palavra do Senhor.” / “Graças a Deus.”).
- Chips de filtro, campo de busca, estado vazio.
- Ajustes: quatro escalas e três aparências.
- Arco de contas do terço: conta atual, já rezada e por rezar; cinco marcas de dezena.
- Navegação: três destinos, barra abaixo de 600px e trilho a partir desse breakpoint.

### 6.4 Testes bUnit

- Alternância Pergaminho / Vigília altera os tokens da raiz.
- Cada escala produz o fator esperado.
- O selo offline e o selo ao vivo não aparecem juntos.
- O arco marca a conta atual na posição recebida.

### 6.5 Pronto quando

A biblioteca renderiza liturgia, hub de terços, player e lista de orações com dados fictícios, e os testes de UI acima passam.

---

## Fase 7 — Web e PWA

Objetivo: o uso básico do protótipo no navegador, incluindo falta de rede.

### 7.1 Casca

- `Liturg.Web` hospeda a biblioteca e busca dados só por HTTP no `Liturg.ApiHost`.
- Rotas equivalentes: liturgia, hub de terços, player, lista de orações, detalhe da oração.
- Preferências de tema e escala em armazenamento local do navegador.

### 7.2 Liturgia

- Hoje ao abrir. Ontem, amanhã e retorno para hoje.
- Abas do protótipo; a 2ª leitura some quando a resposta não a trouxer.
- Atualizar força nova consulta. Falha ou lentidão mantém o conteúdo do catálogo e o selo “Modo offline”.
- Compartilhar a seção visível como texto, com a assinatura definida no ADR.

### 7.3 Terços

- Hub com o atalho do mistério de hoje e os três tipos.
- Player: avançar, voltar, reiniciar, barra de progresso e conclusão.
- Progresso guardado no navegador e restaurado ao reabrir, com as mesmas regras da Fase 3.

### 7.4 Orações

- Busca, filtro por categoria, detalhe e compartilhamento do texto.

### 7.5 Offline da PWA

- Service worker entrega a casca e o catálogo embutido sem rede.
- O cliente tenta a API com o mesmo timeout curto; em falha, lê o catálogo local e mostra o selo. O usuário não vê uma tela em branco.
- Manifesto, ícone e nome alinhados ao ADR da Fase 0.

### 7.6 Pronto quando

Com a API no ar, os três fluxos funcionam no navegador. Com a API derrubada ou o dispositivo sem rede, a liturgia do dia ainda abre no modo offline e o terço continua a partir do catálogo embutido.

---

## Fase 8 — Mobile

Objetivo: o mesmo produto em Android e iOS, reutilizando `Liturg.UI.Razor`.

### 8.1 Host híbrido

- `Liturg.Mobile` em .NET MAUI Blazor Hybrid.
- As telas da Fase 7 são as mesmas componentes. O que muda é a borda nativa: arquivo local, háptica e folha de compartilhamento.

### 8.2 Dados no aparelho

- SQLite para preferências, progresso do terço e cache local da liturgia já exibida (com a origem gravada: ao vivo ou catálogo).
- Catálogo embutido no pacote, independente do SQLite, para a primeira abertura sem rede.
- A UI depende de uma porta de leitura (“fonte ao vivo ou catálogo”), não de HTTP espalhado pelos componentes.
- Em falha de rede, se o SQLite tiver a data com origem ao vivo, o selo permanece **CNBB • Atualizado**; sem registro ao vivo, o catálogo embutido e o selo **Modo offline**.

### 8.3 Rede e certificado

- O mesmo cliente da liturgia, com timeout curto e fallback.
- Release valida TLS normalmente. Qualquer bypass de certificado fica em `#if DEBUG` e não compila em Release.
- Emulador em desenvolvimento pode usar HTTP local (`10.0.2.2` no Android) só dentro desse bloco.

### 8.4 Háptica e compartilhar

- Háptica ao avançar a conta, ligada por padrão e desligável nos ajustes, como no protótipo.
- Compartilhar liturgia e oração pela folha nativa do sistema.

### 8.5 Pronto quando

Em um emulador ou aparelho, liturgia, terço e orações completam o fluxo online. Em modo avião, a liturgia abre: com **Modo offline** se a data ainda não foi exibida da fonte ao vivo; com **CNBB • Atualizado** se já estava gravada no cache. O progresso do terço sobrevive a fechar o app, e o binário de Release não contém bypass de certificado.

---

## Fase 9 — Conta e sincronização

Objetivo: cumprir o requisito de conta sem tornar a leitura dependente dela. Esta fase fecha o roteiro inicial; não antecede as fases 7 e 8.

### 9.1 Identidade

- Cadastro e autenticação no `Liturg.ApiHost`.
- Web e mobile enviam só o token nas chamadas de conta. Liturgia, terço e orações públicos continuam anônimos.
- ADR próprio para o provedor de identidade, o formato do token e o que é dado pessoal.

### 9.2 O que sincroniza

- Favoritos de orações.
- Progresso e histórico de terço.
- Preferências de tema e escala.
- Conflito de sincronização volta como `Result` com tipo de conflito, traduzido para `ProblemDetails`, não como exceção genérica.

### 9.3 O que permanece local

- Sem sessão, o app lê liturgia, reza e abre orações.
- O último progresso local é a cópia usada offline e é enviado quando a sessão e a rede voltarem.

### 9.4 Pronto quando

Dois clientes autenticados na mesma conta enxergam o mesmo favorito e o mesmo passo do terço. Um cliente sem login ainda completa a liturgia do dia, online e em modo offline.

---

## Pronto da implementação inicial

O roteiro termina quando todos os itens abaixo são verdadeiros:

1. `dotnet test` passa em unidade, integração e bUnit.
2. Os fluxos novos nasceram de testes, e as falhas previsíveis usam `Result<T>`.
3. Nenhum projeto de UI referencia Infrastructure ou EF Core.
4. Sem rede, a liturgia ainda abre com o selo “Modo offline”.
5. Contratos públicos têm `<summary>` em português.
6. Scalar documenta os endpoints, e o excesso de chamadas recebe `429` com `ProblemDetails`.
7. Release não desliga validação de certificado.
8. ADRs da Fase 0 e os das decisões posteriores estão em `docs/adr/`.
9. Web e mobile usam Pergaminho, Vigília, as duas famílias tipográficas e a navegação no breakpoint de 600px.
10. Conta sincroniza favoritos, progresso e preferências, e a leitura básica funciona sem ela.

## Fora deste roteiro

- Reescrever ou manter o app Android em Kotlin.
- Integrar Gemini ou qualquer geração de texto.
- Calendário litúrgico oficial completo além da aproximação já usada no fallback. A fonte ao vivo continua sendo a API pública.
- Novos módulos de domínio além de Liturgy, Rosary e Prayers.
- Publicação nas lojas e pipeline de produção. O roteiro para quando os dois clientes cumprem o uso básico e a conta descrita aqui.
