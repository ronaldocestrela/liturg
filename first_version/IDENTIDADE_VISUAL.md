# Identidade visual — Oremus

Documento extraído da primeira versão do app (`first_version/`). Descreve a marca, a paleta, a tipografia, a forma, os componentes e o tom visual que a interface já pratica.

Oremus é um aplicativo católico de liturgia diária, terços guiados e orações tradicionais. A interface trata o conteúdo como leitura sagrada: papel quente, vinho litúrgico, ouro antigo e ilustração de altar, em vez de um app utilitário frio.

Há dois modos nomeados nas preferências:

| Modo | Nome na interface | Atmosfera |
| --- | --- | --- |
| Claro | Pergaminho | Manuscrito iluminado, papel quente, tinta escura |
| Escuro | Vigília | Capela à luz de vela, fundo quase negro, texto de cera |
| Sistema | Sistema | Segue o tema do aparelho |

A paleta de marca vive em `app/src/main/java/com/example/ui/theme/Color.kt` e `Theme.kt`. O arquivo `res/values/colors.xml` ainda traz o roxo e o teal do template Android; esses valores não fazem parte da identidade.

---

## Marca

**Nome.** Oremus — “oremos”, em latim. Usado como wordmark, nome do app e assinatura de compartilhamento (“Compartilhado via Oremus”).

**Símbolo.** Cruz latina de ouro, centrada, cercada por um círculo de contas de terço. O traço da cruz é reto e sem serifa. As contas são discos iguais, mais densas na base, onde o pé da cruz toca o círculo. Fundo do ícone: vinho escuro `#5A1422` (`LiturgicalBurgundyDark`), o mesmo sólido de `ic_launcher_background.xml`.

**Arquivos.**

- `app/src/main/res/drawable/ic_oremus_logo.jpg` — marca completa, quadrada
- `app/src/main/res/mipmap-*/ic_launcher.png` — ícone adaptativo (foreground sobre `#5A1422`)

**Uso do símbolo.** Ouro sobre vinho. Manter margem generosa ao redor do círculo. Não recolorir a cruz para branco puro, não trocar o fundo por pergaminho claro sem redesenhar o contraste, e não distorcer o círculo de contas.

---

## Conceito

A leitura longa é o centro do produto. Títulos editoriais em serifa, corpo em sans geométrica, divisores com uma cruz pequena, e a primeira letra da Escritura em capitular bordô.

Três imagens de capa definem o mundo visual. Todas são pinturas realistas, quentes, com luz de vela ou vitral — nunca fotografia de estoque nem ilustração flat.

| Tela | Arquivo | Cena | Altura do banner |
| --- | --- | --- | --- |
| Liturgia | `img_liturgy_hero.jpg` | Vitral, Bíblia aberta sobre o altar, cálice e cruz | 308 dp |
| Terços | `img_rosary_hero.jpg` | Terço de madeira, lírios, vela e pergaminho | 296 dp |
| Orações | `img_prayers_hero.jpg` | Capela em arco de pedra, vela, oliveira e carta | 232 dp |

Sobre cada foto entra um véu vertical escuro, do vinho quase preto para o centro mais aberto e de volta ao escuro na base, para o texto claro permanecer legível:

| Tela | Topo | Meio | Base |
| --- | --- | --- | --- |
| Liturgia | `#190B0E` a 65% | `#1E1014` a 40% | `#1C0E11` a 91% |
| Terços | `#1C0E11` a 60% | `#1F130F` a 33% | `#1C0E11` a 91% |
| Orações | `#190D0A` a 60% | `#1C120E` a 40% | `#1C0E11` a 91% |

Texto sobre o véu, sempre o mesmo trio:

| Papel | Hex | Uso |
| --- | --- | --- |
| Ouro de kicker | `#EBD197` | Data, categoria, “Voltar para Hoje” |
| Marfim de título | `#FFFBF4` | Título da celebração e dos heróis |
| Marfim de corpo | `#EBE1D2` | Subtítulo do herói |
| Ícone sobre foto | `#FFF8EC` | Ajustes, atualizar |
| Badge “Hoje” | fundo `#EBD197` a 22%, texto `#FFF5DC` | Pílula do dia atual |

