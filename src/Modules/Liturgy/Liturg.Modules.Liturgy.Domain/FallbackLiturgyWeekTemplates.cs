using Liturg.SharedKernel;

namespace Liturg.Modules.Liturgy.Domain;

/// <summary>
/// Modelos semanais do catálogo offline (textos do protótipo Android).
/// </summary>
internal static class FallbackLiturgyWeekTemplates
{
  internal static DailyLiturgy Sunday(string season, LiturgicalColor color)
  {
    return new DailyLiturgy(
        DateKey: "",
        FormattedDate: "",
        DayOfWeekLabel: "Domingo",
        CelebrationTitle: $"Domingo • {season}",
        LiturgicalColor: color,
        FirstReading: new LiturgyReading(
            Reference: "Is 2, 1-5",
            Title: "Leitura do Livro do Profeta Isaías",
            Text: "Visão de Isaías, filho de Amós, sobre Judá e Jerusalém. Acontecerá, nos últimos tempos, que o monte da casa do Senhor estará firmemente estabelecido no ponto mais alto das montanhas e dominará as colinas.\n\n\n\nA ele acorrerão todas as nações, para lá irão numerosos povos e dirão: 'Vinde, subamos ao monte do Senhor, à casa do Deus de Jacó, para que Ele nos ensine os seus caminhos e possamos andar pelas suas veredas'.\n\n\n\nPois de Sião há de sair a Lei, e de Jerusalém, a palavra do Senhor. Vinde, casa de Jacó, caminhemos na luz do Senhor!"
        ),
        Psalm: new LiturgyPsalm(
            Reference: "Sl 121 (122)",
            Refrain: "Que alegria, quando ouvi que me disseram: 'Vamos à casa do Senhor!'",
            Text: "Que alegria, quando ouvi que me disseram: 'Vamos à casa do Senhor!' E agora nossos pés já se detêm, Jerusalém, em tuas portas.\n\n\n\nPara lá sobem as tribos de Israel, as tribos do Senhor. Para louvar, segundo a lei de Israel, o nome do Senhor.\n\n\n\nRogai que viva em paz Jerusalém, e em segurança os que te amam! Que a paz habite dentro de teus muros, tranquilidade em teus palácios!"
        ),
        SecondReading: new LiturgyReading(
            Reference: "Rm 13, 11-14a",
            Title: "Leitura da Carta de São Paulo aos Romanos",
            Text: "Irmãos: Vós sabeis em que tempo estamos, pois já é hora de despertar. Com efeito, agora a salvação está mais perto de nós do que quando abraçamos a fé.\n\n\n\nA noite já vai adiantada, o dia vem chegando: despojemo-nos das ações das trevas e vistamos as armas da luz. Procedamos honestamente, como em pleno dia. Revesti-vos do Senhor Jesus Cristo."
        ),
        Gospel: new LiturgyReading(
            Reference: "Mt 24, 37-44",
            Title: "Proclamação do Evangelho de Jesus Cristo segundo Mateus",
            Text: "Naquele tempo, disse Jesus aos seus discípulos: 'A vinda do Filho do Homem será como no tempo de Noé. Pois nos dias, antes do dilúvio, todos comiam e bebiam, casavam-se e davam-se em casamento, até o dia em que Noé entrou na arca.\n\n\n\nEles nada perceberam até que veio o dilúvio e arrastou a todos. Assim acontecerá também na vinda do Filho do Homem. Dois homens estarão trabalhando no campo: um será levado e o outro será deixado.\n\n\n\nPortanto, ficai atentos! Porque não sabeis em que dia virá o Senhor. Por isso, também vós ficai preparados! Porque na hora em que menos pensais, o Filho do Homem virá'."
        ),
        Prayers: new LiturgyPrayers(
            EntranceAntiphon: "A vós elevo a minha alma, ó meu Deus! Em vós confio: não seja eu envergonhado!",
            Collect: "Ó Deus todo-poderoso, concedei aos vossos fiéis o ardente desejo de possuir o reino celeste, para que, acorrendo com as nossas boas obras ao encontro de Cristo que vem, sejamos colocados à sua direita.",
            Offerings: "Recebei, ó Deus, estas oferendas que escolhemos entre os dons que nos destes; e fazei que esta celebração devota nos alcance o prêmio da salvação eterna.",
            CommunionAntiphon: "O Senhor nos dará tudo o que é bom, e a nossa terra nos dará suas colheitas.",
            AfterCommunion: "Fazei frutificar em nós, ó Deus, os mistérios que celebramos, ensinando-nos já neste mundo a amar os bens do céu."
        ),
        Meditation: "A vigilância cristã não nasce do medo, mas do amor desperto de quem espera o Amado. Caminhemos hoje na luz do Senhor, transformando cada gesto ordinário em encontro com Cristo.",
        Origin: LiturgySource.CatalogoOffline
    );
  }

