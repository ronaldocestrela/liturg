# Política de Privacidade — LITURG

**Última atualização:** 7 de dezembro de 2026

Esta Política de Privacidade explica como o **LITURG** coleta, utiliza, armazena e protege os dados pessoais dos usuários na versão Web (PWA) e nos aplicativos móveis (Android e iOS), em conformidade com a **Lei Geral de Proteção de Dados Pessoais (LGPD — Lei nº 13.709/2018)**.

---

## 1. Controlador dos dados

- **Controlador:** Equipe LITURG
- **E-mail para assuntos de privacidade e LGPD (Encarregado / DPO):** privacidade@liturg.app
- **Site oficial:** https://liturg.app

---

## 2. Quais dados coletamos e como o aplicativo funciona

O LITURG foi projetado com foco em privacidade e uso offline. A coleta de dados varia conforme o modo de utilização:

### 2.1. Uso sem conta (anônimo)
Você pode ler a liturgia diária, rezar os terços guiados e consultar as orações tradicionais **sem criar conta e sem enviar dados pessoais aos nossos servidores**.

Nesse modo, suas preferências e registros ficam salvos **apenas localmente no seu dispositivo** (`localStorage` na versão Web ou banco SQLite local no aplicativo móvel):
- aparência escolhida (Sistema, Pergaminho ou Vigília) e escala do tamanho do texto;
- preferência de vibração tátil ao avançar contas do terço (no aplicativo móvel);
- lista de orações favoritas, progresso do terço atual, histórico local de conclusões e conquistas;
- cache local da liturgia diária para leitura rápida e uso offline;
- escolha de consentimento de cookies (na versão Web).

### 2.2. Uso com conta e sincronização (opcional)
Se você optar por criar uma conta no LITURG para sincronizar seus dados entre dispositivos, armazenamos em nossos servidores:

- **Dados cadastrais:** endereço de **e-mail** (identificador único da conta) e **nome de exibição**;
- **Credenciais de autenticação:** quando você define uma senha, armazenamos apenas o **hash criptográfico** da senha (gerado pelo `PasswordHasher` do ASP.NET Core; nunca armazenamos senhas em texto puro);
- **Vínculo com provedor social (se aplicável):** nome do provedor escolhido (**Google**, **Microsoft** ou **Apple**) e o identificador técnico único emitido por esse provedor (`subject`);
- **Tokens de sessão:** armazenamos apenas o **hash criptográfico** do token de atualização (*refresh token*), com validade padrão de 30 dias, rotação automática a cada renovação e revogação imediata quando você sai da conta;
- **Dados devocionais sincronizados:** identificadores das suas orações favoritas, preferências de aparência e escala de leitura, progresso atual por tipo de terço e registro de conclusões de terços (utilizado para exibir suas conquistas).

O LITURG **não coleta** foto de perfil, localização precisa (GPS), contatos, dados bancários ou documentos civis.

### 2.3. Dados técnicos de segurança
Para proteger a API contra abusos e manter a disponibilidade do serviço, o servidor processa temporariamente o endereço IP nas requisições para fins de controle de taxa (*rate limiting*) e segurança operacional.

---

## 3. Finalidades e bases legais (LGPD)

Tratamos dados pessoais apenas para finalidades legítimas e específicas, com fundamento na LGPD:

| Finalidade | Dados envolvidos | Base legal (LGPD) |
| --- | --- | --- |
| Criar, autenticar e manter sua conta | E-mail, nome de exibição, hash de senha ou vínculo social, hash de refresh token | Execução de contrato / serviço solicitado pelo titular (Art. 7º, V) |
| Sincronizar favoritos, preferências, terços e conquistas entre dispositivos | Favoritos, aparência, escala de leitura, progresso e conclusões de terços | Execução de contrato / serviço solicitado pelo titular (Art. 7º, V) |
| Proteger a infraestrutura e prevenir abusos (*rate limiting*) | Endereço IP e metadados técnicos da requisição | Legítimo interesse para segurança do serviço (Art. 7º, IX) |
| Medir audiência e exibir anúncios na versão Web | Dados de navegação e cookies do Google Analytics e Google AdSense | **Consentimento expresso** do usuário (Art. 7º, I), revogável a qualquer momento |

---

## 4. Login social (Google, Microsoft e Apple) e Uso Limitado de Dados do Google

Quando você escolhe entrar com **Google**, **Microsoft** ou **Apple**:

- No caso do **Google Sign-In (OAuth / OpenID Connect)**, solicitamos exclusivamente os escopos básicos de identidade (`openid`, `email` e `profile`) para obter seu **e-mail verificado**, **nome de exibição** e **identificador técnico único** (`sub`). Não acessamos Gmail, Google Drive, agenda, contatos, fotos ou quaisquer outros dados da sua Conta Google;
- O servidor valida criptograficamente o `id_token` emitido pelo provedor (OIDC/JWKS) e utiliza esses dados exclusivamente para autenticar sua identidade, criar ou vincular sua conta no LITURG e sincronizar favoritos, progresso dos terços, conquistas e preferências de leitura entre dispositivos;
- Caso já exista uma conta no LITURG com o mesmo e-mail confirmado, o login social é vinculado automaticamente à conta existente;
- Não recebemos nem armazenamos a senha da sua conta Google, Microsoft ou Apple;
- **Uso Limitado (Google API Services User Data Policy):** o uso e a transferência pelo LITURG de informações recebidas das APIs do Google obedecem à Política de Dados de Usuário dos Serviços de API do Google, incluindo os requisitos de Uso Limitado. Não vendemos dados de usuários do Google, não os utilizamos para publicidade direcionada ou treinamento de modelos de IA, e não os transferimos a terceiros, salvo quando estritamente necessário para hospedagem segura ou obrigação legal.

