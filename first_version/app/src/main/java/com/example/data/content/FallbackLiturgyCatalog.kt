package com.example.data.content

import com.example.data.model.DailyLiturgy
import com.example.data.model.LiturgicalColor
import com.example.data.model.LiturgyPrayers
import com.example.data.model.LiturgyPsalm
import com.example.data.model.LiturgyReading
import java.text.SimpleDateFormat
import java.util.Calendar
import java.util.Locale

object FallbackLiturgyCatalog {

    private val ptBrLocale = Locale.forLanguageTag("pt-BR")

    fun forDate(calendar: Calendar): DailyLiturgy {
        val dayOfWeek = calendar.get(Calendar.DAY_OF_WEEK)
        val month = calendar.get(Calendar.MONTH) + 1 // 1..12
        val day = calendar.get(Calendar.DAY_OF_MONTH)

        val dateFormat = SimpleDateFormat("dd 'de' MMMM 'de' yyyy", ptBrLocale)
        val dayNameFormat = SimpleDateFormat("EEEE", ptBrLocale)
        val keyFormat = SimpleDateFormat("yyyy-MM-dd", Locale.US)

        val formattedDate = dateFormat.format(calendar.time)
        val dayOfWeekLabel = dayNameFormat.format(calendar.time).replaceFirstChar { it.uppercase() }
        val dateKey = keyFormat.format(calendar.time)

        val (seasonLabel, seasonColor) = detectLiturgicalSeason(month, day)

        val template = when (dayOfWeek) {
            Calendar.SUNDAY -> sundayLiturgy(seasonLabel, seasonColor)
            Calendar.MONDAY -> mondayLiturgy(seasonLabel, seasonColor)
            Calendar.TUESDAY -> tuesdayLiturgy(seasonLabel, seasonColor)
            Calendar.WEDNESDAY -> wednesdayLiturgy(seasonLabel, seasonColor)
            Calendar.THURSDAY -> thursdayLiturgy(seasonLabel, seasonColor)
            Calendar.FRIDAY -> fridayLiturgy(seasonLabel, seasonColor)
            else -> saturdayLiturgy(seasonLabel, seasonColor)
        }

        return template.copy(
            dateKey = dateKey,
            formattedDate = formattedDate,
            dayOfWeekLabel = dayOfWeekLabel
        )
    }

    private fun detectLiturgicalSeason(month: Int, day: Int): Pair<String, LiturgicalColor> {
        return when {
            (month == 12 && day in 1..24) || (month == 11 && day >= 29) ->
                "Tempo do Advento" to LiturgicalColor.ROXO
            (month == 12 && day >= 25) || (month == 1 && day <= 12) ->
                "Tempo do Natal" to LiturgicalColor.BRANCO
            month == 3 || (month == 4 && day <= 10) ->
                "Tempo da Quaresma" to LiturgicalColor.ROXO
            month == 4 && day > 10 || (month == 5 && day <= 24) ->
                "Tempo Pascal" to LiturgicalColor.BRANCO
            else ->
                "Tempo Comum" to LiturgicalColor.VERDE
        }
    }