  internal static DailyLiturgy Monday(string season, LiturgicalColor color)
  {
    return new DailyLiturgy(
        DateKey: "",
        FormattedDate: "",
        DayOfWeekLabel: "Segunda-feira",
        CelebrationTitle: $"Segunda-feira • {season}",
        LiturgicalColor: color,
        FirstReading: new LiturgyReading(
            Reference: "Is 4, 2-6",
            Title: "Leitura do Livro do Profeta Isaías",
            Text: "Naquele dia, o germe do Senhor será esplendor e glória, e o fruto da terra será o orgulho e o ornamento dos sobreviventes de Israel.\n\n\n\nO Senhor criará sobre toda a extensão do monte Sião uma nuvem durante o dia, e um clarão de fogo durante a noite, porque sobre toda a glória haverá uma proteção."
        ),
        Psalm: new LiturgyPsalm(
            Reference: "Sl 121 (122)",
            Refrain: "Vamos com alegria à casa do Senhor!",
            Text: "Que alegria, quando ouvi que me disseram: 'Vamos à casa do Senhor!' E agora nossos pés já se detêm, Jerusalém, em tuas portas.\n\n\n\nPor amor a meus irmãos e meus amigos, peço: 'A paz esteja em ti!' Pelo amor que tenho à casa do Senhor, eu te desejo todo bem!"
        ),
        SecondReading: null,
        Gospel: new LiturgyReading(
            Reference: "Mt 8, 5-11",
            Title: "Proclamação do Evangelho de Jesus Cristo segundo Mateus",
            Text: "Naquele tempo, quando Jesus entrou em Cafarnaum, um oficial romano aproximou-se dele, suplicando: 'Senhor, o meu empregado está de cama, lá em casa, sofrendo terrivelmente com uma paralisia'.\n\n\n\nJesus respondeu: 'Vou curá-lo'. O oficial disse: 'Senhor, eu não sou digno de que entres em minha casa. Dize uma só palavra e o meu empregado ficará curado'.\n\n\n\nAo ouvir isso, Jesus ficou admirado e disse aos que o seguiam: 'Em verdade vos digo: nunca encontrei em Israel alguém que tivesse tanta fé'."
        ),
        Prayers: new LiturgyPrayers(
            EntranceAntiphon: "Ouvi, nações, a palavra do Senhor, anunciai-a até os confins da terra: eis que vem o nosso Salvador.",
            Collect: "Conservai-nos, Senhor nosso Deus, vigilantes na espera da vinda de vosso Filho Jesus Cristo, para que, quando Ele chegar e bater à porta, nos encontre perseverantes na oração.",
            Offerings: "Aceitai, Senhor, o sacrifício da nossa reconciliação e do nosso louvor, para que, purificados por vossa graça, vos sirvamos de coração sincero.",
            CommunionAntiphon: "Vinde, Senhor, visitar-nos com a vossa paz, para que nos alegremos em vossa presença.",
            AfterCommunion: "Alimentados pelo pão da vida, concedei-nos, Senhor, que a vossa graça fortaleça os nossos passos no caminho do Evangelho."
        ),
        Meditation: "A humildade do centurião romano tornou-se a própria oração da Igreja antes da Comunhão. Basta uma só palavra de Jesus para restaurar o que está paralisado em nossa vida.",
        Origin: LiturgySource.CatalogoOffline
    );
  }

