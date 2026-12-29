# Checklist Operacional de Rollout — Desafio da Bíblia em 1 Ano (LITURG)

Este documento orienta a publicação segura do **Desafio de Leitura da Bíblia em 1 Ano** (`Liturg.Modules.Bible`, rota `/biblia` e `/api/v1/biblia/*`) em produção, cobrindo migrations SQL idempotentes, ingestão oficial do texto bíblico via CLI, smoke tests pós-deploy, critérios de Go/No-Go e plano de rollback.

---

## 1. Pré-requisitos de Produção

- [ ] Pipeline `.github/workflows/ci-tests.yml` 100% verde em `Release`:
  - `unit-and-ui-tests` (incluindo `BibleDeploymentGuardTests`, `ClientUiBoundaryTests`, `ModuleStructureAndIsolationTests` e build `Release` de `Liturg.ApiHost`, `Liturg.Web`, `Liturg.Web.Client` e `Liturg.Mobile`).
  - `integration-tests` (incluindo `SqlBibleIngestionAndTextRepositoryTests`, `SqlBibleChallengeRepositoryTests` e `BibleChallengeEndpointsTests` contra SQL Server via Testcontainers).
  - `migration-scripts` validando os **8** arquivos `.idempotent.sql` (incluindo `08-bible.idempotent.sql`).
  - `docker-validation` verde.
- [ ] Backup completo do banco de dados SQL Server 2025 realizado antes da aplicação de migrations e da ingestão.
- [ ] Certificados SSL/TLS válidos em produção (nenhum bypass de certificado compilável em `Release`, validado por `TlsValidationGuardTests`).
- [ ] Arquivo oficial da Bíblia Católica presente e íntegro em `docs/data_fonts/biblia-catolica.json` (**73 livros**, **1.301 capítulos**, **34.746 versículos**, edição *"Bíblia Sagrada Católica (Edição D)"*).

---

## 2. Aplicação da Migration SQL (`schema: bible`)

- [ ] Quando `DATABASE_AUTO_MIGRATE=false`, aplicar o script idempotente `08-bible.idempotent.sql` (gerado por `./scripts/generate-migration-scripts.sh artifacts/migrations` ou baixado do artefato `liturg-sql-migrations` do CI) no SQL Server 2025 de produção **antes** de subir o novo container `Liturg.ApiHost`.
- [ ] Quando `DATABASE_AUTO_MIGRATE=true`, validar nos logs de inicialização do `Liturg.ApiHost` que `BibleDbContext` aplicou as migrations sem erros.
- [ ] Subir as novas imagens de produção:

```bash
docker compose --env-file .env -f docker-compose.prod.yml up -d --build
docker compose -f docker-compose.prod.yml ps
```

---

## 3. Ingestão Oficial do Texto Bíblico (`Liturg.KnowledgeIngestor`)

A ingestão do texto integral da Bíblia no schema `bible` é **idempotente** (usa `ContentHash`, suporta UTF-8 com BOM e aplica reordenação canônica obrigatória via `CatholicBibleCanon`). Execute sempre primeiro com `--dry-run` apontando `ConnectionStrings__Liturg` para o banco alvo:

```bash
# 1. Simulação (dry-run): valida 73 livros, 1.301 capítulos e 34.746 versículos sem gravar
dotnet run --project tools/Liturg.KnowledgeIngestor -- ingest-bible \
  --bible docs/data_fonts/biblia-catolica.json --dry-run

# 2. Ingestão efetiva idempotente no SQL Server
dotnet run --project tools/Liturg.KnowledgeIngestor -- ingest-bible \
  --bible docs/data_fonts/biblia-catolica.json
```

### Validação de Integridade no SQL Server

Confirmar que as tabelas do schema `bible` possuem exatamente o cânon católico completo:

```sql
SELECT
  (SELECT COUNT(*) FROM bible.Books) AS TotalLivros,
  (SELECT COUNT(*) FROM bible.Chapters) AS TotalCapitulos,
  (SELECT SUM(VerseCount) FROM bible.Chapters) AS TotalVersiculos;
-- Esperado: TotalLivros = 73, TotalCapitulos = 1301, TotalVersiculos = 34746
```

---

## 4. Smoke Tests Pós-Deploy

Executar após o deploy e a ingestão oficial:

1. **Acesso deslogado e autenticação:**
   - Abrir `/biblia` sem login no Web/PWA: deve exibir `BibleChallengeGuestScreen` com apresentação sóbria e CTA *"Entrar ou criar conta gratuita"* para `/conta`.
   - `GET /api/v1/biblia/desafio` sem token deve retornar `401 Unauthorized`.