    private fun sundayLiturgy(season: String, color: LiturgicalColor) = DailyLiturgy(
        dateKey = "",
        formattedDate = "",
        dayOfWeekLabel = "Domingo",
        celebrationTitle = "Domingo • $season",
        liturgicalColor = color,
        firstReading = LiturgyReading(
            reference = "Is 2, 1-5",
            title = "Leitura do Livro do Profeta Isaías",
            text = "Visão de Isaías, filho de Amós, sobre Judá e Jerusalém. Acontecerá, nos últimos tempos, que o monte da casa do Senhor estará firmemente estabelecido no ponto mais alto das montanhas e dominará as colinas.\n\n" +
                "A ele acorrerão todas as nações, para lá irão numerosos povos e dirão: 'Vinde, subamos ao monte do Senhor, à casa do Deus de Jacó, para que Ele nos ensine os seus caminhos e possamos andar pelas suas veredas'.\n\n" +
                "Pois de Sião há de sair a Lei, e de Jerusalém, a palavra do Senhor. Vinde, casa de Jacó, caminhemos na luz do Senhor!"
        ),
        psalm = LiturgyPsalm(
            reference = "Sl 121 (122)",
            refrain = "Que alegria, quando ouvi que me disseram: 'Vamos à casa do Senhor!'",
            text = "Que alegria, quando ouvi que me disseram: 'Vamos à casa do Senhor!' E agora nossos pés já se detêm, Jerusalém, em tuas portas.\n\n" +
                "Para lá sobem as tribos de Israel, as tribos do Senhor. Para louvar, segundo a lei de Israel, o nome do Senhor.\n\n" +
                "Rogai que viva em paz Jerusalém, e em segurança os que te amam! Que a paz habite dentro de teus muros, tranquilidade em teus palácios!"
        ),
        secondReading = LiturgyReading(
            reference = "Rm 13, 11-14a",
            title = "Leitura da Carta de São Paulo aos Romanos",
            text = "Irmãos: Vós sabeis em que tempo estamos, pois já é hora de despertar. Com efeito, agora a salvação está mais perto de nós do que quando abraçamos a fé.\n\n" +
                "A noite já vai adiantada, o dia vem chegando: despojemo-nos das ações das trevas e vistamos as armas da luz. Procedamos honestamente, como em pleno dia. Revesti-vos do Senhor Jesus Cristo."
        ),
        gospel = LiturgyReading(
            reference = "Mt 24, 37-44",
            title = "Proclamação do Evangelho de Jesus Cristo segundo Mateus",
            text = "Naquele tempo, disse Jesus aos seus discípulos: 'A vinda do Filho do Homem será como no tempo de Noé. Pois nos dias, antes do dilúvio, todos comiam e bebiam, casavam-se e davam-se em casamento, até o dia em que Noé entrou na arca.\n\n" +
                "Eles nada perceberam até que veio o dilúvio e arrastou a todos. Assim acontecerá também na vinda do Filho do Homem. Dois homens estarão trabalhando no campo: um será levado e o outro será deixado.\n\n" +
                "Portanto, ficai atentos! Porque não sabeis em que dia virá o Senhor. Por isso, também vós ficai preparados! Porque na hora em que menos pensais, o Filho do Homem virá'."
        ),
        prayers = LiturgyPrayers(
            entranceAntiphon = "A vós elevo a minha alma, ó meu Deus! Em vós confio: não seja eu envergonhado!",
            collect = "Ó Deus todo-poderoso, concedei aos vossos fiéis o ardente desejo de possuir o reino celeste, para que, acorrendo com as nossas boas obras ao encontro de Cristo que vem, sejamos colocados à sua direita.",
            offerings = "Recebei, ó Deus, estas oferendas que escolhemos entre os dons que nos destes; e fazei que esta celebração devota nos alcance o prêmio da salvação eterna.",
            communionAntiphon = "O Senhor nos dará tudo o que é bom, e a nossa terra nos dará suas colheitas.",
            afterCommunion = "Fazei frutificar em nós, ó Deus, os mistérios que celebramos, ensinando-nos já neste mundo a amar os bens do céu."
        ),
        meditation = "A vigilância cristã não nasce do medo, mas do amor desperto de quem espera o Amado. Caminhemos hoje na luz do Senhor, transformando cada gesto ordinário em encontro com Cristo.",
        isLiveSource = false
    )

