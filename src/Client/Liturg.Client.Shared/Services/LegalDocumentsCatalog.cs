using Liturg.UI.Razor.Models;

namespace Liturg.Client.Shared.Services;

/// <summary>
/// Catálogo embutido dos documentos legais do LITURG (Termos de Serviço e Política de Privacidade).
/// </summary>
public static class LegalDocumentsCatalog
{
  /// <summary>
  /// Termos de Serviço do aplicativo LITURG (Web/PWA e Mobile).
  /// </summary>
  public static LegalDocumentModel TermsOfService { get; } = new(
    Kicker: "DOCUMENTO LEGAL",
    Title: "Termos de Serviço",
    LastUpdatedLabel: "Última atualização: 7 de dezembro de 2026",
    Intro: "Estes Termos de Serviço regulam o acesso e o uso do aplicativo e da plataforma web LITURG (Web/PWA, Android e iOS). Ao utilizar o LITURG, você declara ter lido e concordado com estes Termos e com a nossa Política de Privacidade.",
    Sections:
    [
      new LegalSectionModel(
        "1. Sobre o serviço",
        [
          "O LITURG é um aplicativo católico dedicado ao acompanhamento da vida de oração. A leitura básica funciona gratuitamente e não exige criação de conta."
        ],
        [
          "Liturgia diária: leituras, salmo responsorial, Evangelho e orações da Missa do dia, com suporte a cache local e catálogo offline alternativo;",
          "Terços guiados: roteiros conta por conta do Santo Terço (com mistérios do dia), do Terço da Divina Misericórdia e do Terço de São José;",
          "Orações tradicionais: devocionário organizado por categorias, busca e favoritos;",
          "Conta e sincronização (opcional): sincronização de favoritos, progresso dos terços, conquistas e preferências de leitura entre dispositivos."
        ]),
      new LegalSectionModel(
        "2. Elegibilidade e conta de usuário",
        [
          "A criação de conta é facultativa e pode ser feita com nome de exibição, e-mail e senha, ou por entrada social via Google, Microsoft ou Apple.",
          "Você é responsável pela veracidade das informações fornecidas, pela confidencialidade de sua senha e pela segurança dos dispositivos em que sua sessão estiver conectada.",
          "O LITURG destina-se a usuários com 13 anos ou mais. Menores de 18 anos devem criar conta sob orientação ou autorização de seus pais ou responsáveis legais."
        ]),
      new LegalSectionModel(
        "3. Conteúdo litúrgico, modo offline e limitações",
        [
          "Os textos da liturgia diária exibidos online são obtidos de serviço público baseado no lecionário católico (CNBB). O LITURG não possui vínculo institucional oficial com a CNBB nem com a Santa Sé.",
          "Sem conexão com a internet ou em caso de indisponibilidade do serviço externo, o aplicativo exibe um catálogo offline alternativo identificado pelo selo Modo offline e tempo litúrgico aproximado. Para celebrações litúrgicas oficiais, consulte sempre os livros litúrgicos oficiais da Igreja.",
          "Empregamos esforços razoáveis para manter a estabilidade do aplicativo, mas não garantimos disponibilidade ininterrupta ou isenta de manutenções e falhas de serviços de terceiros."
        ]),
      new LegalSectionModel(
        "4. Uso aceitável",
        [
          "Ao utilizar o LITURG, você concorda em não praticar condutas abusivas ou ilícitas:"
        ],
        [
          "não utilizar o aplicativo ou sua API para fins ilegais ou que violem direitos de terceiros;",
          "não tentar burlar autenticação, controle de taxa de requisições (rate limiting) ou mecanismos de segurança;",
          "não realizar raspagem automatizada excessiva ou sobrecarga intencional dos servidores;",
          "não utilizar identidade falsa ou acessar contas de terceiros sem autorização."
        ]),
      new LegalSectionModel(
        "5. Propriedade intelectual",
        [
          "A marca LITURG, o código-fonte, o design visual, os ícones e a organização editorial pertencem ao titular do projeto ou são usados sob licenças aplicáveis. As orações tradicionais da Igreja são de domínio tradicional/público e os textos bíblicos e litúrgicos pertencem aos seus respectivos titulares.",
          "Você pode compartilhar trechos pelo recurso nativo de compartilhamento do aplicativo para uso pessoal e pastoral, sem fins comerciais indevidos."
        ]),
      new LegalSectionModel(
        "6. Serviços de terceiros e publicidade",
        [
          "O LITURG interage com provedores de login social (Google, Microsoft e Apple) quando você escolhe utilizá-los, com serviço público de liturgia para obtenção dos textos diários e, exclusivamente na versão Web e mediante consentimento expresso no aviso de cookies, com Google Analytics e Google AdSense.",
          "Esses serviços também estão sujeitos aos termos e políticas de cada fornecedor."
        ]),
      new LegalSectionModel(
        "7. Encerramento e exclusão de conta",
        [
          "Você pode encerrar sua sessão ou deixar de usar o LITURG a qualquer momento. Para solicitar a exclusão definitiva de sua conta e dos dados sincronizados no servidor, utilize o canal de contato informado na Seção 10. Dados salvos apenas no dispositivo podem ser removidos limpando os dados do navegador ou desinstalando o aplicativo."
        ]),
      new LegalSectionModel(
        "8. Isenção de garantias e limitação de responsabilidade",
        [
          "O LITURG é oferecido \"como está\" e \"conforme disponível\". Na máxima extensão permitida pela legislação brasileira, não nos responsabilizamos por danos indiretos, perda de dados locais causada por limpeza do navegador ou falha do dispositivo, nem por indisponibilidade de redes e serviços de terceiros."
        ]),
      new LegalSectionModel(
        "9. Alterações destes Termos",
        [
          "Estes Termos podem ser atualizados periodicamente. A data da última revisão aparece sempre no topo da página. O uso continuado do aplicativo após alterações relevantes representa ciência e concordância com a versão vigente."
        ]),
      new LegalSectionModel(
        "10. Legislação aplicável, foro e contato",
        [
          "Estes Termos são regidos pelas leis da República Federativa do Brasil, respeitado o foro do domicílio do consumidor quando aplicável.",
          "Responsável: [Nome ou Razão Social do Responsável] · E-mail de contato: [contato@liturg.app]."
        ])
    ],
    RelatedLinkLabel: "Ler Política de Privacidade",
    RelatedLinkHref: "/privacidade");

