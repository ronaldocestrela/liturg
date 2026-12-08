# ADR-0033: Armazenamento vetorial nativo e busca híbrida no SQL Server 2025

## Status

Aceito

## Contexto

A [ADR-0032](0032-rag-fidelidade-doutrinaria-biblia-catecismo.md) definiu o uso de RAG com *grounding* estrito sobre a Bíblia Católica Apostólica Romana e o Catecismo da Igreja Católica (CIC), tornando a precisão da recuperação (*retrieval*) crítica para evitar abstenções indevidas no modo *fail-closed*.

O corpus inicial é relativamente compacto e quase estático (~2.865 parágrafos do CIC e ~6.500–9.000 janelas de versículos da Bíblia, totalizando cerca de 10–12 mil chunks). Introduzir um banco vetorial dedicado (como Qdrant, pgvector ou Pinecone) adicionaria um segundo motor de persistência à infraestrutura, elevando complexidade operacional, custos de hospedagem, backup e sincronização transacional sem ganho proporcional para esse volume.

Por outro lado, a infraestrutura atual do LITURG (`docker-compose.yml`, `docker-compose.prod.yml` e `SqlServerFixture`) utiliza SQL Server 2022, que não possui suporte nativo ao tipo `VECTOR` nem a funções de distância vetorial em T-SQL. Além disso, depender exclusivamente de busca vetorial degrada consultas por referências explícitas (ex.: *"CIC 1324"* ou *"Jo 6,51-58"*), enquanto o uso de Full-Text Search em containers Linux de SQL Server exige pacotes extras fora da imagem padrão.

## Decisão

1. **Unificação no SQL Server 2025 com tipo vetorial nativo:**
   - Manter o SQL Server como único banco de dados do monólito modular, persistindo o acervo no schema dedicado `assistant` (entidade `KnowledgeChunk` via EF Core 10).
   - Atualizar a infraestrutura de desenvolvimento, produção e testes de integração (`docker-compose.yml`, `docker-compose.prod.yml` e `SqlServerFixture`) para **SQL Server 2025**, habilitando o tipo nativo `VECTOR(N)` e o cálculo de similaridade via `VECTOR_DISTANCE('cosine', ...)` diretamente no banco.
   - Evitar a introdução de um banco vetorial externo na v1.
2. **Padronização de dimensão, versionamento e idempotência:**
   - Adotar `VECTOR(1536)` como dimensão padrão da coluna de embeddings (compatível com os principais modelos de embeddings modernos, diretamente ou via redução dimensional *Matryoshka*), preservando a agnóstica de provedor da ADR-0032.
   - Cada `KnowledgeChunk` persistirá `CorpusVersion`, `EmbeddingModel` e `ContentHash` (SHA-256 do conteúdo normalizado), garantindo pipeline de ingestão idempotente (evitando reprocessamento desnecessário) e impedindo que vetores gerados por modelos diferentes sejam comparados no mesmo espaço vetorial.
3. **Estratégia de chunking estruturado e metadados canônicos:**
   - **Catecismo da Igreja Católica (CIC):** cada parágrafo numerado (`CIC § 1` a `§ 2865`) será armazenado como um chunk individual, preservando metadados estruturados (`SourceType = "CIC"`, `ParagraphNumber`, hierarquia *Parte / Seção / Capítulo / Artigo* e `CanonicalReference`, ex.: `CIC, n. 1324`).
   - **Bíblia Católica Apostólica Romana:** agrupamento em janelas contíguas de 4 a 8 versículos dentro do mesmo capítulo, com *overlap* de 1 a 2 versículos, **nunca quebrando versículos ao meio**, preservando metadados estruturados (`SourceType = "Biblia"`, `Testament`, `BookName`, `BookAbbreviation`, `Chapter`, `VerseStart`, `VerseEnd` e `CanonicalReference`, ex.: `Jo 6,51-58`).
4. **Busca híbrida em duas camadas e limiar de relevância:**
   - **Camada 1 — Lookup exato por referência canônica:** um parser de referências bíblicas e do CIC identificará citações explícitas na pergunta do usuário (ex.: *"CIC 1416"*, *"Mateus 16,18"*, *"Jo 6,51-58"*) e consultará diretamente os metadados indexados no SQL Server com prioridade máxima.
   - **Camada 2 — Busca semântica vetorial:** consulta Top-K por distância de cosseno (`VECTOR_DISTANCE`) no SQL Server para perguntas temáticas e abertas.
   - **Fusão e limiar (*threshold*):** os resultados das duas camadas serão mesclados de forma determinística (referências exatas priorizadas + ranking vetorial sem duplicatas), descartando chunks vetoriais abaixo de um **limiar mínimo de similaridade configurável** para sustentar o comportamento *fail-closed* da ADR-0032.
   - **Full-Text Search:** não será adotado na v1 para manter portabilidade com a imagem padrão Linux do SQL Server em container, permanecendo como evolução futura caso a avaliação de retrieval demonstre necessidade.

## Consequências

- **Simplicidade operacional:** toda persistência relacional, metadados canônicos e vetores convivem no mesmo SQL Server e no mesmo fluxo de migrations EF Core, sem adicionar um segundo banco de dados.
- **Precisão em referências diretas e perguntas temáticas:** o lookup estruturado garante retorno exato quando o usuário cita um parágrafo ou versículo específico, enquanto a busca vetorial cobre consultas conceituais e pastorais.
- **Migração de infraestrutura necessária:** será preciso atualizar as imagens do SQL Server para a versão 2025 nos ambientes de desenvolvimento, CI/Testcontainers e produção antes da aplicação das migrations do schema `assistant`.
- **Troca de modelo de embedding exige reindexação:** embora o provedor seja agnóstico (ADR-0032), alterar o `EmbeddingModel` ou a dimensão configurada exige reexecutar o pipeline idempotente de ingestão para regenerar os vetores do corpus.
- **Validação empírica obrigatória:** o limiar mínimo de similaridade e o tamanho do *Top-K* deverão ser calibrados por meio do conjunto de avaliação (*Retrieval Eval* com 50+ perguntas da Fase 2) antes da liberação em produção.