    private fun mondayLiturgy(season: String, color: LiturgicalColor) = DailyLiturgy(
        dateKey = "",
        formattedDate = "",
        dayOfWeekLabel = "Segunda-feira",
        celebrationTitle = "Segunda-feira • $season",
        liturgicalColor = color,
        firstReading = LiturgyReading(
            reference = "Is 4, 2-6",
            title = "Leitura do Livro do Profeta Isaías",
            text = "Naquele dia, o germe do Senhor será esplendor e glória, e o fruto da terra será o orgulho e o ornamento dos sobreviventes de Israel.\n\n" +
                "O Senhor criará sobre toda a extensão do monte Sião uma nuvem durante o dia, e um clarão de fogo durante a noite, porque sobre toda a glória haverá uma proteção."
        ),
        psalm = LiturgyPsalm(
            reference = "Sl 121 (122)",
            refrain = "Vamos com alegria à casa do Senhor!",
            text = "Que alegria, quando ouvi que me disseram: 'Vamos à casa do Senhor!' E agora nossos pés já se detêm, Jerusalém, em tuas portas.\n\n" +
                "Por amor a meus irmãos e meus amigos, peço: 'A paz esteja em ti!' Pelo amor que tenho à casa do Senhor, eu te desejo todo bem!"
        ),
        secondReading = null,
        gospel = LiturgyReading(
            reference = "Mt 8, 5-11",
            title = "Proclamação do Evangelho de Jesus Cristo segundo Mateus",
            text = "Naquele tempo, quando Jesus entrou em Cafarnaum, um oficial romano aproximou-se dele, suplicando: 'Senhor, o meu empregado está de cama, lá em casa, sofrendo terrivelmente com uma paralisia'.\n\n" +
                "Jesus respondeu: 'Vou curá-lo'. O oficial disse: 'Senhor, eu não sou digno de que entres em minha casa. Dize uma só palavra e o meu empregado ficará curado'.\n\n" +
                "Ao ouvir isso, Jesus ficou admirado e disse aos que o seguiam: 'Em verdade vos digo: nunca encontrei em Israel alguém que tivesse tanta fé'."
        ),
        prayers = LiturgyPrayers(
            entranceAntiphon = "Ouvi, nações, a palavra do Senhor, anunciai-a até os confins da terra: eis que vem o nosso Salvador.",
            collect = "Conservai-nos, Senhor nosso Deus, vigilantes na espera da vinda de vosso Filho Jesus Cristo, para que, quando Ele chegar e bater à porta, nos encontre perseverantes na oração.",
            offerings = "Aceitai, Senhor, o sacrifício da nossa reconciliação e do nosso louvor, para que, purificados por vossa graça, vos sirvamos de coração sincero.",
            communionAntiphon = "Vinde, Senhor, visitar-nos com a vossa paz, para que nos alegremos em vossa presença.",
            afterCommunion = "Alimentados pelo pão da vida, concedei-nos, Senhor, que a vossa graça fortaleça os nossos passos no caminho do Evangelho."
        ),
        meditation = "A humildade do centurião romano tornou-se a própria oração da Igreja antes da Comunhão. Basta uma só palavra de Jesus para restaurar o que está paralisado em nossa vida.",
        isLiveSource = false
    )

