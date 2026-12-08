# ADR-0035: Comunicação em tempo real via Server-Sent Events (SSE) no Assistente

## Status

Aceito

## Contexto

As respostas do Assistente de IA Conversacional do LITURG (ADR-0032 e ADR-0033) envolvem busca híbrida no SQL Server seguida de geração por LLM, podendo levar vários segundos até a conclusão integral. Responder apenas de forma síncrona (aguardando o texto completo) degradaria a experiência contemplativa do app, passando sensação de travamento e impedindo o usuário de interromper uma geração em andamento.

Por outro lado, adotar WebSockets ou SignalR adicionaria complexidade de conexões bidirecionais persistentes, negociação de protocolo e gestão de estado de conexão sem necessidade real, já que o fluxo do chat é estritamente unidirecional por turno (uma pergunta enviada pelo cliente gera um fluxo progressivo de tokens do servidor).

Além disso, o LITURG mantém clientes **Blazor WebAssembly (`Liturg.Web.Client`)** e **.NET MAUI Blazor Hybrid (`Liturg.Mobile`)** compartilhando código de consumo HTTP em `Liturg.Client.Shared` (ADR-0005), autenticados exclusivamente via header `Authorization: Bearer` (ADR-0018) — o que inviabiliza o uso do `EventSource` nativo do navegador (restrito a `GET` e sem suporte a headers customizados de autenticação).

## Decisão

1. **Adoção de SSE sobre `POST` (`text/event-stream`) com APIs nativas do .NET 10:**
   - O endpoint de envio de mensagem com resposta progressiva (`POST /api/v1/assistant/sessions/{id}/messages/stream`) utilizará **Server-Sent Events (SSE)** via `TypedResults.ServerSentEvents` no `Liturg.ApiHost`.
   - O uso de `POST` sobre HTTP padrão preserva a **ADR-0005** (clientes somente HTTP), permite trafegar o payload da pergunta no corpo da requisição e envia `Authorization: Bearer` no header sem expor tokens na URL.
   - No `Liturg.Client.Shared`, Web/WASM e Mobile compartilharão o mesmo cliente de streaming baseado em `HttpClient` com `HttpCompletionOption.ResponseHeadersRead` e `System.Net.ServerSentEvents.SseParser`, habilitando `SetBrowserResponseStreamingEnabled(true)` no `Liturg.Web.Client` (Blazor WASM) para evitar buffering completo pelo navegador.
2. **Separação entre erros pré-stream (`ProblemDetails`) e eventos tipados no stream:**
   - **Antes da abertura do stream:** falhas de autenticação (`401`), assinatura inativa (`403`, ADR-0034), validação (`400`) e rate limiting/cotas (`429`) retornam respostas HTTP padrão com `ProblemDetails` (ADR-0006), sem iniciar o stream SSE.
   - **Durante o stream (`200 OK`, `text/event-stream`):** o servidor emitirá eventos nomeados com payload JSON estruturado:
     - `delta`: fragmento incremental de texto da resposta;
     - `citations`: lista estruturada de `SourceCitation` vinculada aos trechos recuperados (ADR-0032);
     - `completed`: sinalização de término limpo com metadados finais (`messageId`, `tokensUsed`);
     - `error`: erro previsível ocorrido após o início do stream (ex.: falha transitória do provedor de IA ou timeout).
3. **Cancelamento cooperativo e persistência apenas de respostas concluídas:**
   - O usuário poderá interromper a geração a qualquer momento na UI (botão *Parar* ou navegação), cancelando a requisição HTTP e propagando `HttpContext.RequestAborted` até o `IChatClient` no backend para encerrar imediatamente a geração e evitar consumo desnecessário de tokens.
   - Em caso de cancelamento pelo usuário ou queda de conexão antes da conclusão, a resposta parcial **não será persistida** no histórico da sessão, evitando contaminar o contexto de perguntas de acompanhamento futuras.
4. **Headers de transporte e compatibilidade com proxies e compressão:**
   - As respostas SSE incluirão `Content-Type: text/event-stream; charset=utf-8`, `Cache-Control: no-store` (alinhado à [ADR-0022](0022-compressao-e-cache-http-liturgia.md)) e `X-Accel-Buffering: no` para impedir buffering em proxies reversos (como Nginx).
   - O tipo `text/event-stream` permanecerá fora da lista de MIME types comprimidos em `AddResponseCompression` (ADR-0022), garantindo entrega imediata de cada evento.
5. **Natureza *online-only* preservando o restante offline-first:**
   - Diferentemente de Liturgia, Terços e Orações, o Assistente depende de inferência no backend e opera exclusivamente online.
   - Ausência de conectividade ou interrupção de rede durante o stream são tratadas de forma previsível via `Result<T>` e feedback informativo na UI (`Liturg.UI.Razor`), sem degradar o funcionamento offline das demais funcionalidades do aplicativo.

## Consequências

- **UX fluida e baixo acoplamento:** o primeiro token aparece rapidamente (*TTFT* reduzido) tanto na Web quanto no Mobile usando a mesma implementação em `Liturg.Client.Shared`, sem introduzir SignalR ou dependências extras de transporte.
- **Histórico limpo para RAG conversacional:** descartar respostas interrompidas impede que textos truncados distorçam a reescrita de consultas nas mensagens seguintes da mesma sessão.
- **Atenção a proxies e timeouts de produção:** a infraestrutura de deploy (reverse proxy/load balancer) deve respeitar `X-Accel-Buffering: no` e possuir timeout de leitura compatível com respostas longas em streaming.
- **Testabilidade em integração:** testes de integração podem validar diretamente tanto os retornos pré-stream (`401`/`403`/`429` em `ProblemDetails`) quanto a sequência de eventos SSE (`delta`, `citations`, `completed`, `error`) e o cancelamento cooperativo usando dublês de `IChatClient`.
