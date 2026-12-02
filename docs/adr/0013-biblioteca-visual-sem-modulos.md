# ADR-0013: Biblioteca visual Liturg.UI.Razor sem acoplamento aos módulos

## Status

Aceito

## Contexto

A Fase 6 entrega `Liturg.UI.Razor` com identidade Pergaminho/Vigília, componentes reutilizáveis e telas compostas apenas com dados fictícios, sem chamadas HTTP. O `agents.md` proíbe projetos de UI de referenciar Infrastructure, EF Core ou SQL Server, mas permite compartilhar regras puras no SharedKernel (`ReadingScale`, `LiturgicalColor`).

Os módulos Liturgy, Rosary e Prayers já expõem DTOs em Application para a API. Vincular componentes Blazor diretamente a esses DTOs espalharia a camada Api/Application nos clientes e anteciparia o contrato da Fase 7.

## Decisão

- **`Liturg.UI.Razor`** referencia apenas **`Liturg.SharedKernel`** (escala de leitura e cor litúrgica do selo). Não referencia Domain, Application, Api nem Infrastructure dos módulos.
- **Modelos de apresentação** da biblioteca (`Liturg.UI.Razor.Models` ou equivalente) são records próprios da UI, preenchidos por parâmetro. Na Fase 7, `Liturg.Web` traduz o JSON da API para esses modelos.
- A **pré-visualização** em `Liturg.Web` na rota `/` compõe amostras fixas sem `HttpClient`. Rotas e cliente HTTP definitivos ficam na Fase 7.
- Ativos visuais (fontes, logo, heróis) são copiados do protótipo `first_version/` para `wwwroot/` da biblioteca, sem o nome "Oremus" em caminhos ou textos da solution (conforme ADR-0001).

## Consequências

- Testes bUnit exercitam componentes com modelos leves; integração HTTP permanece em `tests/Integration`.
- Duplicação intencional entre DTOs de API e modelos de tela até a Fase 7; o mapeamento fica concentrado no Web.
- `ClientUiBoundaryTests` continua válido: SharedKernel não é proibido.