# ADR-0001: Nome público LITURG e assinatura de compartilhamento

## Status

Aceito

## Contexto

O guia técnico (`agents.md`) nomeia o produto **LITURG**. O protótipo Android em `first_version/` usa a marca **Oremus** como wordmark e fecha textos compartilhados com `— Compartilhado via Oremus`. Antes de construir UI, PWA e fluxos de compartilhamento na solution .NET, é necessário fixar o nome visível e a assinatura.

## Decisão

- O **wordmark** e o nome exibido ao usuário serão **LITURG**.
- A **assinatura de compartilhamento** será `— Compartilhado via LITURG` (texto puro, com travessão como no protótipo).
- **Oremus** permanece restrito ao protótipo em `first_version/` e à documentação histórica (`IDENTIDADE_VISUAL.md` do protótipo), sem uso na solution `Liturg.slnx`.

## Consequências

- Manifesto PWA, títulos de página, folha de compartilhamento e metadados de loja devem usar LITURG.
- Componentes reutilizáveis em `Liturg.UI.Razor` recebem título por parâmetro ou constante centralizada; não gravam "Oremus" no markup.
- Fases 6 a 8 alinham identidade visual ao protótipo (paleta, tipografia) com a marca **LITURG**.