  /// <summary>
  /// Política de Privacidade do aplicativo LITURG (LGPD — Lei nº 13.709/2018).
  /// </summary>
  public static LegalDocumentModel PrivacyPolicy { get; } = new(
    Kicker: "PRIVACIDADE E LGPD",
    Title: "Política de Privacidade",
    LastUpdatedLabel: "Última atualização: 7 de dezembro de 2026",
    Intro: "Esta Política de Privacidade descreve como o LITURG coleta, utiliza, armazena e protege seus dados pessoais na versão Web (PWA) e nos aplicativos móveis (Android e iOS), em conformidade com a Lei Geral de Proteção de Dados Pessoais (LGPD — Lei nº 13.709/2018).",
    Sections:
    [
      new LegalSectionModel(
        "1. Controlador dos dados",
        [
          "Controlador: [Nome ou Razão Social do Responsável].",
          "Canal de privacidade e Encarregado (DPO): [privacidade@liturg.app]."
        ]),
      new LegalSectionModel(
        "2. Dados coletados e funcionamento offline",
        [
          "O LITURG funciona sem conta para leitura da liturgia, terços e orações. Nesse modo, nenhuma informação pessoal é enviada aos nossos servidores: preferências (tema, escala de texto, vibração tátil no mobile), favoritos, progresso do terço, conquistas, cache da liturgia e escolha de cookies ficam apenas no seu dispositivo (localStorage na Web ou SQLite no Mobile).",
          "Caso você opte por criar uma conta para sincronização entre dispositivos, armazenamos apenas os dados estritamente necessários:"
        ],
        [
          "E-mail (identificador único da conta) e nome de exibição;",
          "Hash criptográfico da senha (ASP.NET Core PasswordHasher — nunca armazenamos senhas em texto puro);",
          "Vínculo com provedor social (Google, Microsoft ou Apple) e identificador técnico do provedor (subject), quando você entra por login social;",
          "Hash do token de atualização (refresh token, validade de 30 dias, rotacionado a cada renovação e revogado ao sair);",
          "Dados devocionais sincronizados: orações favoritas, preferências de tema e escala de leitura, progresso dos terços e histórico de conclusões para conquistas.",
          "Endereço IP processado temporariamente pelo servidor para controle de taxa de requisições (rate limiting) e segurança da API."
        ]),
      new LegalSectionModel(
        "3. Finalidades e bases legais (LGPD)",
        [
          "Tratamos seus dados exclusivamente para finalidades legítimas e transparentes:"
        ],
        [
          "Execução de contrato / serviço solicitado (Art. 7º, V): autenticar sua conta e sincronizar favoritos, preferências, progresso de terços e conquistas;",
          "Legítimo interesse (Art. 7º, IX): proteger a API contra abusos por meio de rate limiting e manter a segurança operacional;",
          "Consentimento expresso (Art. 7º, I): carregar Google Analytics e Google AdSense na versão Web somente se você permitir no aviso de cookies."
        ]),
      new LegalSectionModel(
        "4. Login social (Google, Microsoft e Apple)",
        [
          "Ao escolher entrar com Google, Microsoft ou Apple, o servidor valida criptograficamente o token emitido pelo provedor (OIDC/JWKS) e utiliza apenas o e-mail confirmado, o nome (quando fornecido) e o identificador técnico do provedor para criar ou vincular sua conta.",
          "Não recebemos nem armazenamos a senha da sua conta Google, Microsoft ou Apple. O tratamento realizado por esses provedores segue suas respectivas políticas de privacidade."
        ]),
      new LegalSectionModel(
        "5. Cookies, análise e publicidade (versão Web)",
        [
          "Na versão Web, utilizamos armazenamento local estritamente necessário para o funcionamento do aplicativo (aparência, tamanho do texto, favoritos, progresso do terço, cache de liturgia, sessão da conta e sua escolha de cookies).",
          "Cookies e scripts opcionais de análise (Google Tag Manager / Google Analytics) e anúncios (Google AdSense) permanecem desativados por padrão e só são carregados se você clicar em \"Permitir análise e anúncios\". Você pode alterar ou revogar sua escolha a qualquer momento em Ajustes → Cookies.",
          "No aplicativo móvel (Android e iOS), não há integração com Google Analytics nem com Google AdSense."
        ]),
      new LegalSectionModel(
        "6. Compartilhamento de dados",
        [
          "Não vendemos nem alugamos dados pessoais. O compartilhamento ocorre apenas com provedores de infraestrutura e hospedagem, com o provedor de login social escolhido por você, com Google Analytics/AdSense na Web apenas mediante consentimento, ou para cumprimento de obrigação legal.",
          "As consultas à API pública de liturgia diária são realizadas pelo servidor sem envio de dados pessoais dos usuários."
        ]),
      new LegalSectionModel(
        "7. Segurança e retenção",
        [
          "Adotamos comunicação criptografada HTTPS/TLS em produção, senhas e refresh tokens protegidos por hash, tokens de acesso JWT de curta duração (15 minutos), cabeçalhos no-store nas rotas de conta e rate limiting.",
          "Os dados sincronizados são mantidos enquanto sua conta estiver ativa. Ao solicitar a exclusão da conta, eliminamos ou anonimizamos seus dados pessoais em prazo razoável, ressalvadas obrigações legais."
        ]),
      new LegalSectionModel(
        "8. Seus direitos pela LGPD",
        [
          "Nos termos do art. 18 da LGPD, você pode solicitar confirmação de tratamento, acesso, correção, anonimização, bloqueio, eliminação, portabilidade, informações sobre compartilhamento, revogação do consentimento ou exclusão definitiva da conta pelo e-mail [privacidade@liturg.app]."
        ]),
      new LegalSectionModel(
        "9. Crianças, transferência internacional e alterações",
        [
          "Não coletamos intencionalmente dados de crianças menores de 13 anos sem consentimento dos pais ou responsáveis. Serviços de nuvem, login social ou análise/publicidade consentidos podem processar dados fora do Brasil em conformidade com a LGPD.",
          "Esta Política pode ser atualizada periodicamente, sempre com a data da última revisão indicada no topo desta página."
        ])
    ],
    RelatedLinkLabel: "Ler Termos de Serviço",
    RelatedLinkHref: "/termos");
}
