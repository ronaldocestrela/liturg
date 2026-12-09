# Guia de Configuração do Agente de IA (Assistente Bíblico e Catequético)

Este documento explica como configurar, ajustar e validar o **Assistente Bíblico e Catequético (RAG)** do **LITURG**, com exemplos práticos para **OpenAI**, **Google Gemini (OpenAI-compat)**, **Azure OpenAI**, **Ollama local** e **configuração híbrida**.

---

## Sumário

- [1. Visão geral da arquitetura de IA](#1-visão-geral-da-arquitetura-de-ia)
- [2. Onde configurar e ordem de precedência](#2-onde-configurar-e-ordem-de-precedência)
- [3. Referência completa das variáveis](#3-referência-completa-das-variáveis)
  - [3.1. Variáveis do `.env` (Provedor, Cotas, Custos e Anomalias)](#31-variáveis-do-env-provedor-cotas-custos-e-anomalias)
  - [3.2. Parâmetros avançados (`appsettings.json` ou `Assistant__Ai__*`)](#32-parâmetros-avançados-appsettingsjson-ou-assistant__ai__)
- [4. Exemplos práticos por provedor](#4-exemplos-práticos-por-provedor)
  - [4.1. OpenAI (recomendado para produção)](#41-openai-recomendado-para-produção)
  - [4.2. Google Gemini (endpoint compatível com OpenAI)](#42-google-gemini-endpoint-compatível-com-openai)
  - [4.3. Azure OpenAI / Microsoft Foundry (endpoint v1)](#43-azure-openai--microsoft-foundry-endpoint-v1)
  - [4.4. Ollama local (desenvolvimento sem custo)](#44-ollama-local-desenvolvimento-sem-custo)
  - [4.5. Configuração híbrida (Chat e Embeddings em provedores diferentes)](#45-configuração-híbrida-chat-e-embeddings-em-provedores-diferentes)
  - [4.6. Ajuste fino avançado via `appsettings.Development.json`](#46-ajuste-fino-avançado-via-appsettingsdevelopmentjson)
- [5. Passo a passo completo (do zero ao chat funcionando)](#5-passo-a-passo-completo-do-zero-ao-chat-funcionando)
- [6. Verificação e testes via `curl`](#6-verificação-e-testes-via-curl)
- [7. Solução de problemas comuns](#7-solução-de-problemas-comuns)

---

## 1. Visão geral da arquitetura de IA

O módulo `Liturg.Modules.Assistant` utiliza as abstrações de `Microsoft.Extensions.AI` com dois adaptadores HTTP agnósticos de provedor:

- **Chat (`OpenAiCompatibleChatClient`):** envia requisições `POST` compatíveis com `/v1/chat/completions` com streaming SSE (`stream: true`, `stream_options: { include_usage: true }`) e cabeçalho `Authorization: Bearer <API_KEY>`.
- **Embeddings (`OpenAiCompatibleEmbeddingGenerator`):** envia requisições `POST` compatíveis com `/v1/embeddings` informando `model`, `input` e `dimensions` (padrão `1536`), com cabeçalho `Authorization: Bearer <API_KEY>`.

### Regras importantes que você precisa conhecer antes de configurar

1. **Dimensão fixa no banco (`vector(1536)`):** a tabela `assistant.KnowledgeChunks` no SQL Server 2025 armazena vetores como `vector(1536)`. O modelo de embeddings configurado **deve retornar vetores de 1536 dimensões** (nativamente ou suportando o parâmetro `dimensions: 1536`).
2. **Mesmo modelo de embedding na ingestão e na API:** o `ASSISTANT_AI_EMBEDDING_MODEL` usado ao rodar o `Liturg.KnowledgeIngestor` deve ser **idêntico** ao configurado no `Liturg.ApiHost`. Se você trocar o modelo de embedding, será necessário reingerir o corpus.
3. **Normalização automática de URLs:**
   - Para **Chat**: se a URL terminar com `/chat/completions`, ela é usada exatamente como informada; se terminar com `/v1`, o adaptador acrescenta `/chat/completions`; caso contrário, acrescenta `/v1/chat/completions`.
   - Para **Embeddings**: se a URL terminar com `/embeddings`, ela é usada exatamente como informada; se terminar com `/v1`, o adaptador acrescenta `/embeddings`; caso contrário, acrescenta `/v1/embeddings`.
4. **Fallback de Chat para Embeddings:** se `ASSISTANT_AI_CHAT_BASE_URL` ou `ASSISTANT_AI_CHAT_API_KEY` ficarem vazios, o cliente de chat reutiliza automaticamente `ASSISTANT_AI_EMBEDDING_BASE_URL` e `ASSISTANT_AI_EMBEDDING_API_KEY`. O inverso **não** ocorre: o provedor de embeddings sempre exige `ASSISTANT_AI_EMBEDDING_BASE_URL` e `ASSISTANT_AI_EMBEDDING_MODEL`.

---

## 2. Onde configurar e ordem de precedência

O `Liturg.ApiHost` e a ferramenta CLI `tools/Liturg.KnowledgeIngestor` carregam configurações nesta ordem de prioridade (do maior para o menor):

1. **Variáveis de ambiente do processo / Docker Compose** (`Assistant__Ai__*`) — sobrescrevem tudo.
2. **Arquivo `.env` na raiz do repositório** — descoberto automaticamente em execução local (`dotnet run`) por `AddAssistantDotEnv` (que mapeia `ASSISTANT_AI_*`, `ASSISTANT_QUOTA_*`, `ASSISTANT_COST_*` e `ASSISTANT_ANOMALY_*`) e injetado pelo `docker-compose.prod.yml` em produção.
3. **`appsettings.Development.json` / `appsettings.json`** — seção `"Assistant": { "Ai": { ... } }`, ideal apenas para parâmetros não sensíveis.

> **Segurança:** nunca versione chaves de API (`*_API_KEY`) em `appsettings.json` ou no Git. Mantenha todas as credenciais exclusivamente no `.env` (ignorado pelo Git) ou no cofre de segredos do ambiente.

---

## 3. Referência completa das variáveis

### 3.1. Variáveis do `.env` (Provedor, Cotas, Custos e Anomalias)

Todas as chaves abaixo estão presentes no [.env.example](../../.env.example) e são mapeadas automaticamente para `Assistant:Ai:*`:

| Variável `.env` | Chave `Assistant:Ai:*` | Padrão | Descrição |
| --- | --- | --- | --- |
| `ASSISTANT_AI_PROVIDER` | `Provider` | `""` | Rótulo identificador do provedor para logs, telemetria e ledger (ex.: `openai`, `gemini`, `azure-openai`, `ollama`). |
| `ASSISTANT_AI_CHAT_MODEL` | `ChatModel` | `""` | Nome/ID do modelo de chat usado para gerar respostas. |
| `ASSISTANT_AI_CHAT_BASE_URL` | `ChatBaseUrl` | `""` | URL base (ou completa `/chat/completions`) da API de chat. Se vazia, usa `EmbeddingBaseUrl`. |
| `ASSISTANT_AI_CHAT_API_KEY` | `ChatApiKey` | `""` | Chave Bearer da API de chat. Se vazia, usa `EmbeddingApiKey`. |
| `ASSISTANT_AI_EMBEDDING_MODEL` | `EmbeddingModel` | `""` | Nome/ID do modelo de embeddings (deve gerar 1536 dimensões). |
| `ASSISTANT_AI_EMBEDDING_BASE_URL` | `EmbeddingBaseUrl` | `""` | URL base (ou completa `/embeddings`) da API de embeddings. |
| `ASSISTANT_AI_EMBEDDING_API_KEY` | `EmbeddingApiKey` | `""` | Chave Bearer da API de embeddings. |
| `ASSISTANT_AI_MIN_SIMILARITY` | `MinimumSimilarityThreshold` | `0.72` | Limiar mínimo de similaridade de cosseno (0 a 1) para aceitar trechos recuperados no modo *fail-closed*. |
| `ASSISTANT_QUOTA_DAILY_MESSAGES` | `DailyMessageQuotaPerUser` | `50` | Máximo de perguntas concluídas por dia por assinante. |
| `ASSISTANT_QUOTA_MONTHLY_TOKENS` | `MonthlyTokenQuotaPerUser` | `200000` | Máximo de tokens consumidos por mês por assinante. |
| `ASSISTANT_COST_INPUT_PER_1M_USD` | `InputCostPerMillionTokensUsd` | `0` | Tarifa estimada em USD por 1 milhão de tokens de entrada (usada no ledger e dashboard do Backoffice). |
| `ASSISTANT_COST_OUTPUT_PER_1M_USD` | `OutputCostPerMillionTokensUsd` | `0` | Tarifa estimada em USD por 1 milhão de tokens de saída. |
| `ASSISTANT_ANOMALY_DAILY_RATIO` | `AnomalyDailyMessageWarningRatio` | `0.80` | Fração da cota diária (ex.: `0.80` = 80%) a partir da qual um alerta de consumo elevado é emitido. |
| `ASSISTANT_ANOMALY_MONTHLY_RATIO` | `AnomalyMonthlyTokenWarningRatio` | `0.80` | Fração da cota mensal (ex.: `0.80` = 80%) para emissão de alerta. |
| `ASSISTANT_ANOMALY_REQUEST_COST_USD` | `AnomalyEstimatedRequestCostUsdThreshold` | `0.05` | Custo estimado em USD por requisição acima do qual um alerta de anomalia é registrado. |

### 3.2. Parâmetros avançados (`appsettings.json` ou `Assistant__Ai__*`)

Estes ajustes opcionais não precisam estar no `.env`, mas podem ser definidos em `appsettings*.json` ou como variáveis de ambiente do SO/Docker (`Assistant__Ai__<Propriedade>`):

| Propriedade | Padrão | Descrição |
| --- | --- | --- |
| `DefaultTopK` | `6` | Quantidade de trechos retornados pela busca híbrida (`Top-K`). |
| `ChatTemperature` | `0.2` | Temperatura de geração (valores baixos preservam fidelidade doutrinária). |
| `ChatMaxOutputTokens` | `1024` | Limite máximo de tokens de saída por resposta. |
| `MaxQuestionLength` | `2000` | Tamanho máximo em caracteres de cada pergunta do usuário. |
| `MaxHistoryMessages` | `6` | Quantidade de mensagens recentes da sessão consideradas na reescrita de consulta e contexto. |
| `EnableQueryRewrite` | `true` | Reescreve/expande perguntas de acompanhamento (*follow-up*) usando o histórico da sessão. |
| `EnablePromptInjectionGuard` | `true` | Ativa a guarda determinística pré-stream contra tentativas explícitas de *prompt injection*. |
| `HttpTimeoutSeconds` | `30` | Timeout das chamadas HTTP ao provedor (limitado entre `5..120s` para embeddings e `15..180s` para chat). |
| `IngestionBatchSize` | `32` | Quantidade de chunks enviados por lote durante a ingestão via `Liturg.KnowledgeIngestor`. |
| `EmbeddingCostPerMillionTokensUsd` | `0` | Tarifa estimada em USD por 1 milhão de tokens de embedding no ledger. |
| `RateLimiting:AssistantPermitLimit` | `15` | Limite de requisições por minuto por usuário na rota de streaming do Assistente (fora da seção `Assistant:Ai`). |

> **Sobrescritas individuais de cota:** além dos valores globais acima, administradores podem configurar cotas personalizadas por usuário diretamente no **Backoffice** (`Liturg.Backoffice`).

---

## 4. Exemplos práticos por provedor

Copie o arquivo modelo antes de editar:

```bash
cp .env.example .env
```

Abaixo estão exemplos prontos para colar no bloco de IA do seu `.env`.

### 4.1. OpenAI (recomendado para produção)

Usa `gpt-4o-mini` para respostas rápidas e econômicas e `text-embedding-3-small` (nativamente `1536` dimensões):

```dotenv
ASSISTANT_AI_PROVIDER=openai
ASSISTANT_AI_CHAT_MODEL=gpt-4o-mini
ASSISTANT_AI_CHAT_BASE_URL=https://api.openai.com/v1
ASSISTANT_AI_CHAT_API_KEY=sk-proj-SUA_CHAVE_OPENAI_AQUI

ASSISTANT_AI_EMBEDDING_MODEL=text-embedding-3-small
ASSISTANT_AI_EMBEDDING_BASE_URL=https://api.openai.com/v1
ASSISTANT_AI_EMBEDDING_API_KEY=sk-proj-SUA_CHAVE_OPENAI_AQUI

ASSISTANT_AI_MIN_SIMILARITY=0.72

# Cotas e observabilidade de custos (verifique a tabela vigente da OpenAI)
ASSISTANT_QUOTA_DAILY_MESSAGES=50
ASSISTANT_QUOTA_MONTHLY_TOKENS=200000
ASSISTANT_COST_INPUT_PER_1M_USD=0.15
ASSISTANT_COST_OUTPUT_PER_1M_USD=0.60
ASSISTANT_ANOMALY_DAILY_RATIO=0.80
ASSISTANT_ANOMALY_MONTHLY_RATIO=0.80
ASSISTANT_ANOMALY_REQUEST_COST_USD=0.05
```

> **Dica:** como chat e embeddings usam a mesma URL e a mesma chave, você também pode omitir `ASSISTANT_AI_CHAT_BASE_URL` e `ASSISTANT_AI_CHAT_API_KEY` — o adaptador fará fallback automático para os valores de embeddings.

### 4.2. Google Gemini (endpoint compatível com OpenAI)

O endpoint OpenAI-compatible do Gemini usa o prefixo `/v1beta/openai` (e **não** `/v1`). Por isso, informe as URLs completas terminando em `/chat/completions` e `/embeddings` para que o adaptador não acrescente `/v1` automaticamente:

```dotenv
ASSISTANT_AI_PROVIDER=gemini
ASSISTANT_AI_CHAT_MODEL=gemini-2.5-flash
ASSISTANT_AI_CHAT_BASE_URL=https://generativelanguage.googleapis.com/v1beta/openai/chat/completions
ASSISTANT_AI_CHAT_API_KEY=AIzaSUA_CHAVE_GEMINI_AQUI

ASSISTANT_AI_EMBEDDING_MODEL=gemini-embedding-001
ASSISTANT_AI_EMBEDDING_BASE_URL=https://generativelanguage.googleapis.com/v1beta/openai/embeddings
ASSISTANT_AI_EMBEDDING_API_KEY=AIzaSUA_CHAVE_GEMINI_AQUI

ASSISTANT_AI_MIN_SIMILARITY=0.72

ASSISTANT_QUOTA_DAILY_MESSAGES=50
ASSISTANT_QUOTA_MONTHLY_TOKENS=200000
ASSISTANT_COST_INPUT_PER_1M_USD=0.30
ASSISTANT_COST_OUTPUT_PER_1M_USD=2.50
ASSISTANT_ANOMALY_DAILY_RATIO=0.80
ASSISTANT_ANOMALY_MONTHLY_RATIO=0.80
ASSISTANT_ANOMALY_REQUEST_COST_USD=0.05
```

> O `gemini-embedding-001` suporta redução de dimensionalidade via parâmetro `dimensions: 1536`, já enviado automaticamente pelo `OpenAiCompatibleEmbeddingGenerator`.

### 4.3. Azure OpenAI / Microsoft Foundry (endpoint v1)

Utilize o endpoint compatível com OpenAI v1 do seu recurso Azure OpenAI (onde `CHAT_MODEL` e `EMBEDDING_MODEL` correspondem aos nomes dos seus *deployments*):

```dotenv
ASSISTANT_AI_PROVIDER=azure-openai
ASSISTANT_AI_CHAT_MODEL=gpt-4o-mini-prod
ASSISTANT_AI_CHAT_BASE_URL=https://seu-recurso.openai.azure.com/openai/v1
ASSISTANT_AI_CHAT_API_KEY=SUA_CHAVE_AZURE_OPENAI_AQUI

ASSISTANT_AI_EMBEDDING_MODEL=text-embedding-3-small-prod
ASSISTANT_AI_EMBEDDING_BASE_URL=https://seu-recurso.openai.azure.com/openai/v1
ASSISTANT_AI_EMBEDDING_API_KEY=SUA_CHAVE_AZURE_OPENAI_AQUI

ASSISTANT_AI_MIN_SIMILARITY=0.72
ASSISTANT_QUOTA_DAILY_MESSAGES=50
ASSISTANT_QUOTA_MONTHLY_TOKENS=200000
```

> **Nota sobre autenticação:** os adaptadores enviam `Authorization: Bearer <chave>`. Certifique-se de usar o endpoint `/openai/v1` compatível com Bearer token do Azure OpenAI / Foundry (ou um gateway/proxy que faça o mapeamento de cabeçalho, se necessário).

### 4.4. Ollama local (desenvolvimento sem custo)

Ideal para desenvolvimento local sem chamadas externas. Primeiro, baixe os modelos no Ollama:

```bash
ollama pull llama3.2
ollama pull qwen3-embedding:0.6b
```

Configure o `.env` apontando para o servidor local do Ollama (não exige chave real, mas preencher `ollama` evita confusão):

```dotenv
ASSISTANT_AI_PROVIDER=ollama
ASSISTANT_AI_CHAT_MODEL=llama3.2
ASSISTANT_AI_CHAT_BASE_URL=http://localhost:11434/v1
ASSISTANT_AI_CHAT_API_KEY=ollama

ASSISTANT_AI_EMBEDDING_MODEL=qwen3-embedding:0.6b
ASSISTANT_AI_EMBEDDING_BASE_URL=http://localhost:11434/v1
ASSISTANT_AI_EMBEDDING_API_KEY=ollama

# Em modelos locais, pode ser útil calibrar o limiar com o comando `eval`
ASSISTANT_AI_MIN_SIMILARITY=0.65

ASSISTANT_QUOTA_DAILY_MESSAGES=200
ASSISTANT_QUOTA_MONTHLY_TOKENS=1000000
ASSISTANT_COST_INPUT_PER_1M_USD=0
ASSISTANT_COST_OUTPUT_PER_1M_USD=0
```

> **Atenção à dimensão dos embeddings no Ollama:** o SQL Server 2025 exige vetores de **exatamente 1536 dimensões** (`vector(1536)`). Modelos locais populares como `nomic-embed-text` (768d) ou `mxbai-embed-large` (1024d) causarão erro de dimensão no SQL Server. Use um modelo local que suporte 1536 dimensões ou combine Ollama para chat com um provedor de embeddings 1536d (veja o exemplo híbrido abaixo).
>
> **Docker:** se o `Liturg.ApiHost` estiver rodando dentro de um container Docker e o Ollama estiver no host, use `http://host.docker.internal:11434/v1` em vez de `localhost`.

### 4.5. Configuração híbrida (Chat e Embeddings em provedores diferentes)

Você pode combinar qualquer provedor de embeddings (1536d) com outro provedor de chat — por exemplo, **OpenAI** para embeddings (`text-embedding-3-small`) e **Ollama local** ou **Gemini** para geração de respostas:

```dotenv
ASSISTANT_AI_PROVIDER=hybrid-ollama-openai

# Chat rodando localmente no Ollama
ASSISTANT_AI_CHAT_MODEL=llama3.2
ASSISTANT_AI_CHAT_BASE_URL=http://localhost:11434/v1
ASSISTANT_AI_CHAT_API_KEY=ollama

# Embeddings na OpenAI (1536 dimensões nativas)
ASSISTANT_AI_EMBEDDING_MODEL=text-embedding-3-small
ASSISTANT_AI_EMBEDDING_BASE_URL=https://api.openai.com/v1
ASSISTANT_AI_EMBEDDING_API_KEY=sk-proj-SUA_CHAVE_OPENAI_AQUI

ASSISTANT_AI_MIN_SIMILARITY=0.72
```

### 4.6. Ajuste fino avançado via `appsettings.Development.json`

Para ajustar parâmetros de comportamento do RAG sem alterar o `.env`, adicione a seção `Assistant:Ai` em [src/Host/Liturg.ApiHost/appsettings.Development.json](../../src/Host/Liturg.ApiHost/appsettings.Development.json) (sem colocar chaves de API):

```json
{
  "RateLimiting": {
    "PermitLimit": 60,
    "AssistantPermitLimit": 20
  },
  "Assistant": {
    "Ai": {
      "DefaultTopK": 6,
      "ChatTemperature": 0.15,
      "ChatMaxOutputTokens": 1200,
      "MaxQuestionLength": 2000,
      "MaxHistoryMessages": 6,
      "EnableQueryRewrite": true,
      "EnablePromptInjectionGuard": true,
      "HttpTimeoutSeconds": 45,
      "IngestionBatchSize": 32,
      "EmbeddingCostPerMillionTokensUsd": 0.02
    }
  }
}
```

Em produção com Docker Compose, os mesmos parâmetros podem ser passados como variáveis de ambiente no serviço `api` usando `__` no lugar de `:` (por exemplo, `Assistant__Ai__ChatTemperature=0.15` ou `RateLimiting__AssistantPermitLimit=20`).

---

## 5. Passo a passo completo (do zero ao chat funcionando)

### Passo 1: Subir o SQL Server 2025

```bash
docker compose up -d
```

### Passo 2: Configurar o `.env`

Crie o `.env` na raiz do repositório a partir do `.env.example` e preencha um dos exemplos da [seção 4](#4-exemplos-práticos-por-provedor).

### Passo 3: Validar e ingerir a base de conhecimento (RAG)

O Assistente opera em modo *fail-closed*: sem trechos indexados da Bíblia Católica e do Catecismo em `assistant.KnowledgeChunks`, ele se abstém de responder.

Consulte [docs/assistant/corpus-curation.md](corpus-curation.md) para o formato JSON canônico dos arquivos e execute:

```bash
# 1. Validar estrutura dos arquivos JSON (sem chamar banco nem provedor de IA)
dotnet run --project tools/Liturg.KnowledgeIngestor -- validate \
  --bible /caminho/seguro/biblia-catolica.json \
  --catechism /caminho/seguro/cic-integral.json

# 2. Simular a ingestão (dry-run)
dotnet run --project tools/Liturg.KnowledgeIngestor -- ingest \
  --bible /caminho/seguro/biblia-catolica.json \
  --catechism /caminho/seguro/cic-integral.json \
  --dry-run

# 3. Executar a ingestão real no SQL Server 2025 (idempotente)
dotnet run --project tools/Liturg.KnowledgeIngestor -- ingest \
  --bible /caminho/seguro/biblia-catolica.json \
  --catechism /caminho/seguro/cic-integral.json \
  --prune
```

### Passo 4: Avaliar a qualidade da busca (*Retrieval Eval*)

Antes de liberar o ambiente, rode o conjunto de avaliação para confirmar que `ASSISTANT_AI_MIN_SIMILARITY` e o modelo de embeddings estão bem calibrados:

```bash
dotnet run --project tools/Liturg.KnowledgeIngestor -- eval \
  --dataset docs/assistant/retrieval-eval-dataset.json \
  --top-k 6 \
  --threshold 0.72
```

### Passo 5: Subir a API e o cliente Web

```bash
# Terminal 1 — API (http://localhost:5001)
dotnet run --project src/Host/Liturg.ApiHost/Liturg.ApiHost.csproj

# Terminal 2 — Web/PWA (http://localhost:5148)
dotnet run --project src/Client/Liturg.Web/Liturg.Web.csproj
```

Em produção, use o Docker Compose completo:

```bash
docker compose --env-file .env -f docker-compose.prod.yml up -d --build
```

---

## 6. Verificação e testes via `curl`

Todas as rotas `/api/v1/assistant/*` exigem **usuário autenticado** e **assinatura ativa** (`RequireActiveSubscription`). Para testar o streaming SSE diretamente pela linha de comando:

```bash
# 1. Autenticar com um usuário assinante ativo
TOKEN=$(curl -s -X POST "http://localhost:5001/conta/entrar" \
  -H "Content-Type: application/json" \
  -d '{"email":"assinante@exemplo.org","password":"sua-senha"}' | jq -r .accessToken)

# 2. Criar uma nova sessão de conversa
SESSION_ID=$(curl -s -X POST "http://localhost:5001/api/v1/assistant/sessions" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"title":"Estudo sobre a Eucaristia"}' | jq -r .id)

echo "Sessão criada: $SESSION_ID"

# 3. Enviar pergunta e acompanhar o stream SSE (eventos: delta, citations, completed)
curl -N -X POST "http://localhost:5001/api/v1/assistant/sessions/$SESSION_ID/messages/stream" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -H "Accept: text/event-stream" \
  -d '{"question":"O que diz o Catecismo sobre a Eucaristia no parágrafo 1324?"}'
```

Saída esperada (SSE):
- `event: delta` — fragmentos de texto gerados progressivamente.
- `event: citations` — lista de citações verificáveis (ex.: `CIC, n. 1324`) com o trecho exato recuperado.
- `event: completed` — confirmação de conclusão e metadados finais.

---

## 7. Solução de problemas comuns

| Sintoma / Código de erro | Causa provável | Como resolver |
| --- | --- | --- |
| `assistant.chat.provider_not_configured` | `ASSISTANT_AI_CHAT_MODEL` ou URL base vazios no `.env` / ambiente. | Preencha `ASSISTANT_AI_CHAT_MODEL`, `ASSISTANT_AI_CHAT_BASE_URL` (ou `EMBEDDING_BASE_URL`) e reinicie o `Liturg.ApiHost`. |
| `Provedor de embeddings não configurado.` | `ASSISTANT_AI_EMBEDDING_MODEL` ou `ASSISTANT_AI_EMBEDDING_BASE_URL` não definidos. | Defina ambos no `.env` (embeddings não herdam as variáveis de chat). |
| `404 Not Found` no provedor externo (ex.: Gemini) | URL base sem `/v1` recebeu `/v1/chat/completions` automaticamente. | Informe a URL completa terminando em `/chat/completions` e `/embeddings`, conforme o [exemplo 4.2](#42-google-gemini-endpoint-compatível-com-openai). |
| Erro SQL de dimensão de vetor | O modelo de embeddings retornou vetor diferente de `1536` dimensões. | Use um modelo com saída de `1536` dimensões (ex.: `text-embedding-3-small` ou `gemini-embedding-001`). |
| Assistente responde sempre que não encontrou base (*fail-closed*) | Corpus ainda não ingerido, `ASSISTANT_AI_MIN_SIMILARITY` muito alto ou modelo de embedding diferente do usado na ingestão. | Confirme se `assistant.KnowledgeChunks` possui registros com o mesmo `EmbeddingModel`, execute `Liturg.KnowledgeIngestor eval` e calibre `ASSISTANT_AI_MIN_SIMILARITY`. |
| `403 Forbidden` nas rotas `/api/v1/assistant/*` | Conta autenticada não possui assinatura ativa (`RequireActiveSubscription`). | Ative a assinatura do usuário via provedor de pagamento ou conceda/ajuste acesso no Backoffice. |
| `429 Too Many Requests` | Excesso no rate limit (`15 req/min` por padrão) ou cota diária/mensal atingida. | Aguarde a janela de 1 minuto ou ajuste `RateLimiting:AssistantPermitLimit` / `ASSISTANT_QUOTA_*` (ou crie override individual no Backoffice). |

---

## Documentos relacionados

- [Curadoria e Ingestão do Corpus RAG](corpus-curation.md)
- [Checklist Operacional de Rollout do Assistente](rollout-checklist.md)
- [Exemplo de variáveis de ambiente (`.env.example`)](../../.env.example)
- [ADR-0032 — RAG para fidelidade doutrinária](../adr/0032-rag-fidelidade-doutrinaria-biblia-catecismo.md)
- [ADR-0038 — Orquestração RAG, cotas e adaptador de chat](../adr/0038-orquestracao-rag-cotas-e-adaptador-chat.md)
- [ADR-0040 — Guardrails, observabilidade e custos](../adr/0040-guardrails-observabilidade-custos-e-rollout-assistente.md)
