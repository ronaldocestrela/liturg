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
    Intro: "Estes Termos de Serviço regulam o acesso e o uso do aplicativo e da plataforma web LITURG (https://liturg.app — Web/PWA, Android e iOS). Ao utilizar o LITURG, você declara ter lido e concordado com estes Termos e com a nossa Política de Privacidade.",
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
          "A marca LITURG, o código-fonte, o design visual, os ícones e a organização editorial pertencem ao responsável pelo projeto ou são usados sob licenças aplicáveis. As orações tradicionais da Igreja são de domínio tradicional/público e os textos bíblicos e litúrgicos pertencem aos seus respectivos titulares.",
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
          "Você pode encerrar sua sessão ou deixar de usar o LITURG a qualquer momento. Para solicitar a exclusão definitiva de sua conta e dos dados sincronizados no servidor, envie um e-mail para privacidade@liturg.app. Dados salvos apenas no dispositivo podem ser removidos limpando os dados do navegador ou desinstalando o aplicativo."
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
          "Responsável: Equipe LITURG · E-mail de contato: contato@liturg.app · Site oficial: https://liturg.app."
        ])
    ],
    RelatedLinkLabel: "Ler Política de Privacidade",
    RelatedLinkHref: "/privacidade");

  /// <summary>
  /// Política de Privacidade do aplicativo LITURG (LGPD — Lei nº 13.709/2018 e diretrizes Google OAuth).
  /// </summary>
  public static LegalDocumentModel PrivacyPolicy { get; } = new(
    Kicker: "PRIVACIDADE E LGPD",
    Title: "Política de Privacidade",
    LastUpdatedLabel: "Última atualização: 7 de dezembro de 2026",
    Intro: "Esta Política de Privacidade descreve detalhadamente como o aplicativo LITURG (https://liturg.app — versão Web/PWA e aplicativos móveis Android e iOS) coleta, acessa, utiliza, armazena, compartilha e protege os dados pessoais dos usuários, em conformidade com a Lei Geral de Proteção de Dados Pessoais (LGPD — Lei nº 13.709/2018) e com as políticas de dados de usuário dos serviços de autenticação social (incluindo Google OAuth).",
    Sections:
    [
      new LegalSectionModel(
        "1. Identificação do controlador e canal de contato",
        [
          "O controlador responsável pelo tratamento dos dados pessoais coletados no aplicativo LITURG é a Equipe LITURG (https://liturg.app).",
          "Para dúvidas sobre privacidade, solicitações de acesso, correção ou exclusão de conta e dados (LGPD / Encarregado de Dados), entre em contato pelo e-mail: privacidade@liturg.app."
        ]),
      new LegalSectionModel(
        "2. Dados coletados e uso sem conta (offline-first)",
        [
          "O LITURG funciona gratuitamente e sem exigência de cadastro para leitura da liturgia diária, terços guiados e orações tradicionais. Nesse modo anônimo, nenhum dado pessoal é enviado aos nossos servidores: preferências de aparência (Sistema, Pergaminho ou Vigília), escala do texto, vibração tátil no celular, orações favoritas, progresso do terço, histórico local de conquistas, cache da liturgia e escolha de cookies ficam armazenados apenas localmente no dispositivo do usuário (localStorage na Web ou banco SQLite no aplicativo móvel).",
          "Quando você opta voluntariamente por criar uma conta para sincronizar seus dados entre dispositivos, coletamos e armazenamos apenas os dados mínimos necessários:"
        ],
        [
          "Dados cadastrais: endereço de e-mail (identificador único da conta) e nome de exibição;",
          "Credenciais de acesso próprio: quando você define senha, armazenamos exclusivamente o hash criptográfico gerado pelo ASP.NET Core PasswordHasher (nunca armazenamos senhas em texto puro);",
          "Vínculo de autenticação social: provedor escolhido (Google, Microsoft ou Apple) e identificador técnico único emitido pelo provedor (claim sub);",
          "Tokens de sessão: armazenamos apenas o hash criptográfico do token de atualização (refresh token), com validade de 30 dias, rotação automática e revogação ao sair;",
          "Dados devocionais sincronizados: identificadores das orações favoritas, preferências de aparência e tamanho de texto, progresso atual dos terços e registro de conclusões de terços (utilizado para exibir conquistas);",
          "Dados técnicos de segurança: endereço IP processado temporariamente pelo servidor para controle de taxa de requisições (rate limiting) e prevenção de abusos."
        ]),
      new LegalSectionModel(
        "3. Dados de usuário do Google (Google Sign-In / OAuth) e Uso Limitado",
        [
          "Quando você escolhe entrar no LITURG usando sua Conta Google, solicitamos exclusivamente os escopos básicos de identidade OpenID Connect: openid, email e profile.",
          "Os dados recebidos do Google limitam-se ao seu endereço de e-mail verificado, nome de exibição e identificador técnico único da conta Google (sub), validados criptograficamente via OIDC/JWKS no servidor do LITURG. Não acessamos Gmail, Google Drive, contatos, agenda, fotos ou quaisquer outros dados da sua Conta Google.",
          "Como utilizamos os dados do Google: exclusivamente para autenticar sua identidade, criar ou vincular sua conta no LITURG, exibir seu nome e e-mail na tela de Conta e sincronizar suas orações favoritas, progresso dos terços, conquistas e preferências de leitura entre dispositivos.",
          "Divulgação de Uso Limitado (Google API Services User Data Policy): o uso e a transferência pelo LITURG de informações recebidas das APIs do Google obedecem à Política de Dados de Usuário dos Serviços de API do Google, incluindo os requisitos de Uso Limitado. Não vendemos dados de usuários do Google, não os utilizamos para publicidade direcionada, perfilamento comercial ou treinamento de modelos de IA, e não os transferimos a terceiros, exceto quando estritamente necessário para hospedagem segura do serviço ou cumprimento de obrigação legal."
        ]),
      new LegalSectionModel(
        "4. Login social com Microsoft e Apple",
        [
          "Ao entrar com Microsoft ou Apple, o servidor valida criptograficamente o id_token emitido pelo provedor (OIDC/JWKS) e utiliza apenas o e-mail confirmado, o nome (quando fornecido) e o identificador técnico do provedor para localizar ou criar sua conta no LITURG.",
          "Não recebemos nem armazenamos a senha da sua conta Google, Microsoft ou Apple. O tratamento realizado diretamente por esses provedores é regido pelas respectivas políticas de privacidade de Google, Microsoft e Apple."
        ]),
      new LegalSectionModel(
        "5. Finalidades e bases legais do tratamento (LGPD)",
        [
          "Todo tratamento de dados pessoais realizado pelo LITURG apoia-se em bases legais previstas na LGPD (Lei nº 13.709/2018):"
        ],
        [
          "Execução de contrato ou serviço solicitado pelo titular (Art. 7º, V): criar e autenticar sua conta e sincronizar favoritos, preferências, progresso de terços e conquistas;",
          "Legítimo interesse (Art. 7º, IX): proteger a API e a infraestrutura contra abusos por meio de rate limiting e medidas de segurança;",
          "Consentimento expresso do titular (Art. 7º, I): carregar Google Analytics e Google AdSense na versão Web somente se você permitir explicitamente no aviso de cookies."
        ]),
      new LegalSectionModel(
        "6. Cookies, análise de audiência e anúncios (versão Web)",
        [
          "Na versão Web (https://liturg.app), utilizamos armazenamento local estritamente necessário para o funcionamento do aplicativo (aparência, escala de leitura, favoritos, progresso do terço, cache de liturgia, sessão da conta e sua preferência de cookies).",
          "Scripts e cookies opcionais de análise (Google Tag Manager / Google Analytics) e publicidade (Google AdSense) permanecem desativados por padrão e só são carregados se você clicar em \"Permitir análise e anúncios\". Você pode alterar ou revogar sua escolha a qualquer momento em Ajustes → Cookies.",
          "Os dados de conta obtidos via Google Sign-In nunca são compartilhados com Google AdSense nem usados para segmentação de anúncios. Nos aplicativos móveis (Android e iOS), não há integração com Google Analytics nem com Google AdSense."
        ]),
      new LegalSectionModel(
        "7. Compartilhamento de dados pessoais",
        [
          "Não vendemos, alugamos nem comercializamos dados pessoais. O compartilhamento ocorre apenas nas seguintes hipóteses estritas:"
        ],
        [
          "Provedores de infraestrutura e hospedagem: servidores e banco de dados que executam o LITURG sob medidas técnicas de segurança;",
          "Provedores de autenticação social: Google, Microsoft ou Apple, exclusivamente quando você acionar a opção de login social;",
          "Google Analytics e Google AdSense (somente Web): exclusivamente se você conceder consentimento expresso no aviso de cookies;",
          "Obrigações legais: cumprimento de lei, regulamentação ou ordem judicial válida."
        ]),
      new LegalSectionModel(
        "8. Segurança, armazenamento e retenção dos dados",
        [
          "Protegemos seus dados com comunicação criptografada HTTPS/TLS em produção, armazenamento de senhas e refresh tokens apenas em formato hash criptográfico, tokens de acesso JWT com expiração curta (15 minutos), cabeçalhos Cache-Control: no-store nas rotas de conta e rate limiting.",
          "Retemos os dados da sua conta enquanto ela permanecer ativa para prestação da sincronização. Caso você solicite a exclusão da conta, removeremos ou anonimizaremos seus dados pessoais (incluindo e-mail, nome, vínculos sociais, tokens e registros sincronizados) de nossos servidores em até 15 dias, ressalvadas hipóteses legais de guarda obrigatória."
        ]),
      new LegalSectionModel(
        "9. Direitos do titular e exclusão de conta (LGPD)",
        [
          "Nos termos do art. 18 da LGPD, você tem direito a solicitar confirmação de tratamento, acesso, correção de dados incompletos ou inexatos, anonimização, bloqueio ou eliminação, portabilidade, informações sobre compartilhamento, revogação do consentimento e petição perante a Autoridade Nacional de Proteção de Dados (ANPD).",
          "Para exercer seus direitos ou solicitar a exclusão definitiva da sua conta e de todos os dados vinculados (inclusive de login Google, Microsoft ou Apple), envie um e-mail para privacidade@liturg.app informando o endereço de e-mail cadastrado. Você também pode revogar o acesso do LITURG diretamente nas configurações de segurança da sua Conta Google."
        ]),
      new LegalSectionModel(
        "10. Crianças, transferência internacional e alterações",
        [
          "O LITURG não coleta intencionalmente dados pessoais de crianças menores de 13 anos sem autorização dos pais ou responsáveis legais. Caso identifique cadastro indevido, contate privacidade@liturg.app para remoção imediata.",
          "Provedores de nuvem e autenticação social (Google, Microsoft e Apple) podem processar dados fora do Brasil observando salvaguardas compatíveis com a LGPD.",
          "Esta Política de Privacidade pode ser atualizada periodicamente, sempre com a data da última atualização indicada no topo desta página."
        ])
    ],
    RelatedLinkLabel: "Ler Termos de Serviço",
    RelatedLinkHref: "/termos");

  /// <summary>
  /// Página institucional Sobre o LITURG (<c>/sobre</c>).
  /// </summary>
  public static LegalDocumentModel About { get; } = new(
    Kicker: "INSTITUCIONAL",
    Title: "Sobre o LITURG",
    LastUpdatedLabel: "Última atualização: 31 de dezembro de 2026",
    Intro: "Propósito do projeto, fontes dos textos litúrgicos e compromisso com uma leitura orante serena.",
    Sections:
    [
      new LegalSectionModel(
        "1. O que é o LITURG",
        [
          "O LITURG é um aplicativo católico independente pensado para acompanhar a vida diária de oração sem distrações: Liturgia Diária, Santo Terço guiado conta por conta, catálogo de orações tradicionais da Igreja e Desafio da Bíblia em 1 Ano.",
          "A interface foi desenhada em torno de dois modos de leitura — Pergaminho (claro) e Vigília (escuro) — com tipografia legível, contraste confortável e suporte completo a uso offline como aplicativo Web (PWA) e nos aplicativos móveis."
        ]),
      new LegalSectionModel(
        "2. Origem dos textos e fidelidade litúrgica",
        [
          "Os textos da Liturgia Diária acompanham o calendário litúrgico brasileiro (CNBB), com cache local e catálogo offline alternativo quando não há conexão com a internet. Para celebrações litúrgicas oficiais, recomenda-se sempre a consulta aos livros litúrgicos oficiais da Igreja.",
          "O catálogo de orações tradicionais e os roteiros do Santo Terço e terços devocionais são mantidos de forma curada pela equipe do LITURG, com revisão contínua de ortografia e clareza."
        ]),
      new LegalSectionModel(
        "3. Uso gratuito, sustentabilidade e privacidade",
        [
          "A leitura da Liturgia Diária, dos Terços, das Orações tradicionais e do Desafio da Bíblia permanece acessível gratuitamente. Para sustentar a infraestrutura do projeto, o LITURG conta com assinatura opcional (que remove anúncios e libera recursos adicionais como áudio e assistente) e exibição discreta de publicidade na Web mediante consentimento de cookies.",
          "Respeitamos integralmente a LGPD: não vendemos dados pessoais e nunca exibimos anúncios para assinantes pagos ou em telas sem conteúdo editorial."
        ])
    ],
    RelatedLinkLabel: "Fale conosco",
    RelatedLinkHref: "/contato");

  /// <summary>
  /// Página institucional de Contato (<c>/contato</c>).
  /// </summary>
  public static LegalDocumentModel Contact { get; } = new(
    Kicker: "ATENDIMENTO E SUPORTE",
    Title: "Contato",
    LastUpdatedLabel: "Última atualização: 31 de dezembro de 2026",
    Intro: "Canais oficiais da equipe LITURG para suporte, sugestões, correções de texto e solicitações de privacidade.",
    Sections:
    [
      new LegalSectionModel(
        "1. Suporte geral, dúvidas e sugestões",
        [
          "Para dúvidas sobre o aplicativo, relato de problemas técnicos, sugestões de melhoria ou correções em orações e leituras, escreva para: contato@liturg.app.",
          "Nosso prazo estimado de resposta é de até 3 dias úteis."
        ]),
      new LegalSectionModel(
        "2. Privacidade, LGPD e exclusão de conta",
        [
          "Para solicitações relacionadas à Lei Geral de Proteção de Dados (LGPD), acesso, correção ou exclusão definitiva de conta e dados sincronizados, entre em contato diretamente com nosso canal de privacidade: privacidade@liturg.app.",
          "Consulte também nossa Política de Privacidade em /privacidade e os Termos de Serviço em /termos."
        ]),
      new LegalSectionModel(
        "3. Informações oficiais do projeto",
        [
          "Responsável: Equipe LITURG · Site oficial: https://liturg.app · E-mail geral: contato@liturg.app · Privacidade (LGPD): privacidade@liturg.app."
        ])
    ],
    RelatedLinkLabel: "Sobre o LITURG",
    RelatedLinkHref: "/sobre");
}
