# ADR-0048: Renderização segura de Markdown nas respostas do Assistente

## Status

Aceito

## Contexto

As respostas geradas pelo Assistente Bíblico e Catequético (`Liturg.Modules.Assistant`) são transmitidas via SSE e persistidas em formato Markdown natural do LLM (negrito `**...**`, itálico `*...*`, parágrafos, listas, citações e subtítulos). Anteriormente, o componente compartilhado `AssistantMessageBubble.razor` em `Liturg.UI.Razor` renderizava `@Message.Content` como texto puro dentro de um único `<p>`, fazendo com que o Blazor escapasse e exibisse literalmente os marcadores Markdown na tela (por exemplo, `**“praticar a castidade na continência”**`).

Como `Liturg.UI.Razor` atende tanto o cliente Web/PWA (`Liturg.Web` / `Liturg.Web.Client`) quanto o cliente Mobile (.NET MAUI Blazor Hybrid em `Liturg.Mobile`), a solução precisa ser:
1. 100% gerenciada em .NET (sem dependências JavaScript externas ou CDN, preservando o funcionamento offline);
2. Compatível com CommonMark e pontuação Unicode (como aspas tipográficas `“...”` e acentuação em português);
3. Resiliente a XSS, visto que o conteúdo é produzido por um LLM externo e renderizado via `MarkupString`;
4. Eficiente durante o streaming SSE token a token.

## Decisão

1. **Adotar `Markdig` em `Liturg.UI.Razor`:** gerenciado centralmente em `Directory.Packages.props` (`Markdig` `0.41.1`) e encapsulado pela classe estática `AssistantMarkdownRenderer`.
2. **Defesa em profundidade contra XSS:**
   - O `MarkdownPipeline` habilita explicitamente `.DisableHtml()`, escapando qualquer HTML bruto eventualmente presente na resposta.
   - Antes da renderização para HTML, a AST (`MarkdownDocument`) é percorrida para:
     - Neutralizar `LinkInline` e `AutolinkInline` cujas URLs não utilizem esquemas permitidos (`http://`, `https://`, `mailto:`), bloqueando `javascript:`, `data:` e `vbscript:`;
     - Neutralizar imagens Markdown (`LinkInline.IsImage == true`) para texto simples, evitando carregamento/tracking de imagens externas;
     - Aplicar `target="_blank"` e `rel="noopener noreferrer"` a links externos válidos.
3. **Isolamento de entrada do usuário:** mensagens enviadas pelo usuário (`Message.IsUser == true`) permanecem renderizadas como texto puro (`<p class="assistant-message-text">@Message.Content</p>`), sem interpretação de Markdown.
4. **Cache por conteúdo em `AssistantMessageBubble`:** `OnParametersSet()` armazena em cache o último `Message.Content` renderizado, evitando reprocessamento das mensagens históricas da conversa a cada token recebido durante o streaming SSE.
5. **Estilização nos tokens oficiais:** os elementos HTML gerados dentro de `.assistant-message-markdown` utilizam exclusivamente os tokens **Pergaminho** e **Vigília** e unidades relativas (`em`) em `liturg.css`, respeitando a escala de leitura (`--liturg-scale`).

## Consequências

- **Correção unificada e retroativa:** resolve imediatamente tanto novas respostas em streaming quanto mensagens históricas já salvas no banco de dados, em Web/PWA e Mobile.
- **Segurança previsível e testável:** cobertura bUnit em `AssistantMessageBubbleTests` valida renderização de negrito com aspas tipográficas, elementos Markdown comuns, bloqueio de XSS, isolamento de mensagens do usuário e atualização progressiva em streaming.
- **Trade-off de tamanho de pacote:** adiciona a biblioteca `Markdig` ao grafo de dependências de `Liturg.UI.Razor` (com impacto reduzido em Blazor WASM após *IL trimming* em `Release`).