---

## Cor

### Pergaminho (tema claro)

Papel quente em quatro degraus. O fundo nunca é branco puro.

| Token | Hex | Papel |
| --- | --- | --- |
| `ParchmentSurfaceLow` | `#FDFBF6` | Cartão de leitura, barra de navegação, campo de busca |
| `ParchmentBackground` | `#FAF6EE` | Fundo da tela |
| `ParchmentSurface` | `#F5EFE3` | Superfície intermediária, meditação, aclamação |
| `ParchmentSurfaceHigh` | `#EBE2D0` | Variante de superfície, conta ainda não rezada |
| `DeepInk` | `#1F1A17` | Texto principal |
| `WarmMutedInk` | `#5D534A` | Texto secundário |
| `SoftParchmentOutline` | `#D8CEBC` | Contorno |
| `SubtleParchmentDivider` | `#E6DEC9` | Divisor e borda de cartão |

Acentos:

| Token | Hex | Papel no Material |
| --- | --- | --- |
| `LiturgicalBurgundy` | `#7A1C2E` | Primária — seleção, títulos de oração, capitular |
| `LiturgicalBurgundyDark` | `#5A1422` | Fundo do ícone |
| `BurgundyContainer` | `#F6DDE1` | Indicador da navegação, caixa do salmo |
| `OnBurgundyContainer` | `#420A16` | Texto sobre o container bordô |
| `AntiqueGold` | `#966F24` | Secundária — kickers, divisores, ícone de compartilhar |
| `AntiqueGoldBright` | `#C99B3B` | Botão principal sobre o herói do terço |
| `GoldContainer` | `#F4E6C5` | Atalho do terço do dia, pílula de mistério |
| `OnGoldContainer` | `#3A2906` | Texto sobre ouro |
| `LiturgicalGreen` | `#2B5B44` | Terciária — terços devocionais |
| `LiturgicalGreenContainer` | `#D6EAE0` | Container verde |
| `OnLiturgicalGreenContainer` | `#0E3020` | Texto sobre verde |
| Branco quente | `#FFFDF9` | Texto sobre primária, secundária e terciária |

### Vigília (tema escuro)

Mesma estrutura, invertida para luz de vela. Bordô, ouro e verde passam a tons claros sobre fundo de carvão.

| Token | Hex | Papel |
| --- | --- | --- |
| `VespersBackground` | `#14110F` | Fundo |
| `VespersSurfaceLow` | `#191512` | Superfície baixa |
| `VespersSurface` | `#1E1916` | Superfície |
| `VespersSurfaceHigh` | `#2B241F` | Superfície alta |
| `VespersOutline` | `#4B4036` | Contorno |
| Variante de contorno | `#332B24` | Divisor |
| `CandlelightText` | `#F4ECE0` | Texto principal |
| `CandlelightMuted` | `#C4B8A8` | Texto secundário |
| `VespersBurgundy` | `#E5A1AD` | Primária |
| `VespersOnBurgundy` | `#4D0C19` | Texto sobre primária |
| `VespersBurgundyContainer` | `#631827` | Container |
| `VespersOnBurgundyContainer` | `#FFD9DF` | Texto sobre container |
| `VespersGold` | `#E1BC6B` | Secundária |
| `VespersOnGold` | `#3E2C04` | Texto sobre ouro |
| `VespersGoldContainer` | `#594112` | Container ouro |
| `VespersOnGoldContainer` | `#FFE5AF` | Texto sobre container ouro |
| `VespersGreen` | `#91C9AC` | Terciária |
| `VespersOnGreen` | `#0A3823` | Texto sobre verde |
| `VespersGreenContainer` | `#1B4F37` | Container verde |
| `VespersOnGreenContainer` | `#BCEAD1` | Texto sobre container verde |

