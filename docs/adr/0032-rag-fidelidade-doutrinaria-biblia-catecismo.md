# ADR-0032: Adoção de RAG para fidelidade doutrinária à Bíblia Católica e ao Catecismo

## Status

Aceito

## Contexto

O LITURG passará a oferecer um assistente conversacional católico restrito a assinantes pagos, com foco em consultas e estudo fundamentados exclusivamente na **Bíblia Católica Apostólica Romana** e no **Catecismo da Igreja Católica (CIC)**. Nesse domínio, imprecisões textuais, mistura com cânones não católicos (ausência de livros deuterocanônicos) ou citações inventadas comprometem diretamente a confiança e a integridade doutrinária do produto.

Para incorporar esse acervo ao assistente, foram avaliadas três alternativas descartadas:

- **LLM puro (sem grounding):** alta probabilidade de alucinar números de parágrafos do CIC, distorcer versículos ou misturar traduções e interpretações divergentes da doutrina católica.
- **Fine-tuning de modelo:** não garante reprodução literal de textos sagrados nem rastreabilidade auditável por parágrafo/versículo, eleva o custo de correções ou atualizações de tradução (exigindo retreinamento) e acopla o conhecimento a um modelo específico.
- **Long-context (injetar Bíblia e CIC integralmente no prompt):** custo por requisição e latência proibitivos em escala, além de degradação de atenção em contextos extensos (*lost in the middle*).

É necessário adotar uma arquitetura que assegure fidelidade verificável às fontes oficiais, permita atualizar o corpus de forma versionada, preserve independência de fornecedor de IA e respeite o isolamento do monólito modular (ADR-0002) e a comunicação exclusiva via HTTP pelos clientes (ADR-0005).

## Decisão

1. **Adoção de RAG com grounding estrito (fail-closed doutrinário):**
   - O módulo `Liturg.Modules.Assistant` utilizará **Retrieval-Augmented Generation (RAG)** como única estratégia de acesso ao conhecimento doutrinário.
   - O modelo gerador será instruído a fundamentar suas respostas **exclusivamente** nos trechos (`KnowledgeChunk`) recuperados na etapa de busca para a consulta atual.
   - Quando os trechos recuperados não forem suficientes para responder com segurança à pergunta, o assistente deve declarar explicitamente a ausência de base suficiente no acervo recuperado, em vez de inferir ou completar com conhecimento paramétrico não verificado.
2. **Escopo e requisitos arquiteturais do corpus oficial (v1):**
   - O corpus autorizado da versão inicial é fechado em duas fontes: a **Bíblia Católica Apostólica Romana** completa (73 livros, incluindo os deuterocanônicos) e o texto integral do **Catecismo da Igreja Católica** (`CIC §§ 1–2865`).
   - Esta ADR não fixa uma tradução ou editora específica; estabelece como requisito arquitetural que os textos ingeridos provenham de traduções católicas oficiais devidamente licenciadas/verificadas, estruturadas com metadados canônicos e versionadas no pipeline de ingestão.
3. **Citações obrigatórias e verificáveis:**
   - Toda resposta gerada deve referenciar explicitamente as fontes utilizadas no formato canônico (ex.: `CIC, n. 1324`, `Jo 6,51-58`) e retornar metadados estruturados (`SourceCitation`) vinculados exclusivamente aos chunks recuperados na requisição.
   - Citações que não correspondam a um trecho efetivamente recuperado não são consideradas válidas.
4. **Abstração agnóstica de provedor de IA (`Microsoft.Extensions.AI`):**
   - A integração com modelos de linguagem e de embeddings na camada de aplicação e infraestrutura será feita exclusivamente por meio das abstrações `IChatClient` e `IEmbeddingGenerator` do ecossistema `Microsoft.Extensions.AI`.
   - O provedor concreto e os modelos utilizados permanecerão agnósticos nesta decisão, sendo selecionados e configurados externamente via variáveis de ambiente no `Liturg.ApiHost`, permitindo troca de fornecedor ou atualização de modelo sem alteração de regras de domínio.
5. **Limites pastorais, guarda-corpos e fronteiras do monólito:**
   - O assistente posiciona-se estritamente como ferramenta de apoio ao estudo e à consulta da Bíblia e do Catecismo, não substituindo direção espiritual, confissão ou acompanhamento pastoral presencial (o que deve constar tanto nas instruções do sistema quanto em transparência na UI).
   - O pipeline de orquestração deve aplicar guarda-corpos contra *prompt injection* e recusar educadamente solicitações fora do escopo bíblico/catequético.
   - Toda orquestração de IA, prompt, recuperação e credenciais de provedor reside exclusivamente no backend (`Liturg.Modules.Assistant`), preservando `Liturg.UI.Razor` e os clientes Web/MAUI isolados (ADR-0005 e ADR-0013).

## Consequências

- **Auditabilidade e fidelidade:** cada resposta pode ser conferida pelo usuário diretamente contra o trecho exato da Bíblia ou do CIC recuperado, reduzindo drasticamente o risco de alucinação doutrinária.
- **Evolução sem retreinamento:** correções textuais, atualização de tradução licenciada ou futura expansão do corpus (ex.: documentos do Magistério) exigem apenas reindexação versionada do acervo, sem retreinar modelos.
- **Independência de fornecedor:** o uso de `Microsoft.Extensions.AI` evita *vendor lock-in* e facilita testes unitários e de integração determinísticos via dublês de `IChatClient` e `IEmbeddingGenerator`.
- **Dependência direta da qualidade do retrieval:** em modo fail-closed, falhas de recuperação resultam em respostas de abstinência; portanto, a estratégia de chunking, indexação vetorial/híbrida e avaliação de *Top-K* (tratada na **ADR-0033**) torna-se crítica para a experiência do usuário.
- **Complementaridade com próximas ADRs:** o armazenamento vetorial e busca híbrida no SQL Server serão definidos na **ADR-0033**, o controle de acesso de assinantes na **ADR-0034** e o protocolo de streaming HTTP/SSE na **ADR-0035**.
