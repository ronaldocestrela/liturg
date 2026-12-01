# ADR-0005: Clientes falam com o backend somente por HTTP

## Status

Aceito

## Contexto

`agents.md` exige separação estrita: projetos de UI nunca referenciam Infrastructure, EF Core ou SQL Server. O catálogo offline para uso sem rede mora no cliente. É preciso uma verificação objetiva dessa fronteira já na fundação da solution.

## Decisão

- `Liturg.Web` e `Liturg.Mobile` obtêm dados de negócio do `Liturg.ApiHost` **exclusivamente por HTTP** (REST/Minimal APIs), quando houver rede.
- O **catálogo offline** permanece no cliente (embutido) para liturgia, terço e orações quando a API não estiver disponível.
- `Liturg.UI.Razor` é biblioteca visual compartilhada; não referencia projetos de módulo nem pacotes de persistência.
- O repositório mantém o teste de arquitetura `ClientUiBoundaryTests` em `Liturg.Tests.Unit`, que falha se:
  - csproj de cliente referenciar projeto `*Infrastructure` ou pacotes `Microsoft.EntityFrameworkCore*` / `Microsoft.Data.SqlClient`;
  - assemblies compilados de `Liturg.UI.Razor`, `Liturg.Web` e `Liturg.Mobile` (Android) referenciarem assemblies proibidos.

## Consequências

- Novas dependências em clientes passam pelo filtro do teste de arquitetura.
- Abstrações de leitura local (SQLite, cache) nas fases 7 e 8 ficam em projetos cliente ou adapters, não na Infrastructure do servidor.
- O teste exige `dotnet build` antes de `dotnet test` para validar referências de assembly do mobile.