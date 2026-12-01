package com.example.data.content

import com.example.data.model.BeadKind
import com.example.data.model.MysterySet
import com.example.data.model.RosaryMystery
import com.example.data.model.RosaryStep
import com.example.data.model.RosaryType
import java.util.Calendar

object RosaryCatalog {

    const val SINAL_DA_CRUZ =
        "Pelo sinal da Santa Cruz, livrai-nos, Deus, Nosso Senhor, dos nossos inimigos.\n\n" +
            "Em nome do Pai e do Filho e do Espírito Santo. Amém."

    const val OFERECIMENTO_TERCO =
        "Divino Jesus, nós Vos oferecemos este Terço que vamos rezar, meditando nos mistérios da nossa Redenção. " +
            "Concedei-nos, por intercessão da Virgem Maria, Mãe de Deus e nossa Mãe, as virtudes que nos são necessárias para bem rezá-lo e a graça de ganharmos as indulgências desta santa devoção."

    const val CREIO =
        "Creio em Deus Pai todo-poderoso, Criador do céu e da terra; e em Jesus Cristo, seu único Filho, nosso Senhor, " +
            "que foi concebido pelo poder do Espírito Santo; nasceu da Virgem Maria; padeceu sob Pôncio Pilatos, foi crucificado, morto e sepultado; " +
            "desceu à mansão dos mortos; ressuscitou ao terceiro dia; subiu aos céus; está sentado à direita de Deus Pai todo-poderoso, " +
            "donde há de vir a julgar os vivos e os mortos.\n\n" +
            "Creio no Espírito Santo; na Santa Igreja Católica; na comunhão dos santos; na remissão dos pecados; na ressurreição da carne; na vida eterna. Amém."

    const val PAI_NOSSO =
        "Pai nosso que estais nos céus, santificado seja o vosso nome; venha a nós o vosso reino; " +
            "seja feita a vossa vontade, assim na terra como no céu.\n\n" +
            "O pão nosso de cada dia nos dai hoje; perdoai-nos as nossas ofensas, assim como nós perdoamos a quem nos tem ofendido; " +
            "e não nos deixeis cair em tentação, mas livrai-nos do mal. Amém."

    const val AVE_MARIA =
        "Ave Maria, cheia de graça, o Senhor é convosco; bendita sois vós entre as mulheres, " +
            "e bendito é o fruto do vosso ventre, Jesus.\n\n" +
            "Santa Maria, Mãe de Deus, rogai por nós, pecadores, agora e na hora da nossa morte. Amém."

    const val GLORIA =
        "Glória ao Pai, ao Filho e ao Espírito Santo.\n" +
            "Como era no princípio, agora e sempre. Amém."

    const val JACULATORIA_FATIMA =
        "Ó meu Jesus, perdoai-nos, livrai-nos do fogo do inferno; levai as almas todas para o céu e socorrei principalmente as que mais precisarem."

    const val AGRADECIMENTO =
        "Infinitas graças vos damos, Soberana Rainha, pelos benefícios que todos os dias recebemos de vossas mãos liberais. " +
            "Dignai-vos agora e para sempre tomar-nos debaixo do vosso poderoso amparo e, para mais vos obrigar, vos saudamos com uma Salve Rainha:"

    const val SALVE_RAINHA =
        "Salve, Rainha, Mãe de misericórdia, vida, doçura e esperança nossa, salve! " +
            "A vós bradamos, os degredados filhos de Eva; a vós suspiramos, gemendo e chorando neste vale de lágrimas.\n\n" +
            "Eia, pois, advogada nossa, esses vossos olhos misericordiosos a nós volvei; e depois deste desterro, mostrai-nos Jesus, bendito fruto do vosso ventre.\n\n" +
            "Ó clemente, ó piedosa, ó doce sempre Virgem Maria.\n\n" +
            "V. Rogai por nós, Santa Mãe de Deus.\n" +
            "R. Para que sejamos dignos das promessas de Cristo. Amém."

    // Terço da Divina Misericórdia
    const val MISERICORDIA_ETERNO_PAI =
        "Eterno Pai, eu Vos ofereço o Corpo e o Sangue, a Alma e a Divindade de Vosso diletíssimo Filho, " +
            "Nosso Senhor Jesus Cristo, em expiação dos nossos pecados e dos do mundo inteiro."

    const val MISERICORDIA_PAIXAO =
        "Pela Sua dolorosa Paixão, tende misericórdia de nós e do mundo inteiro."