    private fun tuesdayLiturgy(season: String, color: LiturgicalColor) = DailyLiturgy(
        dateKey = "",
        formattedDate = "",
        dayOfWeekLabel = "Terça-feira",
        celebrationTitle = "Terça-feira • $season",
        liturgicalColor = color,
        firstReading = LiturgyReading(
            reference = "Is 11, 1-10",
            title = "Leitura do Livro do Profeta Isaías",
            text = "Naquele dia, nascerá uma haste do tronco de Jessé e, a partir da raiz, surgirá o rebento de uma flor; sobre ele repousará o espírito do Senhor: espírito de sabedoria e discernimento, espírito de conselho e fortaleza, espírito de ciência e temor de Deus.\n\n" +
                "Não julgará pelas aparências que vê, nem decidirá somente por ouvir dizer; mas trará justiça para os humildes da terra. O lobo morará com o cordeiro, e a terra estará cheia do conhecimento do Senhor."
        ),
        psalm = LiturgyPsalm(
            reference = "Sl 71 (72)",
            refrain = "Nos seus dias a justiça florirá e grande paz reinará para sempre.",
            text = "Dai ao Rei vossos poderes, Senhor Deus, vossa justiça ao descendente da realeza! Com justiça ele governe o vosso povo, com equidade ele julgue os vossos pobres.\n\n" +
                "Libertará o indigente que suplica, e o pobre ao qual ninguém quer ajudar. Terá pena do indigente e do infeliz, e a vida dos humildes salvará.\n\n" +
                "Seja bendito o seu nome para sempre! E que dure como o sol sua memória! Todos os povos serão nele abençoados, todas as gentes cantarão o seu louvor!"
        ),
        secondReading = null,
        gospel = LiturgyReading(
            reference = "Lc 10, 21-24",
            title = "Proclamação do Evangelho de Jesus Cristo segundo Lucas",
            text = "Naquela hora, Jesus exultou no Espírito Santo e disse: 'Eu te louvo, Pai, Senhor do céu e da terra, porque escondeste essas coisas aos sábios e inteligentes, e as revelaste aos pequeninos. Sim, Pai, porque assim foi do teu agrado'.\n\n" +
                "Tudo me foi entregue pelo meu Pai. Ninguém conhece quem é o Filho, a não ser o Pai; e ninguém conhece quem é o Pai, a não ser o Filho e aquele a quem o Filho o quiser revelar.\n\n" +
                "Jesus voltou-se para os discípulos e disse-lhes em particular: 'Felizes os olhos que veem o que vós vedes! Pois eu vos digo que muitos profetas e reis quiseram ver o que estais vendo, e não puderam ver'."
        ),
        prayers = LiturgyPrayers(
            entranceAntiphon = "Eis que o Senhor virá, e com Ele todos os seus santos; naquele dia brilhará uma grande luz.",
            collect = "Ouvi com bondade, ó Deus, as nossas súplicas e iluminai com a visita do vosso Filho as trevas do nosso coração.",
            offerings = "Aceitai com bondade, Senhor, as orações e oferendas dos vossos humildes servos, e onde não bastam os nossos méritos, venha em nosso socorro a vossa misericórdia.",
            communionAntiphon = "O juiz justo dará a coroa da justiça a todos os que esperam com amor a sua vinda.",
            afterCommunion = "Saciados com o alimento espiritual, nós vos pedimos, Senhor, que nos ensineis a discernir com sabedoria as coisas da terra e amar as do céu."
        ),
        meditation = "Jesus exulta de alegria pelos pequeninos — aqueles que não se fecham na autossuficiência, mas acolhem o Reino com o coração simples, aberto e agradecido.",
        isLiveSource = false
    )