### Cores do tempo litúrgico

Usadas só no ponto de 10 dp do selo “Cor Litúrgica”. Não substituem a primária da interface.

| Tempo | Token | Hex |
| --- | --- | --- |
| Verde / Tempo Comum | `SeasonGreenBadge` | `#2A6647` |
| Roxo / Advento e Quaresma | `SeasonPurpleBadge` | `#5D347A` |
| Branco (e dourado na origem) | `SeasonWhiteBadge` | `#C59B38` |
| Vermelho | `SeasonRedBadge` | `#9F1D2C` |
| Rosa | `SeasonRoseBadge` | `#B55D77` |

O branco litúrgico é representado por ouro (`#C59B38`), para continuar visível sobre pergaminho e sobre foto escura.

### Papéis semânticos

| Intenção | Claro | Escuro |
| --- | --- | --- |
| Ação principal, item selecionado, título de oração | Bordô `#7A1C2E` | Rosa-vela `#E5A1AD` |
| Kicker, progresso, divisor sagrado, meditação | Ouro `#966F24` | Ouro-vela `#E1BC6B` |
| Terço devocional, acento terciário | Verde `#2B5B44` | Verde-vela `#91C9AC` |
| Leitura longa | Tinta `#1F1A17` sobre `#FDFBF6` | Cera `#F4ECE0` sobre `#1E1916` |
| Borda de cartão | `#E6DEC9`, 1 dp | `#332B24`, 1 dp |

---

## Tipografia

Duas famílias, com papéis fixos.

**Cormorant Garamond** — serifa de título. Display, headline e `titleLarge`. Também a capitular da Escritura. Arquivo: `res/font/cormorant_garamond.ttf`.

**Plus Jakarta Sans** — sans de interface e de leitura. Títulos médios e pequenos, corpo, rótulos, chips, botões e navegação. Arquivo: `res/font/plus_jakarta_sans.ttf`.

| Estilo | Família | Peso | Tamanho | Entrelinha | Espaçamento |
| --- | --- | --- | --- | --- | --- |
| displayLarge | Cormorant | Bold | 40 | 46 | −0.5 |
| displayMedium | Cormorant | Bold | 34 | 40 | −0.25 |
| displaySmall | Cormorant | SemiBold | 28 | 34 | 0 |
| headlineLarge | Cormorant | Bold | 28 | 34 | 0 |
| headlineMedium | Cormorant | Bold | 24 | 30 | 0 |
| headlineSmall | Cormorant | SemiBold | 21 | 27 | 0 |
| titleLarge | Cormorant | Bold | 22 | 28 | 0 |
| titleMedium | Jakarta | SemiBold | 16 | 22 | 0.1 |
| titleSmall | Jakarta | SemiBold | 14 | 20 | 0.1 |
| bodyLarge | Jakarta | Regular | 16 | 26 | 0.15 |
| bodyMedium | Jakarta | Regular | 14 | 22 | 0.15 |
| bodySmall | Jakarta | Regular | 12 | 18 | 0.25 |
| labelLarge | Jakarta | SemiBold | 14 | 20 | 0.2 |
| labelMedium | Jakarta | SemiBold | 12 | 16 | 0.4 |
| labelSmall | Jakarta | Medium | 11 | 14 | 0.5 |

Tamanhos em sp. A leitura longa aumenta o corpo acima do `bodyLarge`:

| Contexto | Corpo | Entrelinha | Escala do usuário |
| --- | --- | --- | --- |
| Escritura e orações da missa | 17 | 29 | × 0.92 / 1.0 / 1.15 / 1.3 |
| Terço e detalhe de oração | 18 | 30–31 | a mesma escala |

A capitular usa Cormorant Bold, cerca de 1,9× o corpo, na cor primária, só na primeira letra.

**Hierarquia de um bloco de leitura**

