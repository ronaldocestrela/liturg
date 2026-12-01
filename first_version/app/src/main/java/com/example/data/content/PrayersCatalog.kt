package com.example.data.content

import com.example.data.model.CatholicPrayer
import com.example.data.model.PrayerCategory

object PrayersCatalog {

    val allPrayers: List<CatholicPrayer> = listOf(
        CatholicPrayer(
            id = "pai_nosso",
            title = "Pai-Nosso",
            subtitle = "A oração que o próprio Senhor Jesus nos ensinou",
            category = PrayerCategory.ESSENCIAIS,
            latinTitle = "Pater Noster",
            text = RosaryCatalog.PAI_NOSSO
        ),
        CatholicPrayer(
            id = "ave_maria",
            title = "Ave-Maria",
            subtitle = "Saudação angélica à Mãe de Deus",
            category = PrayerCategory.MARIANAS,
            latinTitle = "Ave Maria",
            text = RosaryCatalog.AVE_MARIA
        ),
        CatholicPrayer(
            id = "creio",
            title = "Símbolo dos Apóstolos (Creio)",
            subtitle = "Profissão da fé católica",
            category = PrayerCategory.ESSENCIAIS,
            latinTitle = "Credo",
            text = RosaryCatalog.CREIO
        ),
        CatholicPrayer(
            id = "salve_rainha",
            title = "Salve Rainha",
            subtitle = "Antífona mariana tradicional",
            category = PrayerCategory.MARIANAS,
            latinTitle = "Salve Regina",
            text = RosaryCatalog.SALVE_RAINHA
        ),
        CatholicPrayer(
            id = "angelus",
            title = "Oração do Angelus",
            subtitle = "Rezamos às 6h, 12h e 18h em memória da Encarnação",
            category = PrayerCategory.MARIANAS,
            latinTitle = "Angelus Domini",
            text = "V. O Anjo do Senhor anunciou a Maria.\n" +
                "R. E ela concebeu do Espírito Santo.\n" +
                "(Ave-Maria...)\n\n" +
                "V. Eis aqui a serva do Senhor.\n" +
                "R. Faça-se em mim segundo a vossa palavra.\n" +
                "(Ave-Maria...)\n\n" +
                "V. E o Verbo se fez carne.\n" +
                "R. E habitou entre nós.\n" +
                "(Ave-Maria...)\n\n" +
                "V. Rogai por nós, Santa Mãe de Deus.\n" +
                "R. Para que sejamos dignos das promessas de Cristo.\n\n" +
                "Oremos: Infundi, Senhor, nós vos pedimos, em nossas almas a vossa graça, para que nós, que conhecemos pela anunciação do Anjo a Encarnação de Jesus Cristo, vosso Filho, cheguemos, por sua Paixão e Cruz, à glória da Ressurreição. Por Cristo, nosso Senhor. Amém."
        ),
        CatholicPrayer(
            id = "vinde_espirito_santo",
            title = "Vinde, Espírito Santo",
            subtitle = "Invocação ao Paráclito",
            category = PrayerCategory.ESSENCIAIS,
            latinTitle = "Veni, Sancte Spiritus",
            text = "Vinde, Espírito Santo, enchei os corações dos vossos fiéis e acendei neles o fogo do vosso amor.\n\n" +
                "V. Enviai o vosso Espírito e tudo será criado.\n" +
                "R. E renovareis a face da terra.\n\n" +
                "Oremos: Ó Deus, que instruístes os corações dos vossos fiéis com a luz do Espírito Santo, fazei que apreciemos retamente todas as coisas segundo o mesmo Espírito e gozemos sempre da sua consolação. Por Cristo, nosso Senhor. Amém."
        ),
        CatholicPrayer(
            id = "alma_de_cristo",
            title = "Alma de Cristo",
            subtitle = "Oração de ação de graças após a Sagrada Comunhão",
            category = PrayerCategory.EUCARISTICAS,
            latinTitle = "Anima Christi",
            text = "Alma de Cristo, santificai-me.\n" +
                "Corpo de Cristo, salvai-me.\n" +
                "Sangue de Cristo, inebriai-me.\n" +
                "Água do lado de Cristo, lavai-me.\n" +
                "Paixão de Cristo, confortai-me.\n" +
                "Ó bom Jesus, ouvi-me.\n\n" +
                "Dentro das vossas chagas, escondei-me.\n" +
                "Não permitais que eu me separe de Vós.\n" +
                "Do espírito maligno, defendei-me.\n" +
                "Na hora da minha morte, chamai-me\n" +
                "e mandai-me ir para Vós,\n" +
                "para que com os vossos santos Vos louve\n" +
                "por todos os séculos dos séculos. Amém."
        ),
        CatholicPrayer(
            id = "comunhao_espiritual",
            title = "Comunhão Espiritual",
            subtitle = "Oração de Santo Afonso Maria de Ligório",
            category = PrayerCategory.EUCARISTICAS,
            text = "Meu Jesus, eu creio que estais realmente presente no Santíssimo Sacramento do Altar.\n\n" +
                "Amo-Vos sobre todas as coisas e desejo receber-Vos em minha alma. Mas como não posso agora receber-Vos sacramentalmente, vinde ao menos espiritualmente ao meu coração.\n\n" +
                "Como se já Vos tivesse recebido, eu Vos abraço e me uno inteiramente a Vós. Nunca permitais que eu me separe de Vós. Amém."
        ),
        CatholicPrayer(
            id = "sao_miguel",
            title = "Oração a São Miguel Arcanjo",
            subtitle = "Proteção contra o mal — composta pelo Papa Leão XIII",
            category = PrayerCategory.SANTOS,
            latinTitle = "Sancte Michael Archangele",
            text = "São Miguel Arcanjo, defendei-nos no combate; sede o nosso refúgio contra as maldades e ciladas do demônio.\n\n" +
                "Ordene-lhe Deus, instantemente o pedimos; e vós, Príncipe da Milícia Celeste, pela virtude divina, precipitai no inferno a Satanás e aos outros espíritos malignos que andam pelo mundo para perder as almas. Amém."
        ),
        CatholicPrayer(
            id = "consagracao_nossa_senhora",
            title = "Consagração a Nossa Senhora",
            subtitle = "Entrega filial ao Imaculado Coração de Maria",
            category = PrayerCategory.MARIANAS,
            text = "Ó minha Senhora e minha Mãe, eu me ofereço todo a Vós, e em prova da minha devoção para convosco, Vos consagro neste dia os meus olhos, os meus ouvidos, a minha boca, o meu coração e inteiramente todo o meu ser.\n\n" +
                "E porque assim sou vosso, ó incomparável Mãe, guardai-me e defendei-me como coisa e propriedade vossa. Amém."
        ),
        CatholicPrayer(
            id = "oferecimento_manha",
            title = "Oferecimento do Dia",
            subtitle = "Para começar a manhã unido a Deus",
            category = PrayerCategory.DIA_E_NOITE,
            text = "Senhor meu Deus, obrigado por este novo dia que começa. Ofereço-Vos, pelas mãos imaculadas de Maria, todas as minhas orações, trabalhos, alegrias e sofrimentos de hoje.\n\n" +
                "Dai-me um coração sereno, atento aos irmãos e fiel à vossa vontade em cada decisão. Abençoai minha família, meu trabalho e todos aqueles por quem devo rezar. Amém."
        ),
        CatholicPrayer(
            id = "oracao_noite",
            title = "Oração da Noite",
            subtitle = "Exame de consciência e entrega antes do descanso",
            category = PrayerCategory.DIA_E_NOITE,
            text = "Meu Deus, chego ao fim deste dia e Vos dou graças por todos os benefícios recebidos. Perdão pelas faltas cometidas por pensamentos, palavras, atos e omissões.\n\n" +
                "Em vossas mãos, Senhor, entrego o meu espírito. Visitai esta casa, afastai dela toda perturbação e concedei-nos uma noite tranquila e um despertar em paz. Amém."
        ),
        CatholicPrayer(
            id = "anjo_da_guarda",
            title = "Oração ao Santo Anjo da Guarda",
            subtitle = "Companheiro celeste na caminhada diária",
            category = PrayerCategory.DIA_E_NOITE,
            latinTitle = "Angele Dei",
            text = "Santo Anjo do Senhor, meu zeloso guardador, se a ti me confiou a piedade divina, sempre me rege, me guarda, me governa e me ilumina. Amém."
        ),
        CatholicPrayer(
            id = "ato_contricao",
            title = "Ato de Contrição",
            subtitle = "Arrependimento sincero e confiança na misericórdia",
            category = PrayerCategory.ESSENCIAIS,
            text = "Meu Deus, eu me arrependo de todo o coração de Vos ter ofendido, porque sois tão bom e amável.\n\n" +
                "Prometo, com a vossa graça, esforçar-me para ser bom e evitar as ocasiões de pecado. Meu Jesus, misericórdia! Amém."
        ),
        CatholicPrayer(
            id = "sao_francisco",
            title = "Oração da Paz (São Francisco)",
            subtitle = "Instrumento da paz e da caridade cristã",
            category = PrayerCategory.SANTOS,
            text = "Senhor, fazei-me instrumento de vossa paz.\n" +
                "Onde houver ódio, que eu leve o amor;\n" +
                "Onde houver ofensa, que eu leve o perdão;\n" +
                "Onde houver discórdia, que eu leve a união;\n" +
                "Onde houver dúvida, que eu leve a fé;\n" +
                "Onde houver erro, que eu leve a verdade;\n" +
                "Onde houver desespero, que eu leve a esperança;\n" +
                "Onde houver tristeza, que eu leve a alegria;\n" +
                "Onde houver trevas, que eu leve a luz.\n\n" +
                "Ó Mestre, fazei que eu procure mais consolar que ser consolado; compreender que ser compreendido; amar que ser amado.\n\n" +
                "Pois é dando que se recebe, é perdoando que se é perdoado, e é morrendo que se vive para a vida eterna. Amém."
        ),
        CatholicPrayer(
            id = "sao_jose_oracao",
            title = "Oração a São José",
            subtitle = "Patrono da Igreja Universal e das famílias",
            category = PrayerCategory.SANTOS,
            text = RosaryCatalog.SAO_JOSE_ORACAO_FINAL
        )
    )
}