  internal static DailyLiturgy Tuesday(string season, LiturgicalColor color)
  {
    return new DailyLiturgy(
        DateKey: "",
        FormattedDate: "",
        DayOfWeekLabel: "Terça-feira",
        CelebrationTitle: $"Terça-feira • {season}",
        LiturgicalColor: color,
        FirstReading: new LiturgyReading(
            Reference: "Is 11, 1-10",
            Title: "Leitura do Livro do Profeta Isaías",
            Text: "Naquele dia, nascerá uma haste do tronco de Jessé e, a partir da raiz, surgirá o rebento de uma flor; sobre ele repousará o espírito do Senhor: espírito de sabedoria e discernimento, espírito de conselho e fortaleza, espírito de ciência e temor de Deus.\n\n\n\nNão julgará pelas aparências que vê, nem decidirá somente por ouvir dizer; mas trará justiça para os humildes da terra. O lobo morará com o cordeiro, e a terra estará cheia do conhecimento do Senhor."
        ),
        Psalm: new LiturgyPsalm(
            Reference: "Sl 71 (72)",
            Refrain: "Nos seus dias a justiça florirá e grande paz reinará para sempre.",
            Text: "Dai ao Rei vossos poderes, Senhor Deus, vossa justiça ao descendente da realeza! Com justiça ele governe o vosso povo, com equidade ele julgue os vossos pobres.\n\n\n\nLibertará o indigente que suplica, e o pobre ao qual ninguém quer ajudar. Terá pena do indigente e do infeliz, e a vida dos humildes salvará.\n\n\n\nSeja bendito o seu nome para sempre! E que dure como o sol sua memória! Todos os povos serão nele abençoados, todas as gentes cantarão o seu louvor!"
        ),
        SecondReading: null,
        Gospel: new LiturgyReading(
            Reference: "Lc 10, 21-24",
            Title: "Proclamação do Evangelho de Jesus Cristo segundo Lucas",
            Text: "Naquela hora, Jesus exultou no Espírito Santo e disse: 'Eu te louvo, Pai, Senhor do céu e da terra, porque escondeste essas coisas aos sábios e inteligentes, e as revelaste aos pequeninos. Sim, Pai, porque assim foi do teu agrado'.\n\n\n\nTudo me foi entregue pelo meu Pai. Ninguém conhece quem é o Filho, a não ser o Pai; e ninguém conhece quem é o Pai, a não ser o Filho e aquele a quem o Filho o quiser revelar.\n\n\n\nJesus voltou-se para os discípulos e disse-lhes em particular: 'Felizes os olhos que veem o que vós vedes! Pois eu vos digo que muitos profetas e reis quiseram ver o que estais vendo, e não puderam ver'."
        ),
        Prayers: new LiturgyPrayers(
            EntranceAntiphon: "Eis que o Senhor virá, e com Ele todos os seus santos; naquele dia brilhará uma grande luz.",
            Collect: "Ouvi com bondade, ó Deus, as nossas súplicas e iluminai com a visita do vosso Filho as trevas do nosso coração.",
            Offerings: "Aceitai com bondade, Senhor, as orações e oferendas dos vossos humildes servos, e onde não bastam os nossos méritos, venha em nosso socorro a vossa misericórdia.",
            CommunionAntiphon: "O juiz justo dará a coroa da justiça a todos os que esperam com amor a sua vinda.",
            AfterCommunion: "Saciados com o alimento espiritual, nós vos pedimos, Senhor, que nos ensineis a discernir com sabedoria as coisas da terra e amar as do céu."
        ),
        Meditation: "Jesus exulta de alegria pelos pequeninos — aqueles que não se fecham na autossuficiência, mas acolhem o Reino com o coração simples, aberto e agradecido.",
        Origin: LiturgySource.CatalogoOffline
    );
  }