    private fun wednesdayLiturgy(season: String, color: LiturgicalColor) = DailyLiturgy(
        dateKey = "",
        formattedDate = "",
        dayOfWeekLabel = "Quarta-feira",
        celebrationTitle = "Quarta-feira • $season",
        liturgicalColor = color,
        firstReading = LiturgyReading(
            reference = "Is 25, 6-10a",
            title = "Leitura do Livro do Profeta Isaías",
            text = "O Senhor dos exércitos dará neste monte, para todos os povos, um banquete de ricas iguarias. Ele eliminará a morte para sempre; o Senhor Deus enxugará as lágrimas de todas as faces.\n\n" +
                "Dir-se-á naquele dia: 'Eis o nosso Deus, esperamos nele, até que nos salvou; este é o Senhor, nele temos confiado: vamos alegrar-nos e exultar por nos ter salvo'."
        ),
        psalm = LiturgyPsalm(
            reference = "Sl 22 (23)",
            refrain = "Habitarei na casa do Senhor por longos dias.",
            text = "O Senhor é o pastor que me conduz; não me falta coisa alguma. Pelos prados e campinas verdejantes ele me leva a descansar.\n\n" +
                "Mesmo que eu passe pelo vale tenebroso, nenhum mal eu temerei; estais comigo com bastão e com cajado, eles me dão a segurança!\n\n" +
                "Felicidade e todo bem hão de seguir-me por toda a minha vida; e, na casa do Senhor, habitarei pelos tempos infinitos."
        ),
        secondReading = null,
        gospel = LiturgyReading(
            reference = "Mt 15, 29-37",
            title = "Proclamação do Evangelho de Jesus Cristo segundo Mateus",
            text = "Naquele tempo, Jesus foi para as margens do mar da Galileia, subiu ao monte e sentou-se. Numerosas multidões aproximaram-se dele, levando consigo coxos, aleijados, cegos, mudos e muitos outros doentes; e Ele os curou.\n\n" +
                "Jesus chamou os seus discípulos e disse: 'Tenho compaixão dessa multidão, porque já faz três dias que está comigo e nada tem para comer'.\n\n" +
                "Jesus pegou os sete pães e os peixes, deu graças, partiu-os e os dava aos discípulos, e os discípulos, às multidões. Todos comeram e ficaram satisfeitos."
        ),
        prayers = LiturgyPrayers(
            entranceAntiphon = "O Senhor virá em seu esplendor visitar o seu povo na paz e dar-lhe a vida eterna.",
            collect = "Preparai, ó Deus todo-poderoso, os nossos corações, para que, acolhendo a compaixão de vosso Filho, sejamos dignos de participar do banquete eterno.",
            offerings = "Seja-vos sempre agradável, Senhor, o sacrifício da nossa devoção, realizando o mistério que instituístes e operando em nós a vossa salvação.",
            communionAntiphon = "Eis o nosso Deus em quem esperamos: exultemos e alegremo-nos na sua salvação.",
            afterCommunion = "Imploramos, Senhor, a vossa misericórdia, para que este divino alimento nos cure das nossas fraquezas e nos renove na caridade."
        ),
        meditation = "O pouco que temos nas mãos — sete pães e alguns peixes — quando entregue a Jesus em ação de graças, torna-se abundância capaz de saciar multidões.",
        isLiveSource = false
    )

    private fun thursdayLiturgy(season: String, color: LiturgicalColor) = DailyLiturgy(
        dateKey = "",
        formattedDate = "",
        dayOfWeekLabel = "Quinta-feira",
        celebrationTitle = "Quinta-feira • $season",
        liturgicalColor = color,
        firstReading = LiturgyReading(
            reference = "Is 26, 1-6",
            title = "Leitura do Livro do Profeta Isaías",
            text = "Naquele dia, se cantará este cântico na terra de Judá: 'Temos uma cidade forte; o Senhor pôs a salvação como muro e baluarte. Abri as portas para que entre um povo justo, que guarda a fidelidade'.\n\n" +
                "Confiai no Senhor para sempre, porque o Senhor é uma rocha eterna."
        ),
        psalm = LiturgyPsalm(
            reference = "Sl 117 (118)",
            refrain = "Bendito o que vem em nome do Senhor!",
            text = "Dai graças ao Senhor, porque ele é bom! Eterna é a sua misericórdia! É melhor buscar refúgio no Senhor do que pôr no ser humano a esperança.\n\n" +
                "Abri-me vós, abri-me as portas da justiça; quero entrar para dar graças ao Senhor! Esta é a porta que conduz para o Senhor: só os justos entrarão por esta porta."
        ),
        secondReading = null,
        gospel = LiturgyReading(
            reference = "Mt 7, 21.24-27",
            title = "Proclamação do Evangelho de Jesus Cristo segundo Mateus",
            text = "Naquele tempo, disse Jesus aos seus discípulos: 'Nem todo aquele que me diz: Senhor, Senhor, entrará no Reino dos Céus, mas o que põe em prática a vontade de meu Pai que está nos céus'.\n\n" +
                "'Portanto, quem ouve estas minhas palavras e as põe em prática é como um homem prudente, que construiu sua casa sobre a rocha. Caiu a chuva, vieram as enchentes, os ventos deram contra a casa, mas a casa não caiu, porque estava construída sobre a rocha'."
        ),
        prayers = LiturgyPrayers(
            entranceAntiphon = "Vós estais perto, Senhor, e todos os vossos caminhos são verdade; desde o princípio conheço os vossos ensinamentos.",
            collect = "Mostrai, Senhor, o vosso poder e vinde em nosso auxílio, para que a vossa graça fortaleça a nossa fé sobre a rocha firme do Evangelho.",
            offerings = "Aceitai, Senhor, os dons que vos apresentamos e transformai a nossa vida em testemunho fiel da vossa palavra.",
            communionAntiphon = "Vivamos com sobriedade, justiça e piedade neste mundo, aguardando a bendita esperança.",
            afterCommunion = "Que a participação neste sacramento, Senhor, nos dê firmeza nas provações e constância na prática do bem."
        ),
        meditation = "Escutar a Palavra de Deus e traduzi-la em decisões concretas constrói uma casa capaz de resistir às tempestades. Cristo é a nossa rocha eterna.",
        isLiveSource = false
    )

