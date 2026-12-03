# ADR-0022: Compressão e Cache-Control HTTP na liturgia

## Status

Aceito

## Contexto

O roteiro de desempenho do PWA (Fase 6) pede que o JSON da API trafegue comprimido (Brotli e gzip) e que o navegador possa reutilizar a resposta da liturgia ao vivo por alguns minutos. Isso é camada de **transporte**; não substitui o cache do cliente em `localStorage` (ADR-0020) nem o cache da casca no service worker (ADR-0015). O botão **Atualizar** do app envia `?atualizar=true` e deve sempre buscar na rede sem cache HTTP. Respostas vindas do catálogo embutido (`CatalogoOffline`) não devem ficar no cache do navegador, pois representam fallback, não a fonte CNBB atualizada. Rotas de conta devolvem tokens e dados pessoais; cache HTTP nelas seria risco de vazamento.

## Decisão

- **`Liturg.ApiHost`** registra `AddResponseCompression` com provedores Brotli e gzip, `EnableForHttps = true`, e MIME types `application/json` e `application/problem+json`. `UseResponseCompression()` entra no início do pipeline.
- **`GET /liturgia/{data}`:** quando a origem é `AoVivo` e `atualizar` está ausente ou é `false`, responde com `Cache-Control: public, max-age=300`. Quando `atualizar=true` ou a origem é `CatalogoOffline`, responde com `Cache-Control: no-store`. Erros de validação (`400`) não recebem `max-age`.
- **Rotas `/conta/*`:** todas recebem `Cache-Control: no-store` (credenciais e rotas autenticadas).
- **`/tercos` e `/oracoes`:** apenas se beneficiam da compressão global; sem `max-age` nesta fase.

## Consequências

- Testes de integração validam `content-encoding: br` (com `Accept-Encoding: br` e cliente sem descompressão automática) e os headers de cache nos cenários ao vivo, atualizar, offline e conta.
- O PWA em HTTPS recebe corpo comprimido; o middleware adiciona `Vary: Accept-Encoding`.
- ADR-0011, ADR-0012, ADR-0015 e ADR-0020 permanecem vigentes; nenhum deles é substituído.