    const val MISERICORDIA_TRISAGIO =
        "Deus Santo, Deus Forte, Deus Imortal, tende piedade de nós e do mundo inteiro. (Rezar 3 vezes)\n\n" +
            "Ó Sangue e Água que jorrastes do Coração de Jesus como fonte de misericórdia para nós, eu confio em Vós!\n\n" +
            "Jesus, eu confio em Vós!"

    // Terço de São José
    const val SAO_JOSE_CONTA_GRANDE =
        "Meu glorioso São José, nas vossas maiores aflições e tribulações, não vos valeu o anjo do Senhor? Valei-me, São José!"

    const val SAO_JOSE_CONTA_PEQUENA =
        "São José, valei-me!"

    const val SAO_JOSE_ORACAO_FINAL =
        "A vós, São José, recorremos em nossa tribulação e, depois de ter implorado o auxílio de vossa santíssima Esposa, " +
            "cheios de confiança solicitamos também o vosso patrocínio.\n\n" +
            "Por esse laço sagrado de caridade que vos uniu à Virgem Imaculada Mãe de Deus, e pelo amor paternal que tivestes ao Menino Jesus, " +
            "ardentemente vos suplicamos que lanceis um olhar benigno sobre a herança que Jesus Cristo conquistou com o seu Sangue, " +
            "e nos socorrais em nossas necessidades com o vosso auxílio e poder. Amém."

    fun todayMysterySet(calendar: Calendar = Calendar.getInstance()): MysterySet {
        return when (calendar.get(Calendar.DAY_OF_WEEK)) {
            Calendar.MONDAY, Calendar.SATURDAY -> MysterySet.GOZOSOS
            Calendar.TUESDAY, Calendar.FRIDAY -> MysterySet.DOLOROSOS
            Calendar.WEDNESDAY, Calendar.SUNDAY -> MysterySet.GLORIOSOS
            Calendar.THURSDAY -> MysterySet.LUMINOSOS
            else -> MysterySet.GOZOSOS
        }
    }

