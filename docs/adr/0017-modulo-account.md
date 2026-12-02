# ADR-0017: Quarto módulo Account e schema account

## Status

Aceito

## Contexto

A Fase 9 exige cadastro, autenticação e sincronização de favoritos, progresso do terço e preferências sem tornar a leitura pública dependente de login. O [ADR-0002](0002-monolito-modular.md) descrevia apenas três módulos de domínio (Liturgy, Rosary, Prayers). Conta e dados por usuário são um bounded context distinto: não pertencem ao catálogo de orações nem ao roteiro do terço.

## Decisão

- A solution ganha o quarto módulo **Account** com os quatro projetos padrão: Domain, Application, Infrastructure e Api.
- O SQL Server usa o schema **`account`** para usuários, tokens de atualização, vínculos de provedor externo e documentos sincronizados.
- O módulo **não** referencia Liturgy, Rosary nem Prayers. Referências a orações e terços são strings opacas validadas apenas nos clientes (roteiro já presente no domínio Rosary no cliente).
- O grafo de referências segue o ADR-0002 (Api → Application; Infrastructure → Application + Domain; `Liturg.ApiHost` compõe Api + Infrastructure).
- Clientes continuam sem referência a Account, Infrastructure ou EF Core (ADR-0005).

## Consequências

- [agents.md](../../agents.md) e o README passam a listar quatro módulos.
- O texto do ADR-0002 que afirmava “três módulos” permanece histórico; novos trabalhos devem citar este ADR para o contexto Account.
- Migrações do módulo rodam junto com as demais na subida do host.