  internal static DailyLiturgy Wednesday(string season, LiturgicalColor color)
  {
    return new DailyLiturgy(
        DateKey: "",
        FormattedDate: "",
        DayOfWeekLabel: "Quarta-feira",
        CelebrationTitle: $"Quarta-feira • {season}",
        LiturgicalColor: color,
        FirstReading: new LiturgyReading(
            Reference: "Is 25, 6-10a",
            Title: "Leitura do Livro do Profeta Isaías",
            Text: "O Senhor dos exércitos dará neste monte, para todos os povos, um banquete de ricas iguarias. Ele eliminará a morte para sempre; o Senhor Deus enxugará as lágrimas de todas as faces.\n\n\n\nDir-se-á naquele dia: 'Eis o nosso Deus, esperamos nele, até que nos salvou; este é o Senhor, nele temos confiado: vamos alegrar-nos e exultar por nos ter salvo'."
        ),
        Psalm: new LiturgyPsalm(
            Reference: "Sl 22 (23)",
            Refrain: "Habitarei na casa do Senhor por longos dias.",
            Text: "O Senhor é o pastor que me conduz; não me falta coisa alguma. Pelos prados e campinas verdejantes ele me leva a descansar.\n\n\n\nMesmo que eu passe pelo vale tenebroso, nenhum mal eu temerei; estais comigo com bastão e com cajado, eles me dão a segurança!\n\n\n\nFelicidade e todo bem hão de seguir-me por toda a minha vida; e, na casa do Senhor, habitarei pelos tempos infinitos."
        ),
        SecondReading: null,
        Gospel: new LiturgyReading(
            Reference: "Mt 15, 29-37",
            Title: "Proclamação do Evangelho de Jesus Cristo segundo Mateus",
            Text: "Naquele tempo, Jesus foi para as margens do mar da Galileia, subiu ao monte e sentou-se. Numerosas multidões aproximaram-se dele, levando consigo coxos, aleijados, cegos, mudos e muitos outros doentes; e Ele os curou.\n\n\n\nJesus chamou os seus discípulos e disse: 'Tenho compaixão dessa multidão, porque já faz três dias que está comigo e nada tem para comer'.\n\n\n\nJesus pegou os sete pães e os peixes, deu graças, partiu-os e os dava aos discípulos, e os discípulos, às multidões. Todos comeram e ficaram satisfeitos."
        ),
        Prayers: new LiturgyPrayers(
            EntranceAntiphon: "O Senhor virá em seu esplendor visitar o seu povo na paz e dar-lhe a vida eterna.",
            Collect: "Preparai, ó Deus todo-poderoso, os nossos corações, para que, acolhendo a compaixão de vosso Filho, sejamos dignos de participar do banquete eterno.",
            Offerings: "Seja-vos sempre agradável, Senhor, o sacrifício da nossa devoção, realizando o mistério que instituístes e operando em nós a vossa salvação.",
            CommunionAntiphon: "Eis o nosso Deus em quem esperamos: exultemos e alegremo-nos na sua salvação.",
            AfterCommunion: "Imploramos, Senhor, a vossa misericórdia, para que este divino alimento nos cure das nossas fraquezas e nos renove na caridade."
        ),
        Meditation: "O pouco que temos nas mãos — sete pães e alguns peixes — quando entregue a Jesus em ação de graças, torna-se abundância capaz de saciar multidões.",
        Origin: LiturgySource.CatalogoOffline
    );
  }