    fun mysteriesFor(set: MysterySet): List<RosaryMystery> = when (set) {
        MysterySet.GOZOSOS -> listOf(
            RosaryMystery(
                1,
                "A Anunciação do Anjo a Maria",
                "Lc 1, 26-38",
                "Humildade e Docilidade à vontade de Deus",
                "Contemplemos o Arcanjo Gabriel anunciando a Maria que ela conceberá o Salvador. Com o seu 'Faça-se em mim segundo a vossa palavra', Maria abre as portas do mundo à graça."
            ),
            RosaryMystery(
                2,
                "A Visitação de Maria a Santa Isabel",
                "Lc 1, 39-56",
                "Caridade fraterna e serviço solícito",
                "Maria põe-se a caminho apressadamente para servir sua prima Isabel. Ao som da sua saudação, João Batista estremece de alegria e Maria entoa o cântico do Magnificat."
            ),
            RosaryMystery(
                3,
                "O Nascimento de Jesus em Belém",
                "Lc 2, 1-20",
                "Pobreza de espírito e desprendimento",
                "Na simplicidade de uma gruta em Belém, o Verbo de Deus nasce envolto em faixas e deitado numa manjedoura. Os anjos cantam glória a Deus e paz aos homens por Ele amados."
            ),
            RosaryMystery(
                4,
                "A Apresentação do Menino Jesus no Templo",
                "Lc 2, 22-35",
                "Obediência e pureza de coração",
                "José e Maria apresentam o Menino Jesus ao Senhor no Templo de Jerusalém. O velho Simeão reconhece Nele a Luz para iluminar as nações e a glória do povo de Israel."
            ),
            RosaryMystery(
                5,
                "O Encontro do Menino Jesus no Templo",
                "Lc 2, 41-52",
                "Busca fiel de Jesus em todas as coisas",
                "Após três dias de angustiada procura, Maria e José reencontram Jesus sentado entre os doutores da Lei, ocupado nas coisas do Pai, e Ele desce com eles para Nazaré."
            )
        )

        MysterySet.DOLOROSOS -> listOf(
            RosaryMystery(
                1,
                "A Agonia de Jesus no Horto das Oliveiras",
                "Mt 26, 36-46",
                "Contrição pelos pecados e abandono em Deus",
                "No Getsêmani, Jesus reza em profunda angústia até suar sangue, aceitando o cálice da Paixão: 'Pai, não se faça a minha vontade, mas a Tua'."
            ),
            RosaryMystery(
                2,
                "A Flagelação de Jesus atado à coluna",
                "Jo 19, 1",
                "Mortificação e pureza dos sentidos",
                "O Inocente entrega seu corpo aos açoites cruéis para curar nossas feridas e resgatar-nos da escravidão do pecado."
            ),
            RosaryMystery(
                3,
                "A Coroação de Espinhos",
                "Mt 27, 27-31",
                "Humildade diante das humilhações",
                "Os soldados tecem uma coroa de espinhos e zombam do Rei do universo. Jesus acolhe em silêncio a dor e o escárnio com mansidão infinita."
            ),
            RosaryMystery(
                4,
                "Jesus carrega a Cruz a caminho do Calvário",
                "Jo 19, 17",
                "Paciência nas provações cotidianas",
                "Ferido e exausto, o Senhor abraça o madeiro da Cruz e caminha para o Gólgota, encontrando o olhar fiel de Sua Mãe e a ajuda de Simão de Cirene."
            ),
            RosaryMystery(
                5,
                "A Crucifixão e Morte de Nosso Senhor",
                "Lc 23, 33-46",
                "Amor redentor, perdão e salvação das almas",
                "Elevado na Cruz, Jesus perdoa os seus algozes, entrega-nos Maria por Mãe e confia Seu espírito ao Pai, consumando a obra da nossa redenção."
            )
        )

        MysterySet.GLORIOSOS -> listOf(
            RosaryMystery(
                1,
                "A Ressurreição de Nosso Senhor Jesus Cristo",
                "Mc 16, 1-8",
                "Fé viva e esperança inabalável",
                "Na aurora do primeiro dia da semana, Cristo vence definitivamente a morte e o pecado, enchendo a criação de vida nova e luz pascal."
            ),
            RosaryMystery(
                2,
                "A Ascensão de Jesus aos Céus",
                "At 1, 6-11",
                "Desejo do Céu e ardor missionário",
                "Quarenta dias após a Ressurreição, Jesus eleva-se à direita do Pai, enviando os discípulos a anunciar o Evangelho a toda a terra."
            ),
            RosaryMystery(
                3,
                "A Vinda do Espírito Santo sobre os Apóstolos",
                "At 2, 1-13",
                "Sabedoria, fortaleza e amor divino",
                "Reunidos em oração com Maria no Cenáculo, os Apóstolos recebem o Espírito Santo em línguas de fogo e saem corajosamente para testemunhar Cristo."
            ),
            RosaryMystery(
                4,
                "A Assunção de Nossa Senhora aos Céus",
                "Ap 12, 1",
                "Graça de uma boa morte e devoção filial a Maria",
                "Terminado o curso da sua vida terrena, a Imaculada Mãe de Deus é elevada em corpo e alma à glória celeste, sinal de consolação e esperança para a Igreja."
            ),
            RosaryMystery(
                5,
                "A Coroação de Maria como Rainha do Céu e da Terra",
                "Ap 12, 1; Jt 15, 9",
                "Perseverança final e confiança na intercessão de Maria",
                "A Santíssima Trindade coroa Maria como Rainha dos Anjos e dos Santos, nossa advogada e mãe solícita junto ao trono da graça."
            )
        )

        MysterySet.LUMINOSOS -> listOf(
            RosaryMystery(
                1,
                "O Batismo de Jesus no rio Jordão",
                "Mt 3, 13-17",
                "Fidelidade às promessas do nosso Batismo",
                "Ao descer às águas do Jordão, os céus se abrem, o Espírito desce como pomba e o Pai proclama: 'Este é o meu Filho amado, no qual eu pus o meu agrado'."
            ),
            RosaryMystery(
                2,
                "A Autorrevelação de Jesus nas Bodas de Caná",
                "Jo 2, 1-12",
                "Confiança em Deus pela intercessão de Maria",
                "Atendendo ao pedido atento de Maria, Jesus transforma a água em vinho novo, inaugurando os sinais do Reino e ensinando-nos: 'Fazei tudo o que Ele vos disser'."
            ),
            RosaryMystery(
                3,
                "O Anúncio do Reino de Deus e o Convite à Conversão",
                "Mc 1, 14-15",
                "Conversão sincera e acolhida do Evangelho",
                "Jesus percorre a Galileia proclamando a proximidade do Reino, curando os enfermos e perdoando os pecadores com infinita misericórdia."
            ),
            RosaryMystery(
                4,
                "A Transfiguração de Jesus no Monte Tabor",
                "Lc 9, 28-36",
                "Vida de oração e contemplação da glória de Cristo",
                "Diante de Pedro, Tiago e João, o rosto de Jesus resplandece como o sol e o Pai nos convida a escutar o Seu Filho amado antes da subida à Cruz."
            ),
            RosaryMystery(
                5,
                "A Instituição da Santíssima Eucaristia",
                "Mt 26, 26-29",
                "Amor ardente à Santa Missa e à Eucaristia",
                "Na Última Ceia, Jesus entrega-Se sob as espécies do pão e do vinho como alimento de vida eterna, permanecendo conosco até o fim dos tempos."
            )
        )
    }