    private fun fridayLiturgy(season: String, color: LiturgicalColor) = DailyLiturgy(
        dateKey = "",
        formattedDate = "",
        dayOfWeekLabel = "Sexta-feira",
        celebrationTitle = "Sexta-feira • $season",
        liturgicalColor = color,
        firstReading = LiturgyReading(
            reference = "Is 29, 17-24",
            title = "Leitura do Livro do Profeta Isaías",
            text = "Assim diz o Senhor Deus: 'Naquele dia, os surdos ouvirão as palavras do livro e, livres das trevas e da escuridão, os olhos dos cegos verão. Os humildes aumentarão sua alegria no Senhor, e os mais pobres entre os homens exultarão no Santo de Israel'."
        ),
        psalm = LiturgyPsalm(
            reference = "Sl 26 (27)",
            refrain = "O Senhor é minha luz e salvação!",
            text = "O Senhor é minha luz e salvação; de quem eu terei medo? O Senhor é a proteção da minha vida; perante quem eu tremerei?\n\n" +
                "Ao Senhor eu peço apenas uma coisa, e é só isto que eu desejo: habitar no santuário do Senhor por toda a minha vida.\n\n" +
                "Sei que a bondade do Senhor eu hei de ver na terra dos viventes. Espera no Senhor e tem coragem, espera no Senhor!"
        ),
        secondReading = null,
        gospel = LiturgyReading(
            reference = "Mt 9, 27-31",
            title = "Proclamação do Evangelho de Jesus Cristo segundo Mateus",
            text = "Naquele tempo, partindo Jesus dali, dois cegos o seguiram, gritando: 'Tem piedade de nós, filho de Davi!' Quando Jesus entrou em casa, os cegos aproximaram-se dele.\n\n" +
                "Então Jesus perguntou-lhes: 'Vós acreditais que eu posso fazer isso?' Eles responderam: 'Sim, Senhor'. Então Jesus tocou nos olhos deles, dizendo: 'Faça-se conforme a vossa fé'. E os olhos deles se abriram."
        ),
        prayers = LiturgyPrayers(
            entranceAntiphon = "Eis que o Senhor virá com poder e iluminará os olhos dos seus servos.",
            collect = "Despertai, Senhor, o vosso poder e vinde abrir os olhos do nosso coração, para que contemplemos a luz da vossa verdade.",
            offerings = "Acolhei, ó Deus de bondade, as nossas ofertas e súplicas, e conduzi-nos pela luz da fé ao encontro do vosso Filho.",
            communionAntiphon = "Aguardamos o Salvador, Nosso Senhor Jesus Cristo, que transformará o nosso corpo humilhado.",
            afterCommunion = "Concedei-nos, Senhor, que este sacramento ilumine o nosso espírito e nos dê coragem para testemunhar a vossa misericórdia."
        ),
        meditation = "Como os dois cegos do Evangelho, clamemos hoje com confiança: 'Tem piedade de nós, Filho de Davi'. O toque da graça de Cristo devolve clareza ao nosso olhar interior.",
        isLiveSource = false
    )