  internal static DailyLiturgy Thursday(string season, LiturgicalColor color)
  {
    return new DailyLiturgy(
        DateKey: "",
        FormattedDate: "",
        DayOfWeekLabel: "Quinta-feira",
        CelebrationTitle: $"Quinta-feira • {season}",
        LiturgicalColor: color,
        FirstReading: new LiturgyReading(
            Reference: "Is 26, 1-6",
            Title: "Leitura do Livro do Profeta Isaías",
            Text: "Naquele dia, se cantará este cântico na terra de Judá: 'Temos uma cidade forte; o Senhor pôs a salvação como muro e baluarte. Abri as portas para que entre um povo justo, que guarda a fidelidade'.\n\n\n\nConfiai no Senhor para sempre, porque o Senhor é uma rocha eterna."
        ),
        Psalm: new LiturgyPsalm(
            Reference: "Sl 117 (118)",
            Refrain: "Bendito o que vem em nome do Senhor!",
            Text: "Dai graças ao Senhor, porque ele é bom! Eterna é a sua misericórdia! É melhor buscar refúgio no Senhor do que pôr no ser humano a esperança.\n\n\n\nAbri-me vós, abri-me as portas da justiça; quero entrar para dar graças ao Senhor! Esta é a porta que conduz para o Senhor: só os justos entrarão por esta porta."
        ),
        SecondReading: null,
        Gospel: new LiturgyReading(
            Reference: "Mt 7, 21.24-27",
            Title: "Proclamação do Evangelho de Jesus Cristo segundo Mateus",
            Text: "Naquele tempo, disse Jesus aos seus discípulos: 'Nem todo aquele que me diz: Senhor, Senhor, entrará no Reino dos Céus, mas o que põe em prática a vontade de meu Pai que está nos céus'.\n\n\n\n'Portanto, quem ouve estas minhas palavras e as põe em prática é como um homem prudente, que construiu sua casa sobre a rocha. Caiu a chuva, vieram as enchentes, os ventos deram contra a casa, mas a casa não caiu, porque estava construída sobre a rocha'."
        ),
        Prayers: new LiturgyPrayers(
            EntranceAntiphon: "Vós estais perto, Senhor, e todos os vossos caminhos são verdade; desde o princípio conheço os vossos ensinamentos.",
            Collect: "Mostrai, Senhor, o vosso poder e vinde em nosso auxílio, para que a vossa graça fortaleça a nossa fé sobre a rocha firme do Evangelho.",
            Offerings: "Aceitai, Senhor, os dons que vos apresentamos e transformai a nossa vida em testemunho fiel da vossa palavra.",
            CommunionAntiphon: "Vivamos com sobriedade, justiça e piedade neste mundo, aguardando a bendita esperança.",
            AfterCommunion: "Que a participação neste sacramento, Senhor, nos dê firmeza nas provações e constância na prática do bem."
        ),
        Meditation: "Escutar a Palavra de Deus e traduzi-la em decisões concretas constrói uma casa capaz de resistir às tempestades. Cristo é a nossa rocha eterna.",
        Origin: LiturgySource.CatalogoOffline
    );
  }

  internal static DailyLiturgy Friday(string season, LiturgicalColor color)
  {
    return new DailyLiturgy(
        DateKey: "",
        FormattedDate: "",
        DayOfWeekLabel: "Sexta-feira",
        CelebrationTitle: $"Sexta-feira • {season}",
        LiturgicalColor: color,
        FirstReading: new LiturgyReading(
            Reference: "Is 29, 17-24",
            Title: "Leitura do Livro do Profeta Isaías",
            Text: "Assim diz o Senhor Deus: 'Naquele dia, os surdos ouvirão as palavras do livro e, livres das trevas e da escuridão, os olhos dos cegos verão. Os humildes aumentarão sua alegria no Senhor, e os mais pobres entre os homens exultarão no Santo de Israel'."
        ),
        Psalm: new LiturgyPsalm(
            Reference: "Sl 26 (27)",
            Refrain: "O Senhor é minha luz e salvação!",
            Text: "O Senhor é minha luz e salvação; de quem eu terei medo? O Senhor é a proteção da minha vida; perante quem eu tremerei?\n\n\n\nAo Senhor eu peço apenas uma coisa, e é só isto que eu desejo: habitar no santuário do Senhor por toda a minha vida.\n\n\n\nSei que a bondade do Senhor eu hei de ver na terra dos viventes. Espera no Senhor e tem coragem, espera no Senhor!"
        ),
        SecondReading: null,
        Gospel: new LiturgyReading(
            Reference: "Mt 9, 27-31",
            Title: "Proclamação do Evangelho de Jesus Cristo segundo Mateus",
            Text: "Naquele tempo, partindo Jesus dali, dois cegos o seguiram, gritando: 'Tem piedade de nós, filho de Davi!' Quando Jesus entrou em casa, os cegos aproximaram-se dele.\n\n\n\nEntão Jesus perguntou-lhes: 'Vós acreditais que eu posso fazer isso?' Eles responderam: 'Sim, Senhor'. Então Jesus tocou nos olhos deles, dizendo: 'Faça-se conforme a vossa fé'. E os olhos deles se abriram."
        ),
        Prayers: new LiturgyPrayers(
            EntranceAntiphon: "Eis que o Senhor virá com poder e iluminará os olhos dos seus servos.",
            Collect: "Despertai, Senhor, o vosso poder e vinde abrir os olhos do nosso coração, para que contemplemos a luz da vossa verdade.",
            Offerings: "Acolhei, ó Deus de bondade, as nossas ofertas e súplicas, e conduzi-nos pela luz da fé ao encontro do vosso Filho.",
            CommunionAntiphon: "Aguardamos o Salvador, Nosso Senhor Jesus Cristo, que transformará o nosso corpo humilhado.",
            AfterCommunion: "Concedei-nos, Senhor, que este sacramento ilumine o nosso espírito e nos dê coragem para testemunhar a vossa misericórdia."
        ),
        Meditation: "Como os dois cegos do Evangelho, clamemos hoje com confiança: 'Tem piedade de nós, Filho de Davi'. O toque da graça de Cristo devolve clareza ao nosso olhar interior.",
        Origin: LiturgySource.CatalogoOffline
    );
  }

