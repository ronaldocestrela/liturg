# ADR-0055: Módulo `Liturg.Modules.Audio`, abstração TTS (ElevenLabs), normalizador litúrgico e cache determinístico

## Status

Aceito (complementa [ADR-0001](0001-padrao-result-e-problem-details.md), [ADR-0002](0002-monolito-modular.md), [ADR-0005](0005-clientes-somente-http.md) e [ADR-0052](0052-modulo-bible-canon-compartilhado-e-ingestao-cli.md))

## Contexto

O LITURG passará a oferecer narração em áudio de alta naturalidade (TTS) como recurso exclusivo para assinantes ativos, cobrindo dois domínios de leitura sagrada:

1. **Liturgia da Palavra** (`FirstReading`, `Psalm`, `SecondReading` quando houver e `Gospel`), reproduzida como playlist contínua por data litúrgica (`DateKey`);
2. **Desafio da Bíblia em 1 Ano** (1.301 capítulos canônicos), com 1 faixa por capítulo reproduzida em sequência para os capítulos do dia no cronograma do usuário.

Tanto a Liturgia Diária quanto os capítulos canônicos da Bíblia são idênticos para todos os usuários. Sintetizar áudio repetidamente por requisição desperdiçaria créditos do provedor TTS e aumentaria a latência. Além disso, o texto bruto (abreviações como `Gn`, `1Cor`, `Sl`, números de versículos embutidos e refrões de salmos) precisa de normalização específica para uma leitura sóbria e natural em Português do Brasil.

## Decisão

1. **Novo módulo backend `Liturg.Modules.Audio` (9º módulo do monólito modular):**
   - Criar quatro projetos em `src/Modules/Audio/`:
     - `Liturg.Modules.Audio.Domain` (referencia apenas `Liturg.SharedKernel`; define `AudioModule.SchemaName = "audio"` e os contratos puros de domínio);
     - `Liturg.Modules.Audio.Application` (referencia `Liturg.SharedKernel` e `Liturg.Modules.Audio.Domain`; orquestra casos de uso retornando `Result<T>`);
     - `Liturg.Modules.Audio.Infrastructure` (persistência SQL Server no schema dedicado `audio`, adaptadores ElevenLabs/MinIO e composição de DI);
     - `Liturg.Modules.Audio.Api` (Minimal APIs sob `/api/v1/audio/*`, sem referenciar EF Core nem `Infrastructure`).
   - Registrar os quatro projetos na `Liturg.slnx`, habilitar `<GenerateDocumentationFile>true</GenerateDocumentationFile>` em `Directory.Build.props` e proteger suas fronteiras em `ModuleStructureAndIsolationTests`, `ContractsAndPackagingGuardTests` e `ClientUiBoundaryTests`.
2. **Abstração de motor TTS (`ITextToSpeechProvider`) e provedor ElevenLabs:**
   - O domínio e a aplicação dependem exclusivamente da interface `ITextToSpeechProvider`, mantendo o adaptador HTTP concreto do **ElevenLabs** encapsulado em `Liturg.Modules.Audio.Infrastructure`.
   - Utilizar **1 voz principal única** (serena e litúrgica) e formato **MP3 mono 64–96 kbps** (`mp3_44100_64` como padrão), garantindo compatibilidade universal em iOS, Android, Safari e Chrome com baixo consumo de banda e armazenamento (~0,5–0,7 MB/min; toda a Bíblia em ~2,5–3 GB).
   - Adotar `eleven_multilingual_v2` como `ModelId` padrão pela naturalidade em Português do Brasil, mantendo `ModelId` configurável via variável de ambiente para permitir avaliação comparativa com `eleven_flash_v2_5` antes de congelar a voz definitiva em produção.
3. **Escopo narrado e normalizador puro (`LiturgicalTextNormalizer`):**
   - Na Liturgia Diária, narrar apenas a **Liturgia da Palavra** (`FirstReading`, `Psalm`, `SecondReading?`, `Gospel`), reduzindo ~30–40% do volume de caracteres em relação às orações e meditação.
   - Implementar `LiturgicalTextNormalizer` no `Domain` para:
     - Montar cabeçalhos falados naturais na Bíblia (ex.: *"Livro do Gênesis, capítulo 1."*), remover números de versículos embutidos e ajustar pontuação/quebras de linha;
     - Expandir abreviações de referências bíblicas dos 73 livros na Liturgia da Palavra, anunciar cada seção e estruturar o Salmo Responsorial com seu refrão.
4. **Chave de cache determinística global:**
   - Persistir metadados na entidade `AudioTrack` (schema `audio`) com índice único composto por `(ResourceKey, ContentHash, VoiceId, ModelId, NormalizerVersion)`, onde `ContentHash` é o SHA-256 determinístico do texto normalizado combinado aos parâmetros de síntese.
   - Cada faixa é sintetizada uma única vez e reutilizada globalmente por todos os assinantes; alterações na voz, no modelo ou na versão do normalizador invalidam seletivamente a chave sem corromper faixas anteriores.

## Consequências

- **Independência de fornecedor:** trocar o provedor TTS ou alternar entre `eleven_multilingual_v2` e `eleven_flash_v2_5` exige apenas configuração ou novo adaptador em `Infrastructure`, sem tocar `Domain` ou `Application`.
- **Reuso máximo de créditos:** o cache determinístico compartilhado elimina sínteses redundantes para a Liturgia Diária e para os 1.301 capítulos bíblicos.
- **Isolamento arquitetural preservado:** clientes Blazor/MAUI permanecem totalmente desacoplados de `Liturg.Modules.Audio.Infrastructure`, EF Core e credenciais de terceiros.
