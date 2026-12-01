# ADR-0007: Tempo litúrgico aproximado apenas para o catálogo offline

## Status

Aceito

## Contexto

O protótipo Android em `first_version/` usa `detectLiturgicalSeason` em `FallbackLiturgyCatalog.kt` para rotular o título da celebração no modo offline (ex.: `Domingo • Tempo do Advento`) e definir a cor litúrgica do selo quando a API CNBB não está disponível. O calendário oficial da CNBB é mais rico (santos, solenidades, cores por celebração). A fonte ao vivo continua sendo a API pública.

## Decisão

- A função pura `ApproximateLiturgicalSeason.Detect(DateOnly)` no módulo Liturgy replica a tabela do protótipo:
  - **Advento** (Roxo): 29 de novembro a 24 de dezembro
  - **Natal** (Branco): 25 de dezembro a 12 de janeiro
  - **Quaresma** (Roxo): março inteiro ou abril até o dia 10
  - **Pascal** (Branco): 11 de abril a 24 de maio (inclusive)
  - **Tempo Comum** (Verde): demais datas
- Esta aproximação **não** substitui o lecionário oficial; aplica-se somente ao conteúdo embutido `FallbackLiturgyCatalog` e ao título quando a origem é catálogo.
- Respostas com origem **AoVivo** usam `LiturgicalColor.FromRaw` no campo `cor` da API, não o detector aproximado.

## Consequências

- Testes unitários travam bordas de calendário (29/11, 24–25/12, 12–13/01, 10–11/04, 24–25/05, um dia de Tempo Comum).
- Futuras melhorias de calendário exigem novo ADR ou extensão consciente; a API pública permanece primária online.