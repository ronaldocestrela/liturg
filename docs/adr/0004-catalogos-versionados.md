# ADR-0004: Catálogos offline como conteúdo versionado no repositório

## Status

Aceito

## Contexto

Terços, orações e liturgia de fallback no protótipo vivem em objetos Kotlin (`FallbackLiturgyCatalog`, `RosaryCatalog`, `PrayersCatalog`). O texto sagrado não deve ficar espalhado em serviços de UI nem duplicado sem controle de versão.

## Decisão

- Os catálogos de **liturgia offline**, **roteiros de terço** (incluindo mistérios) e **orações tradicionais** são **conteúdo versionado no repositório**, consumido pela camada de domínio/aplicação, não por componentes Razor ou ViewModels.
- O formato concreto (JSON embutido, recursos `.resx`, arquivos em pasta `Content/` etc.) será escolhido na fase que portar cada catálogo (Fases 2 a 4), desde que o consumo permaneça atrás de portas de repositório/catálogo no domínio.
- Serviços de UI **não** contêm blocos longos de texto litúrgico.

## Consequências

- Revisões de texto litúrgico aparecem em PRs explícitos sobre catálogo.
- Mobile e Web carregam o mesmo conteúdo embutido no cliente para offline; o servidor pode expor APIs que leem o mesmo material versionado no módulo correspondente.
- Testes de caracterização podem travar ids e trechos essenciais ao portar do protótipo.