1. Kicker em caixa alta, `labelMedium`, cor primária ou ouro: `PRIMEIRA LEITURA • Jo 1,1-18`
2. Título em Cormorant, `headlineMedium` ou `displaySmall`, tinta ou bordô
3. Divisor com cruz
4. Corpo em Jakarta, entrelinha folgada
5. Opcional: título latino em itálico, ouro (`labelLarge`)

Kickers e rótulos de seção vão em caixa alta. Títulos de oração e de celebração ficam em caixa de frase, na serifa.

---

## Forma, espaço e elevação

Cantos grandes e contínuos. A interface evita o retângulo vivo e a sombra pesada.

| Token | Raio |
| --- | --- |
| extraSmall | 8 dp |
| small | 12 dp |
| medium | 18 dp |
| large | 24 dp |
| extraLarge | 32 dp (também pílulas) |

| Elemento | Forma |
| --- | --- |
| Cartão de leitura, atalho, oração, botão principal | large, 24 dp |
| Ícone em pastilha, caixa de aclamação, pílula de mistério | medium, 18 dp |
| Selo de cor, chip de categoria, badge “Hoje” | extraLarge, pílula |
| Botão do terço | large, altura 56 dp (52 dp na tela de conclusão) |
| Barra de progresso do terço | 3 dp de altura, cor ouro, trilha `surfaceVariant` |

**Espaço.** Margem horizontal de tela: 16 dp. Miolo do cartão de leitura: 22 dp. Detalhe de oração: 24×26 dp. Respiro entre cartões: 6–16 dp. Largura máxima do conteúdo: 720 dp (680 dp no player e no detalhe). Abaixo de 600 dp de largura, navegação inferior; a partir daí, trilho lateral.

**Elevação.** Quase plana. Cartão de leitura: 1 dp. Barra inferior e barra de ação do terço: elevação tonal 2 dp. Separação vem da borda de 1 dp (`outlineVariant`) e da diferença entre `#FAF6EE` e `#FDFBF6`, não da sombra.

**Divisor sagrado.** Linha fina de ouro a 55% de opacidade, 1,2 dp, interrompida no centro por uma cruz latina (haste 14 dp, travessa 10 dp, traço 1,6 dp). É o único ornamento desenhado na interface, além do logo e das contas do terço.

---

## Componentes

**Selo litúrgico.** Pílula com ponto colorido de 10 dp e o texto “Cor Litúrgica: {cor}”. Sobre foto, fundo preto a 45% e texto `#FFFBF2`. Sobre pergaminho, fundo `surfaceContainerHigh` e texto da superfície.

**Badge sobre foto.** Pílula preta a 36% com texto ouro `#F3E2BC` (“CNBB • Atualizado”, “Modo offline”). No terço, a pílula “Mistérios de Hoje” usa bordô `#7A1C2E` a 80% e texto `#FFF5DF`.

**Cartão de leitura.** Fundo da superfície mais clara, borda 1 dp, raio 24 dp, título em serifa, divisor com cruz, corpo com entrelinha larga.

**Aclamação.** Bloco interno em `surfaceContainer`, raio 18 dp. O convite (“Palavra do Senhor.”) em texto secundário; a resposta (“Graças a Deus.”) em `titleMedium` na cor primária. Ambos precedidos de travessão.

**Atalho e cartão de destaque.** Fundo do container de ouro a 45–65%, borda ouro a 25–30%. Pastilha primária de 44 dp com ícone. Kicker em caixa alta na primária; título em `titleLarge`.

**Cartão de lista.** Mesma casca do cartão de leitura, padding 16–18 dp. Kicker ouro, título serifa, seta primária à direita. Pastilha de ícone 48 dp quando há símbolo de categoria.

**Chip de filtro.** Selecionado: fundo primário, texto sobre primária. Repouso: superfície clara, borda `outlineVariant`.

**Botão principal sobre herói.** Fundo `#C99B3B`, texto `#1F1405`, raio 24 dp. É o único botão de ouro sólido; no restante da interface o botão preenchido usa a primária.

**Botão de ação do terço.** Preenchido, primária, 56 dp, rótulo `titleMedium` mais seta. O voltar é só ícone, contornado, na mesma altura.