    fun buildSteps(rosaryType: RosaryType, mysterySet: MysterySet): List<RosaryStep> {
        return when (rosaryType) {
            RosaryType.SANTO_TERCO -> buildHolyRosarySteps(mysterySet)
            RosaryType.DIVINA_MISERICORDIA -> buildDivineMercySteps()
            RosaryType.SAO_JOSE -> buildSaintJosephSteps()
        }
    }

    private fun buildHolyRosarySteps(mysterySet: MysterySet): List<RosaryStep> {
        val steps = mutableListOf<RosaryStep>()
        var idx = 0

        fun addStep(
            section: String,
            title: String,
            text: String,
            kind: BeadKind,
            decade: Int,
            aveIndex: Int = 0,
            mystery: RosaryMystery? = null
        ) {
            steps += RosaryStep(
                index = idx++,
                sectionLabel = section,
                prayerTitle = title,
                prayerText = text,
                beadKind = kind,
                decadeNumber = decade,
                aveIndexInDecade = aveIndex,
                mystery = mystery
            )
        }

        // Introdução
        addStep("Início", "Sinal da Cruz e Oferecimento", "$SINAL_DA_CRUZ\n\n$OFERECIMENTO_TERCO", BeadKind.INTRO_CROSS, 0)
        addStep("Início • Cruz", "Creio (Símbolo dos Apóstolos)", CREIO, BeadKind.INTRO_CROSS, 0)
        addStep("Início • 1ª Conta Grande", "Pai-Nosso", PAI_NOSSO, BeadKind.INTRO_BEAD, 0)
        addStep("Início • 1ª Ave-Maria", "Em honra a Deus Pai (Fé)", AVE_MARIA, BeadKind.INTRO_BEAD, 0, 1)
        addStep("Início • 2ª Ave-Maria", "Em honra a Deus Filho (Esperança)", AVE_MARIA, BeadKind.INTRO_BEAD, 0, 2)
        addStep("Início • 3ª Ave-Maria", "Em honra ao Espírito Santo (Caridade)", AVE_MARIA, BeadKind.INTRO_BEAD, 0, 3)
        addStep("Início", "Glória ao Pai", GLORIA, BeadKind.INTRO_BEAD, 0)

        // 5 Mistérios
        val mysteries = mysteriesFor(mysterySet)
        mysteries.forEach { mystery ->
            val decadeLabel = "${mystery.number}º Mistério ${mysterySet.shortTitle.dropLast(1)}o"
                .replace("Gozosoo", "Gozoso")
                .replace("Dolorosoo", "Doloroso")
                .replace("Gloriosoo", "Glorioso")
                .replace("Luminosoo", "Luminoso")

            addStep(
                section = decadeLabel,
                title = "${mystery.number}º Mistério: ${mystery.title}",
                text = "${mystery.meditation}\n\nReferência Bíblica: ${mystery.scriptureRef}\nFruto do Mistério: ${mystery.fruit}",
                kind = BeadKind.MYSTERY_ANNOUNCE,
                decade = mystery.number,
                aveIndex = 0,
                mystery = mystery
            )
            addStep(
                section = "$decadeLabel • Pai-Nosso",
                title = "Pai-Nosso",
                text = PAI_NOSSO,
                kind = BeadKind.DECADE_PATER,
                decade = mystery.number,
                aveIndex = 0,
                mystery = mystery
            )
            for (ave in 1..10) {
                addStep(
                    section = "$decadeLabel • Ave-Maria $ave de 10",
                    title = "Ave-Maria ($ave/10)",
                    text = AVE_MARIA,
                    kind = BeadKind.DECADE_AVE,
                    decade = mystery.number,
                    aveIndex = ave,
                    mystery = mystery
                )
            }
            addStep(
                section = "$decadeLabel • Encerramento",
                title = "Glória ao Pai e Ó Meu Jesus",
                text = "$GLORIA\n\n$JACULATORIA_FATIMA",
                kind = BeadKind.DECADE_GLORY,
                decade = mystery.number,
                aveIndex = 10,
                mystery = mystery
            )
        }

        // Encerramento
        addStep("Encerramento", "Agradecimento e Salve Rainha", "$AGRADECIMENTO\n\n$SALVE_RAINHA", BeadKind.CLOSING, 6)
        return steps
    }

