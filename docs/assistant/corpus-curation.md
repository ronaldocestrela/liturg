# Curadoria, Licenciamento e Ingestão do Corpus (Bíblia Católica + Catecismo)

Este guia documenta os requisitos de licenciamento, o formato JSON canônico esperado pela ferramenta `tools/Liturg.KnowledgeIngestor` e os comandos para validação, ingestão idempotente e avaliação de recuperação (*Retrieval Eval*) do módulo `Liturg.Modules.Assistant`.

---

## 1. Diretrizes de Curadoria e Licenciamento

Conforme a [ADR-0032](../adr/0032-rag-fidelidade-doutrinaria-biblia-catecismo.md) e a [ADR-0037](../adr/0037-pipeline-ingestao-cli-e-contrato-corpus-rag.md):

* **Escopo fechado da v1:**
  1. **Bíblia Católica Apostólica Romana** completa (**73 livros**: 46 do Antigo Testamento, incluindo os 7 deuterocanônicos — Tobias, Judite, 1 e 2 Macabeus, Sabedoria, Eclesiástico e Baruc — e 27 do Novo Testamento).
  2. **Catecismo da Igreja Católica (CIC)** integral (`CIC §§ 1–2865`), preservando a hierarquia oficial (*Parte*, *Seção*, *Capítulo* e *Artigo*).
* **Direitos autorais:**
  * Nunca versione no Git arquivos com o texto integral de traduções protegidas sem licença de redistribuição pública.
  * Antes de ingerir em produção, registre no campo `licenseReference` do JSON a origem da autorização/licença (ex.: contrato CNBB / Edições Loyola / Vaticano / domínio público).
* **Versionamento do corpus:**
  * Utilize identificadores imutáveis em `corpusVersion` (ex.: `biblia-cnbb-v1`, `cic-ptbr-v1`).
  * Alterações textuais ou troca de tradução devem incrementar a versão ou atualizar o conteúdo mantendo o mesmo `corpusVersion` (o `ContentHash` SHA-256 reprocessará automaticamente apenas os chunks modificados).

---

## 2. Contrato JSON Canônico

### 2.1. Catecismo da Igreja Católica (`cic.json`)

```json
{
  "corpusVersion": "cic-ptbr-v1",
  "translationName": "Catecismo da Igreja Católica (Edição Típica Latina — PT-BR)",
  "licenseReference": "Licença institucional registrada",
  "paragraphs": [
    {
      "paragraphNumber": 1324,
      "partTitle": "Segunda Parte: A Celebração do Mistério Cristão",
      "sectionTitle": "Segunda Seção: Os Sete Sacramentos da Igreja",
      "chapterTitle": "Capítulo Primeiro: Os Sacramentos da Iniciação Cristã",
      "articleTitle": "Artigo 3: O Sacramento da Eucaristia",
      "text": "A Eucaristia é «fonte e ápice de toda a vida cristã»..."
    }
  ]
}
```

Regras validadas automaticamente:
* `paragraphNumber` entre `1` e `2865`, sem duplicatas.
* `text` obrigatório e não vazio.
* Cada parágrafo gera exatamente 1 `KnowledgeChunk` com `CanonicalReference = "CIC, n. {paragraphNumber}"`.

### 2.2. Bíblia Católica Apostólica Romana (`biblia.json`)

```json
{
  "corpusVersion": "biblia-cnbb-v1",
  "translationName": "Bíblia Sagrada — Tradução Oficial",
  "licenseReference": "Licença institucional registrada",
  "books": [
    {
      "abbreviation": "Jo",
      "chapters": [
        {
          "number": 6,
          "verses": [
            { "number": 51, "text": "Eu sou o pão vivo descido do céu..." },
            { "number": 52, "text": "Os judeus puseram-se a discutir entre si..." }
          ]
        }
      ]
    }
  ]
}
```

Regras validadas automaticamente:
* `abbreviation` (ou nome canônico) deve corresponder a um dos **73 livros** de `CatholicBibleCanon` (incluindo os deuterocanônicos `Tb`, `Jt`, `1Mc`, `2Mc`, `Sb`, `Eclo`, `Br`).
* Versículos são agrupados em janelas contíguas de **4 a 8 versículos** (padrão `6`) com *overlap* de **1 a 2 versículos** (padrão `2`), **nunca quebrando versículos ao meio** e **nunca cruzando fronteiras de capítulo**.
* `CanonicalReference` segue o padrão CNBB: `Jo 6,51-58` (ou `Jo 3,16` para versículo único).

---

## 3. Execução via CLI (`tools/Liturg.KnowledgeIngestor`)

### 3.1. Validar arquivos-fonte (sem acesso a banco ou provedor de IA)

```bash
dotnet run --project tools/Liturg.KnowledgeIngestor -- validate \
  --bible /caminho/seguro/biblia-catolica.json \
  --catechism /caminho/seguro/cic-integral.json
```

### 3.2. Simular ingestão (`--dry-run`)

```bash
dotnet run --project tools/Liturg.KnowledgeIngestor -- ingest \
  --bible /caminho/seguro/biblia-catolica.json \
  --catechism /caminho/seguro/cic-integral.json \
  --dry-run
```

### 3.3. Executar ingestão idempotente no SQL Server 2025

Configure as variáveis `ConnectionStrings__Liturg` e `ASSISTANT_AI_*` no `.env` (ou variáveis de ambiente) e execute:

```bash
dotnet run --project tools/Liturg.KnowledgeIngestor -- ingest \
  --bible /caminho/seguro/biblia-catolica.json \
  --catechism /caminho/seguro/cic-integral.json \
  --prune
```

### 3.4. Executar Avaliação de Recuperação (*Retrieval Eval*)

```bash
dotnet run --project tools/Liturg.KnowledgeIngestor -- eval \
  --dataset docs/assistant/retrieval-eval-dataset.json \
  --top-k 6 \
  --threshold 0.72
```
