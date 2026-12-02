# ADR-0018: Identidade, JWT e dado pessoal

## Status

Aceito

## Contexto

A Fase 9 exige conta própria e login social (Google, Microsoft e Apple) convergindo na mesma conta, com web e mobile enviando somente `Authorization: Bearer` nas rotas de conta. É necessário registrar o que é dado pessoal e como tokens e provedores se comportam.

## Decisão

- **Dado pessoal** persistido no LITURG: **e-mail** (identificador único da conta) e **nome de exibição**. Não há foto de perfil nesta fase.
- **Conta própria:** cadastro com e-mail, senha (hash com `PasswordHasher` do ASP.NET Core, sem armazenar senha em texto) e nome. Login por e-mail e senha. Definição de senha permitida para quem entrou só por provedor externo.
- **Provedores:** Google, Microsoft e Apple. O cliente envia o **id token** do provedor; o host valida assinatura e emissor via `IExternalIdentityVerifier` (implementação real na Infrastructure; substituível em testes).
- **Vínculo:** se o e-mail atestado pelo provedor já existir, a entrada externa associa-se à conta existente. Cadastro anônimo com e-mail já usado retorna `account.email_taken` (`Conflict`, HTTP 422) sem gravar senha.
- **Tokens emitidos pelo host:** JWT de **acesso** (padrão **15 minutos**, configurável em `Account:Jwt:AccessLifetimeMinutes`) e **refresh** (padrão **30 dias**, `Account:Jwt:RefreshLifetimeDays`). Apenas o **hash** do refresh fica no banco; rotação a cada uso de `POST /conta/atualizar-token`. Revogação em `POST /conta/sair`.
- **Configuração:** segredo JWT em `Account:Jwt:SigningKey` (obrigatório em produção). Client ids e segredos de provedores em configuração; ausência de configuração de um provedor faz a rota social retornar falha previsível (`account.provider_unavailable`), não exceção não tratada.
- Leitura pública (`/liturgia`, `/tercos`, `/oracoes`) permanece **sem** autenticação.

## Consequências

- Rate limit `credencial` (10/min por IP) em cadastro, entrada e refresh; `autenticado` (60/min por usuário) nas rotas sincronizadas (ADR-0012 complementado na implementação).
- Testes de integração usam verificador externo falso que aceita tokens de teste determinísticos.