    private fun buildDivineMercySteps(): List<RosaryStep> {
        val steps = mutableListOf<RosaryStep>()
        var idx = 0

        fun addStep(section: String, title: String, text: String, kind: BeadKind, decade: Int, ave: Int = 0) {
            steps += RosaryStep(idx++, section, title, text, kind, decade, ave, null)
        }

        addStep("Início", "Sinal da Cruz", SINAL_DA_CRUZ, BeadKind.INTRO_CROSS, 0)
        addStep("Início • 1ª Conta", "Pai-Nosso", PAI_NOSSO, BeadKind.INTRO_BEAD, 0, 1)
        addStep("Início • 2ª Conta", "Ave-Maria", AVE_MARIA, BeadKind.INTRO_BEAD, 0, 2)
        addStep("Início • 3ª Conta", "Creio (Símbolo dos Apóstolos)", CREIO, BeadKind.INTRO_BEAD, 0, 3)

        val intentions = listOf(
            "Oferecemos esta dezena pela conversão dos pecadores e pela paz no mundo.",
            "Oferecemos esta dezena pelos enfermos, aflitos e agonizantes.",
            "Oferecemos esta dezena pela Santa Igreja, pelo Papa, bispos e sacerdotes.",
            "Oferecemos esta dezena pelas famílias e pelos jovens.",
            "Oferecemos esta dezena pelas almas do Purgatório e em ação de graças."
        )

        for (decade in 1..5) {
            addStep(
                section = "${decade}ª Dezena • Conta Grande",
                title = "Eterno Pai",
                text = "$MISERICORDIA_ETERNO_PAI\n\nIntenção: ${intentions[decade - 1]}",
                kind = BeadKind.DECADE_PATER,
                decade = decade,
                ave = 0
            )
            for (bead in 1..10) {
                addStep(
                    section = "${decade}ª Dezena • Conta $bead de 10",
                    title = "Pela Sua dolorosa Paixão ($bead/10)",
                    text = MISERICORDIA_PAIXAO,
                    kind = BeadKind.DECADE_AVE,
                    decade = decade,
                    ave = bead
                )
            }
        }

        addStep("Encerramento", "Oração Final da Misericórdia", MISERICORDIA_TRISAGIO, BeadKind.CLOSING, 6)
        return steps
    }

    private fun buildSaintJosephSteps(): List<RosaryStep> {
        val steps = mutableListOf<RosaryStep>()
        var idx = 0

        fun addStep(section: String, title: String, text: String, kind: BeadKind, decade: Int, ave: Int = 0) {
            steps += RosaryStep(idx++, section, title, text, kind, decade, ave, null)
        }

        addStep("Início", "Sinal da Cruz e Creio", "$SINAL_DA_CRUZ\n\n$CREIO", BeadKind.INTRO_CROSS, 0)
        addStep("Início", "Pai-Nosso", PAI_NOSSO, BeadKind.INTRO_BEAD, 0)

        val themes = listOf(
            "1º Mistério: São José, Esposo fiel da Virgem Maria",
            "2º Mistério: São José, Protetor do Menino Jesus em Belém",
            "3º Mistério: São José, Guardião na fuga para o Egito",
            "4º Mistério: São José, Modelo dos trabalhadores em Nazaré",
            "5º Mistério: São José, Patrono da boa morte e da Santa Igreja"
        )

        for (decade in 1..5) {
            addStep(
                section = "${decade}ª Dezena • Conta Grande",
                title = themes[decade - 1],
                text = SAO_JOSE_CONTA_GRANDE,
                kind = BeadKind.DECADE_PATER,
                decade = decade,
                ave = 0
            )
            for (bead in 1..10) {
                addStep(
                    section = "${decade}ª Dezena • Conta $bead de 10",
                    title = "São José, valei-me! ($bead/10)",
                    text = SAO_JOSE_CONTA_PEQUENA,
                    kind = BeadKind.DECADE_AVE,
                    decade = decade,
                    ave = bead
                )
            }
            addStep(
                section = "${decade}ª Dezena • Glória",
                title = "Glória ao Pai",
                text = "$GLORIA\n\nSão José, rogai por nós!",
                kind = BeadKind.DECADE_GLORY,
                decade = decade,
                ave = 10
            )
        }

        addStep("Encerramento", "Oração a São José", SAO_JOSE_ORACAO_FINAL, BeadKind.CLOSING, 6)
        return steps
    }
}