O tratamento realizado diretamente por esses provedores segue suas respectivas políticas de privacidade:
- Google: https://policies.google.com/privacy
- Microsoft: https://privacy.microsoft.com/pt-br/privacystatement
- Apple: https://www.apple.com/br/legal/privacy/

---

## 5. Cookies, análise e publicidade (versão Web)

Na versão Web do LITURG, dividimos os mecanismos de armazenamento em duas categorias:

1. **Estritamente necessários:** armazenamento local (`localStorage`) indispensável para o funcionamento do aplicativo (tema, tamanho da fonte, favoritos, progresso do terço, cache de liturgia, sessão da conta e registro da sua escolha de cookies). Por serem essenciais ao serviço solicitado, não exigem consentimento prévio.
2. **Análise e anúncios (opcionais):** **Google Tag Manager / Google Analytics** e **Google AdSense**. Esses scripts **não são carregados por padrão** e só são ativados se você clicar em **"Permitir análise e anúncios"** no aviso de cookies.

Você pode alterar ou revogar sua escolha a qualquer momento em **Ajustes → Cookies → Alterar escolha**. Se recusar ou revogar o consentimento, o LITURG continuará funcionando normalmente.

Na versão atual do aplicativo móvel (Android e iOS), não há integração com Google Analytics nem com Google AdSense.

---

## 6. Compartilhamento de dados

**Não vendemos nem alugamos seus dados pessoais.** O compartilhamento ocorre apenas quando estritamente necessário:

- **Infraestrutura e hospedagem:** provedores de servidor e banco de dados que hospedam o LITURG sob medidas técnicas de segurança;
- **Provedores de login social:** Google, Microsoft ou Apple, somente quando você acionar a opção de entrada social;
- **Google Analytics e Google AdSense (Web):** exclusivamente se você conceder consentimento explícito para cookies de análise e anúncios;
- **Cumprimento de obrigação legal ou ordem judicial:** quando exigido por autoridade competente.

As consultas à API pública de liturgia diária são feitas pelo servidor sem envio de dados pessoais identificáveis dos usuários.

---

## 7. Armazenamento, segurança e retenção

Adotamos medidas técnicas e administrativas adequadas para proteger os dados pessoais contra acessos não autorizados, perda ou alteração indevida, incluindo:

- comunicação criptografada via **HTTPS/TLS** em produção;
- armazenamento de senhas e tokens de atualização exclusivamente em formato **hash**;
- tokens de acesso (JWT) de curta duração (15 minutos) e cabeçalhos `Cache-Control: no-store` nas respostas da API de conta;
- controle de taxa de requisições (*rate limiting*) nas rotas de autenticação e sincronização.

Os dados da conta são mantidos enquanto sua conta permanecer ativa ou pelo prazo necessário ao cumprimento de obrigações legais. Ao solicitar a exclusão da conta, removeremos ou anonimizaremos seus dados pessoais de nossos servidores dentro de prazo razoável, ressalvadas hipóteses legais de guarda.

---

## 8. Seus direitos como titular de dados (LGPD)

Nos termos do artigo 18 da LGPD, você tem direito a solicitar, a qualquer momento:

- confirmação da existência de tratamento de seus dados pessoais;
- acesso aos dados pessoais mantidos sobre você;
- correção de dados incompletos, inexatos ou desatualizados;
- anonimização, bloqueio ou eliminação de dados desnecessários, excessivos ou tratados em desconformidade com a lei;
- portabilidade dos dados, conforme regulamentação aplicável;
- eliminação dos dados pessoais tratados com base no seu consentimento, bem como a revogação do consentimento;
- informação sobre as entidades com as quais compartilhamos dados;
- oposição ao tratamento realizado em desconformidade com a LGPD e petição perante a Autoridade Nacional de Proteção de Dados (ANPD).

Para exercer qualquer desses direitos ou solicitar a exclusão definitiva de sua conta, envie um e-mail para **privacidade@liturg.app** informando o endereço de e-mail cadastrado na conta. Os dados sincronizados são removidos ou anonimizados em até 15 dias, ressalvadas obrigações legais. Você também pode revogar o acesso do LITURG a qualquer momento nas configurações de segurança da sua Conta Google.

---

## 9. Crianças e adolescentes

O LITURG não coleta intencionalmente dados pessoais de crianças menores de 13 anos sem o consentimento dos pais ou responsáveis legais. Caso identifique que um menor cadastrou uma conta sem a devida autorização, entre em contato conosco para que possamos remover os dados prontamente.

---

## 10. Transferência internacional de dados

Eventuais provedores de nuvem, autenticação social (Google, Microsoft, Apple) ou serviços opcionais de análise e anúncios (Google Analytics e Google AdSense, quando consentidos) podem processar dados em servidores localizados fora do Brasil, sempre observando salvaguardas compatíveis com a LGPD.

---

## 11. Alterações desta Política

Esta Política de Privacidade pode ser atualizada periodicamente. Sempre que houver alterações relevantes, atualizaremos a data no topo desta página e disponibilizaremos a nova versão no aplicativo e no site.

---

## 12. Contato

Dúvidas, solicitações de privacidade ou pedidos de exclusão de conta podem ser enviados para:

- **Responsável / Controlador:** Equipe LITURG
- **E-mail de privacidade (LGPD):** privacidade@liturg.app
- **Site oficial:** https://liturg.app
