# ADR-0037: Pipeline de ingestão CLI, contrato canônico de corpus e avaliação de retrieval

## Status

Aceito

## Contexto

As decisões [ADR-0032](0032-rag-fidelidade-doutrinaria-biblia-catecismo.md) e [ADR-0033](0033-armazenamento-vetorial-busca-hibrida-sqlserver.md) definiram o uso de RAG com *grounding* estrito sobre a Bíblia Católica Apostólica Romana (73 livros, incluindo deuterocanônicos) e o Catecismo da Igreja Católica (`CIC §§ 1–2865`), persistidos no SQL Server 2025 com `VECTOR(1536)` e busca híbrida em duas camadas.

Na execução da Fase 2 (ingestão e avaliação da base de conhecimento), surgem três preocupações operacionais e jurídicas:

1. **Isolamento operacional do `Liturg.ApiHost`:** a ingestão em lote de ~10–12 mil chunks envolve leitura de arquivos locais, geração de embeddings em lote e reindexação periódica. Embutir esse processo em endpoints HTTP do host de produção aumentaria a superfície de ataque e concorreria por memória/conexões com o tráfego dos usuários.
2. **Licenciamento e controle de versão:** textos integrais de traduções bíblicas oficiais e do Catecismo frequentemente possuem direitos autorais controlados por editoras ou conferências episcopais. Versionar esses textos no repositório Git sem licença de redistribuição pública exporia o projeto a riscos jurídicos.
3. **Calibragem empírica do modo *fail-closed*:** antes de habilitar a geração de texto na Fase 3, é necessário medir objetivamente `Recall@K`, `MRR`, precisão de lookup exato por referência canônica e taxa de abstenção em perguntas fora de escopo.

## Decisão

1. **Ferramenta CLI dedicada (`tools/Liturg.KnowledgeIngestor`):**
   - Criar um projeto console `.NET 10` em `tools/Liturg.KnowledgeIngestor`, adicionado à `Liturg.slnx`, que reutiliza diretamente os casos de uso de `Liturg.Modules.Assistant.Application` e os serviços de `Liturg.Modules.Assistant.Infrastructure`.
   - Expor três subcomandos operacionais: `validate` (validação estrutural offline do corpus), `ingest` (ingestão idempotente em lotes com suporte a `--dry-run` e `--prune`) e `eval` (execução do *Retrieval Eval* contra o SQL Server).
2. **Contrato JSON canônico e exclusão de textos protegidos do Git:**
   - Definir contratos JSON estruturados (`BibleCorpusDocument` e `CatechismCorpusDocument`) com metadados de versão (`CorpusVersion`), nome da tradução (`TranslationName`) e referência de licença (`LicenseReference`).
   - Manter fora do Git os arquivos oficiais licenciados, versionando no repositório apenas a documentação de curadoria (`docs/assistant/corpus-curation.md`) e fixtures sintéticas/de amostra para testes automatizados.
3. **Adaptador de embeddings agnóstico compatível com `/v1/embeddings`:**
   - Implementar `OpenAiCompatibleEmbeddingGenerator` sobre `IEmbeddingGenerator<string, Embedding<float>>` (`Microsoft.Extensions.AI`) via `HttpClient` tipado com TLS padrão, configurável por variáveis de ambiente (`Assistant:Ai:*`), permitindo operar com OpenAI, Azure OpenAI, Gemini compatível ou Ollama local sem acoplar o domínio a um fornecedor único.
4. **Conjunto versionado de avaliação (*Retrieval Eval*):**
   - Manter em `docs/assistant/retrieval-eval-dataset.json` um conjunto com 55 perguntas cobrindo citações explícitas do CIC, citações bíblicas (incluindo deuterocanônicos), temas doutrinários abertos e perguntas fora de escopo para calibrar `MinimumSimilarityThreshold` e `DefaultTopK`.

## Consequências

- **Segurança e estabilidade do host:** o `Liturg.ApiHost` permanece leve e sem superfícies administrativas de ingestão pesada; a ingestão roda de forma controlada via CLI ou job administrativo.
- **Conformidade legal:** o repositório permanece limpo de textos sob copyright, enquanto a validação do cânon de 73 livros e da numeração do CIC (`§§ 1–2865`) é garantida automaticamente antes da indexação.
- **Idempotência verificável:** cada chunk é identificado por `ChunkKey` determinístico e `ContentHash` (SHA-256), evitando recomputação de embeddings para trechos inalterados e permitindo reindexação segura ao trocar `CorpusVersion` ou `EmbeddingModel`.
- **Qualidade mensurável antes da Fase 3:** a equipe dispõe de métricas reproduzíveis (`Recall@K`, `MRR`, precisão exata e taxa de abstenção) para ajustar o limiar de similaridade antes de conectar o LLM gerador.
