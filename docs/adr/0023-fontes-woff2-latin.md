# ADR-0023: Fontes WOFF2 latinas auto-hospedadas no PWA

## Status

Aceito

## Contexto

O roteiro de desempenho do PWA (Fase 7) pede menos bytes no primeiro texto sem trocar as famílias **Cormorant Garamond** e **Plus Jakarta Sans** (`agents.md`). Os TTF em `Liturg.UI.Razor/wwwroot/fonts` eram estáticos (Regular/Light, ~106 KB no total), enquanto o CSS declara `font-weight` 400–700; o navegador não sintetiza negrito quando o `@font-face` usa faixa de peso e o arquivo é estático, então títulos em 600/700 não tinham o contorno editorial previsto.

O PWA é offline-first (ADR-0015): fontes não podem depender de `fonts.gstatic.com` em runtime. O pré-cache da casca deve usar URLs com fingerprint (`MapStaticAssets`), como o CSS. O MAUI reutiliza o mesmo `liturg.css` via BlazorWebView.

## Decisão

- Dois arquivos **WOFF2** variáveis, subset **latin**, licenciados sob **OFL** (Google Fonts), versionados em `wwwroot/fonts/`:
  - `plus_jakarta_sans.woff2` (~27 KB)
  - `cormorant_garamond.woff2` (~38 KB)
- `@font-face` em `liturg.css` apontam para `format("woff2")`, `font-weight: 400 700`, `font-display: swap`. Cormorant deixa de declarar `100 700` (o eixo da variável começa em 300).
- **Preload** apenas da Plus Jakarta no HTML do host (`App.razor`), via `@Assets` e `type="font/woff2"`, para o shell estático e o corpo. Cormorant carrega com o CSS quando os títulos aparecem.
- **`ShellPrecache`** trata os WOFF2 como rótulos fingerprinted (mesmo padrão de `liturg.css`), não como rotas fixas `.ttf`.
- Itálico de refrão e latim permanece **sintético** (`font-style: normal` no `@font-face`); não há arquivo italic separado nesta fase.

## Consequências

- Soma dos WOFF2 (~65 KB) fica abaixo dos TTF legados (~106 KB). Títulos SemiBold/Bold usam o eixo variável real.
- Testes UI (`LiturgPwaFontAssetTests`), unitários de pré-cache e contrato HTML do host validam WOFF2, ausência de `.ttf` e dois preloads manuais (fonte + herói AVIF).
- `tools/ExportPwaAssets/export_fonts.py` reproduz os binários a partir das URLs latinas documentadas; `OFL.txt` acompanha a pasta `fonts/`.
- ADR-0013 (ativos na biblioteca visual), ADR-0014 (shell sem prerender) e ADR-0015 (pré-cache da casca) permanecem vigentes.