  internal static DailyLiturgy Saturday(string season, LiturgicalColor color)
  {
    return new DailyLiturgy(
        DateKey: "",
        FormattedDate: "",
        DayOfWeekLabel: "Sábado",
        CelebrationTitle: $"Sábado • {season}",
        LiturgicalColor: color,
        FirstReading: new LiturgyReading(
            Reference: "Is 30, 19-21.23-26",
            Title: "Leitura do Livro do Profeta Isaías",
            Text: "Assim diz o Senhor Deus, o Santo de Israel: 'Povo de Sião, que habitas em Jerusalém, não chores mais: o Senhor se compadecerá de ti à voz do teu clamor; assim que te ouvir, Ele te responderá'.\n\n\n\nOs teus ouvidos ouvirão uma palavra atrás de ti, dizendo: 'Este é o caminho, segui por ele'."
        ),
        Psalm: new LiturgyPsalm(
            Reference: "Sl 146 (147)",
            Refrain: "Felizes todos os que esperam no Senhor!",
            Text: "Louvai o Senhor Deus, porque ele é bom, cantai ao nosso Deus, porque é suave: ele é digno de louvor, ele o merece!\n\n\n\nEle conforta os corações despedaçados, ele enfaixa suas feridas e as cura; fixa o número de todas as estrelas e chama a cada uma por seu nome.\n\n\n\nÉ grande e onipotente o nosso Deus, seu saber não tem medida nem limites. O Senhor Deus é o amparo dos humildes."
        ),
        SecondReading: null,
        Gospel: new LiturgyReading(
            Reference: "Mt 9, 35-10, 1.6-8",
            Title: "Proclamação do Evangelho de Jesus Cristo segundo Mateus",
            Text: "Naquele tempo, Jesus percorria todas as cidades e povoados, ensinando em suas sinagogas, pregando o Evangelho do Reino e curando todo tipo de doença e enfermidade.\n\n\n\nVendo as multidões, Jesus teve compaixão, porque estavam cansadas e abatidas, como ovelhas que não têm pastor. Então disse a seus discípulos: 'A messe é grande, mas os trabalhadores são poucos. Pedi, pois, ao dono da messe que envie trabalhadores para a sua colheita!'\n\n\n\n'De graça recebestes, de graça deveis dar!'"
        ),
        Prayers: new LiturgyPrayers(
            EntranceAntiphon: "Vinde, Senhor, mostrai-nos a vossa face, vós que estais sentado sobre os querubins, e seremos salvos.",
            Collect: "Ó Deus, que enviastes vosso Filho único ao mundo para anunciar a boa-nova aos pobres e curar os corações feridos, fazei-nos instrumentos da vossa compaixão.",
            Offerings: "Aceitai com bondade, Senhor, os dons da vossa Igreja e fazei-nos perseverar na caridade sob o olhar materno de Maria.",
            CommunionAntiphon: "Eis que venho em breve, diz o Senhor, trazendo comigo a recompensa para retribuir a cada um segundo as suas obras.",
            AfterCommunion: "Fortalecidos pela Eucaristia, nós vos pedimos, Senhor, que irradiemos no mundo a ternura e a paz que de Vós recebemos."
        ),
        Meditation: "O olhar de Jesus sobre o mundo é de compaixão ativa. 'De graça recebestes, de graça deveis dar': que a nossa gratidão transborde hoje em serviço generoso.",
        Origin: LiturgySource.CatalogoOffline
    );
  }

}