    private fun saturdayLiturgy(season: String, color: LiturgicalColor) = DailyLiturgy(
        dateKey = "",
        formattedDate = "",
        dayOfWeekLabel = "Sábado",
        celebrationTitle = "Sábado • $season",
        liturgicalColor = color,
        firstReading = LiturgyReading(
            reference = "Is 30, 19-21.23-26",
            title = "Leitura do Livro do Profeta Isaías",
            text = "Assim diz o Senhor Deus, o Santo de Israel: 'Povo de Sião, que habitas em Jerusalém, não chores mais: o Senhor se compadecerá de ti à voz do teu clamor; assim que te ouvir, Ele te responderá'.\n\n" +
                "Os teus ouvidos ouvirão uma palavra atrás de ti, dizendo: 'Este é o caminho, segui por ele'."
        ),
        psalm = LiturgyPsalm(
            reference = "Sl 146 (147)",
            refrain = "Felizes todos os que esperam no Senhor!",
            text = "Louvai o Senhor Deus, porque ele é bom, cantai ao nosso Deus, porque é suave: ele é digno de louvor, ele o merece!\n\n" +
                "Ele conforta os corações despedaçados, ele enfaixa suas feridas e as cura; fixa o número de todas as estrelas e chama a cada uma por seu nome.\n\n" +
                "É grande e onipotente o nosso Deus, seu saber não tem medida nem limites. O Senhor Deus é o amparo dos humildes."
        ),
        secondReading = null,
        gospel = LiturgyReading(
            reference = "Mt 9, 35-10, 1.6-8",
            title = "Proclamação do Evangelho de Jesus Cristo segundo Mateus",
            text = "Naquele tempo, Jesus percorria todas as cidades e povoados, ensinando em suas sinagogas, pregando o Evangelho do Reino e curando todo tipo de doença e enfermidade.\n\n" +
                "Vendo as multidões, Jesus teve compaixão, porque estavam cansadas e abatidas, como ovelhas que não têm pastor. Então disse a seus discípulos: 'A messe é grande, mas os trabalhadores são poucos. Pedi, pois, ao dono da messe que envie trabalhadores para a sua colheita!'\n\n" +
                "'De graça recebestes, de graça deveis dar!'"
        ),
        prayers = LiturgyPrayers(
            entranceAntiphon = "Vinde, Senhor, mostrai-nos a vossa face, vós que estais sentado sobre os querubins, e seremos salvos.",
            collect = "Ó Deus, que enviastes vosso Filho único ao mundo para anunciar a boa-nova aos pobres e curar os corações feridos, fazei-nos instrumentos da vossa compaixão.",
            offerings = "Aceitai com bondade, Senhor, os dons da vossa Igreja e fazei-nos perseverar na caridade sob o olhar materno de Maria.",
            communionAntiphon = "Eis que venho em breve, diz o Senhor, trazendo comigo a recompensa para retribuir a cada um segundo as suas obras.",
            afterCommunion = "Fortalecidos pela Eucaristia, nós vos pedimos, Senhor, que irradiemos no mundo a ternura e a paz que de Vós recebemos."
        ),
        meditation = "O olhar de Jesus sobre o mundo é de compaixão ativa. 'De graça recebestes, de graça deveis dar': que a nossa gratidão transborde hoje em serviço generoso.",
        isLiveSource = false
    )
}
