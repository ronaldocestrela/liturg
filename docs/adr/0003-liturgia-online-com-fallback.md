# ADR-0003: Liturgia online com timeout curto e fallback para catálogo embutido

## Status

Aceito

## Contexto

O produto exige leitura da liturgia diária mesmo sem rede. O protótipo consulta a API pública CNBB (`https://liturgia.up.railway.app/v2/`) com timeout de 6 segundos e, em falha ou corpo incompleto, usa catálogo local com selo **Modo offline**. Falhas previsíveis não devem virar exceção de fluxo nem erro HTTP para o usuário final.

## Decisão

- A fonte primária é a API pública com parâmetros `dia`, `mes` e `ano`.
- O cliente HTTP terá **timeout curto de 6 segundos** (conexão e leitura), alinhado ao protótipo; implementação concreta na Fase 2.
- Timeout, erro de rede, corpo inválido ou ausência de 1ª leitura/Evangelho aciona o **catálogo embutido** por dia da semana e tempo litúrgico aproximado.
- A resposta ao cliente indica a **origem** (`AoVivo` / catálogo) para exibir **CNBB • Atualizado** ou **Modo offline**; o fallback bem-sucedido **não** é traduzido como `5xx` para leitura básica.
- Falhas de validação de parâmetro continuam como `ProblemDetails` (`400`/`404`) via `Result<T>` na camada Application.

## Consequências

- Application e Api do módulo Liturgy implementam a política de fonte na Fase 2.
- Web, PWA e mobile replicam a mesma semântica de origem e selo.
- Integrações externas convertem falhas em `Result<T>` com tipo de erro apropriado (ex.: falha externa), não exceções de controle.