2. **Início do desafio e leitura com cache HTTP:**
   - Com conta autenticada, iniciar um ciclo (`POST /api/v1/biblia/desafio/iniciar` → `201 Created`).
   - Abrir a leitura do dia (`GET /api/v1/biblia/desafio/dias/1`) e consultar um capítulo (`GET /api/v1/biblia/capitulos/1`): confirmar `200 OK`, `Cache-Control: private, max-age=86400`, header `ETag` e retorno `304 Not Modified` quando enviado `If-None-Match`.
   - Confirmar que rotas de progresso pessoal (`/api/v1/biblia/desafio*`) retornam `Cache-Control: no-store`.
3. **Marcação de progresso, Calendário Devocional e Conquistas:**
   - Marcar um capítulo individual (`PUT /api/v1/biblia/desafio/capitulos/1`) e concluir o dia inteiro (`POST /api/v1/biblia/desafio/dias/1/concluir`).
   - Verificar em `/conta?aba=calendario` o registro idempotente do tipo `DESAFIO_BIBLIA` (ex.: *"Desafio da Bíblia — Dia 1 (...)"*).
   - Verificar em `/conta?aba=conquistas` o desbloqueio da conquista **Primeiro Passo na Palavra** e o disparo único do modal celebrativo.
4. **Recálculo de ritmo e histórico de ciclos:**
   - Acionar **Recalcular ritmo** (`POST /api/v1/biblia/desafio/recalcular` com `previewOnly: true` e depois `previewOnly: false`) validando a redistribuição dos capítulos pendentes.
   - Validar visualização da aba **Dias do Plano**, **Livros (73)** (AT 46 / NT 27) e fluxo de **Reiniciar desafio** preservando o ciclo anterior em `GET /api/v1/biblia/desafio/ciclos`.
5. **Cache local, modo offline e identidade visual:**
   - Confirmar pré-carregamento e leitura offline de capítulos já cacheados com o selo discreto `Modo offline` (PWA `localStorage` LRU e Mobile SQLite `bible_chapter_cache`).
   - Confirmar ausência de regressão nos temas *Pergaminho* e *Vigília*, nas 4 escalas de leitura (`0,92`, `1,0`, `1,15`, `1,3`) e no modo offline de Liturgia, Terços e Orações.
6. **OpenAPI, Scalar e Rate Limiting:**
   - Confirmar os 10 endpoints do grupo `Bíblia` em `/openapi/v1.json` e na interface **Scalar**.
   - Confirmar que excesso de requisições nas rotas `/api/v1/biblia/*` respeita a política `autenticado` retornando `429 Too Many Requests` em `ProblemDetails`.

---

## 5. Critérios Objetivos de Go / No-Go

| Verificação | Critério de Aprovação | Como Validar |
| :--- | :--- | :--- |
| Corpus bíblico ingerido | `73` livros, `1.301` capítulos, `34.746` versículos | Consulta SQL no schema `bible` + saída do `ingest-bible` |
| Autenticação e isolamento | `401` deslogado em `/api/v1/biblia/*`; `Cache-Control: no-store` no progresso | Smoke test + `BibleChallengeEndpointsTests` |
| Integração com Conta | Dia concluído aparece em `/conta?aba=calendario` (`DESAFIO_BIBLIA`) e `/conta?aba=conquistas` | Smoke test autenticado |
| Cache HTTP e local | `ETag` / `304` em `/api/v1/biblia/capitulos/{id}` e leitura offline do cache LRU/SQLite | DevTools / inspeção de rede + teste offline |
| Saúde dos containers | `sqlserver`, `api`, `web` e `backoffice` em estado `healthy` | `docker compose -f docker-compose.prod.yml ps` |
| Suíte TDD no CI | 100% verde (`Unit`, `UI`, `Integration`, 8 scripts SQL, Docker) | GitHub Actions (`ci-tests.yml`) |

---

## 6. Plano de Rollback

1. **Rollback de versão da aplicação (sem impacto destrutivo no banco):**
   - Reverter as imagens Docker `liturg-api` e `liturg-web` para a tag estável anterior e executar:
     ```bash
     docker compose --env-file .env -f docker-compose.prod.yml up -d
     ```
   - A migration `08-bible.idempotent.sql` cria exclusivamente o schema isolado `bible`, sendo puramente aditiva; não é necessário executar rollback destrutivo no SQL Server durante a reversão da aplicação.
   - Os registros `DESAFIO_BIBLIA` já gravados no log append-only de `/conta/atividades` permanecem preservados sem quebrar versões anteriores do banco.
2. **Reingestão corretiva do texto bíblico (se necessário):**
   - Caso seja detectado qualquer problema no arquivo fonte, corrigir o JSON e reexecutar `ingest-bible --dry-run` seguido de `ingest-bible`: o upsert por `ContentHash` atualiza apenas os capítulos alterados sem afetar os ciclos ou conclusões dos usuários.