**Contas do terço.** Arco de 11 contas. A conta grande (Pai-Nosso) e a conta atual levam aro de ouro. A atual é bordô, com halo radial de ouro. As já rezadas são ouro; as seguintes, contorno a 72%. Um brilho especular no canto superior esquerdo sugere madeira ou pérola. Cinco pílulas acima do arco marcam as dezenas: atual alongada em bordô (28×10), concluída em ouro, futura em `surfaceVariant`.

**Conclusão do terço.** Pastilha de 84 dp no container de ouro, ícone de 48 dp. Título `displaySmall` na primária, subtítulo ouro, corpo secundário centralizado.

**Busca.** Campo raio 24 dp, fundo da superfície clara, borda `outlineVariant`, foco na primária, ícone de busca em ouro.

**Estados vazios.** Ícone ouro de 44 dp, título `titleLarge`, subtítulo `bodyMedium` secundário, centralizados.

**Ajustes.** Bottom sheet na superfície mais clara, título `headlineSmall`. Tamanho de texto em quatro chips (Pequeno 0,92, Normal 1,0, Grande 1,15, Extra 1,3). Aparência em controle segmentado: Sistema, Pergaminho, Vigília.

---

## Iconografia

Material Icons, preenchido no item ativo e no traço principal, contorno no item inativo. Traço padrão do sistema, sem ícones customizados além do logo, do divisor e das contas.

| Destino ou ação | Ícone |
| --- | --- |
| Liturgia | `MenuBook` |
| Terços | `AutoAwesome` |
| Orações | `VolunteerActivism` |
| Terço mariano / devocional | `Favorite`, `Shield` |
| Meditação | `AutoStories` (contorno) |
| Ajustes | `Tune` |
| Compartilhar | `Share`, tinta ouro |
| Dia anterior / próxima conta | setas automáticas |
| Busca | `Search`; vazio: `SearchOff` |
| Conclusão | `CheckCircle` |

Navegação: ícone e rótulo selecionados na primária, indicador no container primário, inativos em `onSurfaceVariant`. Rótulo `labelMedium` na barra inferior e `labelSmall` no trilho.

---

## Movimento

Transições curtas de opacidade ao trocar a leitura ou a conta (`fadeIn` com `fadeOut`). A conta atual pulsa em mola suave entre 1,0 e 1,15. Não há deslize lateral de página, parallax nem animação decorativa. O retorno tátil nas contas é uma preferência do produto, desligável.

---

## Voz visual

Português do Brasil, tratamento de oração (Senhor, vós). Rótulos curtos e diretos: Liturgia, Terços, Orações, Hoje, Ontem, Amanhã. Kickers editoriais em caixa alta com ponto médio: `TERÇO DE HOJE • SEGUNDA E SÁBADO`.

O latim aparece como título itálico secundário, nunca como interface. A assinatura de compartilhamento fecha com travessão: “— Compartilhado via Oremus”.

O tom é sóbrio e hospitaleiro. Evita urgência de marketing, gradientes chamativos, emoji e excesso de caixa alta fora dos kickers.

---

## O que manter

- Fundo pergaminho `#FAF6EE` ou vigília `#14110F`. Branco `#FFFFFF` e preto puro não são superfícies.
- Bordô como ação, ouro como ornamento, verde só como terceiro acento.
- Cormorant nos títulos, Jakarta no corpo e na interface.
- Cantos de 18–32 dp, borda de 1 dp, sombra quase nenhuma.
- Heróis pictóricos com véu escuro e texto marfim/ouro.
- Cruz e contas como únicos ornamentos.

## O que ficar de fora

- Roxo `#6200EE` e teal `#03DAC5` de `colors.xml`.
- Gradientes de marca fora do véu do herói e do halo da conta.
- Ícones duotone, ilustração flat ou fotografia sem o tratamento de pintura.
- Cantos de 4 dp, cartões muito elevados, tipografia única para título e corpo.
