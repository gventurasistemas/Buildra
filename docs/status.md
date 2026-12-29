# DataBuildra — status oficial do progresso

## Demanda documental: prompts SQL Server / dbt Core 1.8.9 (29/12/2026)

### BR-00 — Estado atual: aprovada no escopo local; SQL Server físico pendente

Nesta retomada, Python 3.11.9 foi instalado em escopo de usuário e o virtualenv
foi criado em `tmp/dbt-core-1.8.9-sqlserver-1.8.7/.venv`. `importlib.metadata`,
imports, `pip check`, `dbt --version` e `pyodbc` passaram com Core 1.8.9 e
adapter SQL Server 1.8.7.

Foi criada fixture SQL Server sanitizada em `tmp/dbt-core-1.8.9-sqlserver-1.8.7/fixture`,
com perfil fictício, `ODBC Driver 18 for SQL Server` e modelo sintético. O
comando `dbt --no-send-anonymous-usage-stats parse --project-dir
tmp/dbt-core-1.8.9-sqlserver-1.8.7/fixture --profiles-dir
tmp/dbt-core-1.8.9-sqlserver-1.8.7/fixture --target dev --no-write-json`
foi corrigido para o caminho efetivo e executado com código 0, reportando
`Running with dbt=1.8.9` e `Registered adapter: sqlserver=1.8.7`. Não houve
conexão física nem segredo.

**Aceite BR-00:** aprovado para identidade, dependências, ODBC e parse offline.
Validação física de SQL Server continua explicitamente pendente e não é
necessária para liberar BR-01, que deve manter suas próprias células físicas
como bloqueadas caso o laboratório não esteja disponível.

### BR-01 — Estado atual: aprovada

Defeito reproduzido e corrigido: `--profiles-dir` era reconhecido pela CLI,
mas não era propagado para `DbtProjectImporter`/`DbtProjectLoader`, que sempre
abriam `profiles.yml` na raiz do projeto. A correção propaga o diretório
explicitamente e mantém target explícito; diretório ausente ou arquivo ausente
falha claramente.

Arquivos alterados: `src/DataBuildra.Loader/DbtProjectImporter.cs`,
`src/DataBuildra.Loader/DbtProjectLoader.cs`, `src/DataBuildra.Cli/Program.cs` e
`tests/DataBuildra.Tests/DbtProjectImporterTests.cs`.

Evidências:

- teste focado do importer: 10/10 aprovados, 0 falhos, 0 ignorados;
- testes da CLI: 20/20 aprovados, 0 falhos, 0 ignorados;
- `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror -m:1`: código 0, 0 avisos, 0 erros;
- `git diff --check`: código 0.

O aceite completo permanece pendente: ainda não foi implementado/testado o
fluxo específico de `packages.yml` dbt (`package: dbt-labs/dbt_utils`, lock,
macro/teste/dispatch e modo offline explícito). BR-02 não inicia até fechar
essa parte de BR-01.

Atualização: o candidato agora detecta `package:` e falha explicitamente sem
falso sucesso quando não há pacote verificado. O teste
`RejectsDbtPackageDeclarationInsteadOfReportingFalseSuccess` foi incluído;
conjunto focado PackageResolver/importer/CLI passou 39/39, sem ignorados.
Na referência, o trust store do Python foi corrigido com `python-certifi-win32`
no virtualenv isolado, sem desabilitar TLS. `requests` para o registry retornou
HTTP 200 e `dbt deps` com Core 1.8.9/adapter 1.8.7 terminou com código 0,
instalando `dbt-labs/dbt_utils` 1.3.0 e gerando `package-lock.yml`. O pacote
foi mantido separado do runtime DataBuildra.

**Aceite BR-01:** aprovado. Perfil externo, target explícito, diagnóstico de
ausência, credenciais sem log, detecção segura de package dbt e resolução
diferencial autorizada foram demonstrados. A próxima etapa permitida é BR-02.

### BR-02 — Estado atual: aprovada no escopo local

Defeito reproduzido no caminho offline: `ModelCompiler.Compile` construía o
contexto Jinja com `project.Profile` em vez do target selecionado. A correção
propaga `targetName` por `CompilationSession` e CLI, inclui o target na chave
de cache e usa o valor no contexto de renderização.

Evidência local final: `TargetNameIsRenderedAndSeparatesWarmCacheEntries`
comprovou renderização distinta para hml/prod com cache aquecido; a suíte
focada de CompilationSession/templates/CLI passou 30/30, sem ignorados; build
Release passou com 0 avisos e 0 erros. Nenhuma paridade além dos testes
executados foi declarada.

**Aceite BR-02:** aprovado no escopo local. Próxima etapa: BR-03.

### BR-03 — Estado atual: aprovada no escopo local

Defeito reproduzido: `Relation` e `AdapterRelation` não possuíam catálogo e o
loader rejeitava `database` na configuração. A correção adicionou catálogo
opcional preservando construtores legados, transportou o database do target
para modelos, fontes e snapshots, aceitou `config(database=...)` e adicionou
quoting SQL Server por componente (`[Catalog].[Schema].[Name]`).

Evidências finais: build Release código 0, 0 avisos/erros; testes focados de
artifact/adapter/importer 23/23 aprovados, 0 falhos, 0 ignorados;
`git diff --check` passou. `DbtArtifactImport` e export preservam relação
de três componentes em manifest/defer, e o teste confirma catálogos distintos
não colidem. **Aceite BR-03:** aprovado no escopo local. Próxima etapa: BR-04.

### BR-04 — Estado atual: aprovada

O transporte de catálogo de fontes foi preservado na relação física e os
artefatos/defer agora aceitam e exportam `database.schema.identifier`, sem
alterar a chave lógica de `source()`. O teste legado de relações defer foi
atualizado para exigir preservação do catálogo.

Validação: build Release código 0, 0 avisos/erros; testes focados de
artifact/adapter/importer 23/23 aprovados, 0 falhos, 0 ignorados; diff check
aprovado. A fixture física BR-04 com duas bases SQL Server homônimas, leitura
exclusiva da base B foi executada fisicamente com código 0: 1/1 aprovado, 0
falhos, 0 ignorados. Foram criados dois bancos descartáveis com `dbo.items`
homônimas e sentinelas A/B; o modelo materializou somente a sentinela B e a
limpeza ocorreu em `finally`. **Aceite BR-04:** aprovado. Próxima etapa: BR-05.

### BR-05 — Estado atual: aprovada

Defeito reproduzido: o wrapper `SELECT * INTO ... FROM (WITH ...)` era
inválido em SQL Server. A materialização mantém o wrapper legado para SQL
comum e, para CTEs, localiza estruturalmente o `SELECT`/`FROM` de nível
superior e insere `INTO` na posição T-SQL válida, preservando comentários,
strings e CTEs internas.

Evidências: testes de materialização/incremental 15/15 aprovados, 0 falhos,
0 ignorados; build Release código 0, 0 avisos/erros; fixture física SQL Server
com CTE inicial materializada e lida com sucesso, 1/1 aprovado, código 0.
**Aceite BR-05:** aprovado. Próxima etapa: BR-06.

### BR-06 — Estado atual: aprovada no escopo local

Validação independente executada: testes de parser/streaming de seed 6/6
aprovados, 0 falhos, 0 ignorados; fixture física SQL Server com
`SqlBulkCopy` 1/1 aprovada, código 0. A CLI agora descobre seeds com
`SearchOption.AllDirectories` e o teste offline `seed` sem `--apply`, com
CSV na raiz e em subdiretório, passou 1/1 sem abrir adapter/conexão.
O conjunto CLI passou 20/20, código 0; build Release passou com 0 avisos e
0 erros, código 0.

**Aceite BR-06:** aprovado no escopo local, com evidência física SQL Server
para carga e evidência offline para validação sem conexão/escrita. A
comparação diferencial dbt 1.8.9/dbt-sqlserver 1.8.7 permanece registrada
como ambiente separado e não foi substituída por outra versão.

### BR-07 — Estado atual: parcial, bloqueada para aceite bilateral

Diagnóstico inicial e reprodução local executados na branch
`docs/sqlserver-core-1-8-correction-prompts`, commit
`7249d000126b52c6e33a1aba96178ec5823a3ed4`, preservando as alterações
anteriores. A implementação existente de incremental SQL Server foi
inspecionada e os testes focados de plano/runtime passaram 10/10; não houve
alteração de código nesta etapa porque a fixture do modelo COORDENADAS_CEP e
a comparação diferencial exigida não estão disponíveis.

O comando executado foi:
`dotnet test tests\DataBuildra.Tests\DataBuildra.Tests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~Incremental" --logger "console;verbosity=minimal"`
Resultado: código 1; 10 aprovados, 1 falho, 0 ignorados. A falha foi o teste
físico PostgreSQL, que terminou com
`DATABUILDRA_POSTGRES_TEST_CONNECTION is required for the physical PostgreSQL suite.`
Isso é bloqueio ambiental externo (PostgreSQL descartável ausente), não falha
do plano SQL Server. O aceite BR-07 permanece bloqueado porque ainda faltam
as sequências A/A/B/nulo, enriquecimento, segunda carga A/B/C, idempotência,
falha/rollback e full-refresh nos dois destinos isolados, além da referência
dbt Core 1.8.9/dbt-sqlserver 1.8.7 e do projeto original.

O estado Git foi confirmado antes da execução: branch
`docs/sqlserver-core-1-8-correction-prompts`, commit
`7249d000126b52c6e33a1aba96178ec5823a3ed4`, com alterações locais já
existentes preservadas. A etapa exige um ambiente isolado com
`dbt-core==1.8.9` e `dbt-sqlserver==1.8.7`; ele não está disponível.

Bloqueio reproduzido: `py -3.11 --version` terminou com código 103 e a
mensagem `No suitable Python runtime found`; o executável isolado esperado
também não existe. Python 3.14.2 está instalado, mas não foi usado como
substituto. O SQL Server descartável ainda não foi identificado; ODBC Driver
17 e 18 estão instalados.

Trabalho local independente executado:

- `dotnet build DataBuildra.slnx --configuration Release --warnaserror -m:1`
  — código 0, 0 avisos, 0 erros;
- `dotnet test tests\DataBuildra.Tests\DataBuildra.Tests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~SqlServerAdapterTests|FullyQualifiedName~DbtProjectImporterTests|FullyQualifiedName~LoaderTests"`
  — código 0, 31 aprovados, 0 falhos, 0 ignorados.
- Revalidação nesta retomada: `dotnet build DataBuildra.slnx --configuration
  Release --no-restore --warnaserror -m:1` — código 0, 0 avisos, 0 erros;
  `dotnet test` focado — código 0, 31 aprovados, 0 falhos, 0 ignorados;
  `git diff --check` — código 0.
- `dotnet test DataBuildra.slnx --configuration Release --no-restore --logger
  "console;verbosity=minimal"` — código 1, 272 aprovados, 12 falhos, 0
  ignorados, 284 totais. Os 12 falhos são bloqueios de infraestrutura:
  referência diferencial ausente e `DATABUILDRA_POSTGRES_TEST_CONNECTION`
  ausente nas suítes físicas PostgreSQL/Worker/Scheduler; não foram tratados
  como falhas funcionais nem como aceite.

Sem o ambiente exigido, não foram comprovados `importlib.metadata`,
`dbt --version`, `pip check`, hashes, parse da fixture ou comparação física.
O detalhamento está em `docs/REFERENCE_SQLSERVER_CORE_1_8.md`. BR-00 não é
aceita ainda: falta parse com fixture SQL Server sanitizada e laboratório
descartável. BR-01 continua aguardando o fechamento desses itens.

Documento concluído na branch `docs/sqlserver-core-1-8-correction-prompts`,
criada de `main` após `git pull --ff-only origin main` (já atualizada no
commit `7249d000126b52c6e33a1aba96178ec5823a3ed4`). A entrega é um PDF de 18
páginas e fonte Markdown, com prompts BR-00 a BR-10 para execução em outro
chat. Especificação e evidências documentais em
`docs/specs/sqlserver-core-1-8-correction-prompts.md`.

Foi incluído o prompt contínuo de retomada em
`docs/prompts/PROMPT_CONTINUO_CORRECOES_DBT_SQLSERVER.md`. Ele fixa a raiz do
projeto, a leitura obrigatória dos documentos, a ordem BR-00 a BR-10, o ciclo
de reprodução/correção/validação e o critério de término.

A referência exigida é **dbt Core 1.8.9 + dbt-sqlserver 1.8.7**, isolada e
adicional ao histórico 2.0.11. Foram conferidos metadados e hashes públicos;
não houve instalação da referência, alteração do código do produto, teste
físico SQL Server, push ou publicação. O PDF foi renderizado com Poppler e
as 18 páginas foram inspecionadas. Nenhum gate de compatibilidade foi
promovido. Próxima ação, quando solicitada no novo chat: executar BR-00.

## Autorização vigente P41 v2 — 15/12/2026

A autorização explícita do usuário libera a trilha P41 v2, de P41.00 a
P41.39, em ordem estrita e com uma única etapa ativa, substituindo a proposta
anterior de 18 etapas. O histórico P01–P40 e P28-HF foi preservado; P42+ não
está autorizado. O NO-GO de release em `docs/RELEASE_AUDIT.md` continua
vigente e esta autorização não permite publicação, push, tag, produção ou
alteração de `../dbt-main`.

### Tabela canônica P41 v2

| ID | Estado | Evidência/critério | Próxima ação |
|---|---|---|---|
| P41.00 | Concluído | Reconciliação em `docs/specs/p41-reconciliation.md`; autorização e limites registrados; baseline de build NO-GO documentado. | P41.01 |
| P41.01 | Concluído | Restore, build Release 0/0 e gate configurado 336/336; TRX separados; banco PostgreSQL descartável removido. | P41.02 |
| P41.02 | Concluído | Harness micro/macro, comparação dbt, budgets, dados brutos, profiling e hotspots documentados em `docs/performance/`. O timeout de 10.000 modelos permanece registrado como limitação, sem declarar ganho. | P41.03 |
| P41.03 | Concluído | `CompilationSession` compartilhada no compilador e CLI offline/runtime, com contador, SQL/dependências preservados e testes focados 3/3. | P41.04 |
| P41.04 | Concluído | Testes focados 30/30; PostgreSQL descartável 9/9 + suíte 220/220; DuckDB físico coberto; SQL Server via SSMS com fixture `DataBuildraP4104`, `debug`, `compile` e `build --apply` aprovados após criar o schema de destino `analytics`. | P41.05 |
| P41.05 | Concluído | `SqlSourceParser.Parse`/`SqlSourceAst` e `SqlSourceValidator` integrados; `MaterializationTests` + `ColumnLineageTests` 28/28; diferencial configurado contra dbt OSS 2.0.11: `CompatibilityHarnessTests` 11/11; baseline CLI compile 5x: 270,61/439,84/1.101,09 ms (min/média/máx). Limitações do subconjunto documentadas em `docs/specs/p41-05-sql-parser.md`. | P41.06 |
| P41.06 | Concluído | `CompilationCache` limitado e concorrente integrado à `CompilationSession`; fingerprints SHA-256 determinísticos de macros e YAML incluídos na chave, opções Jinja preservadas e sessões com defer/runtime fora do cache. `CompilationCacheTests` 4/4 em Release, incluindo invalidação explícita por fingerprint YAML. | P41.07 |
| P41.07 | Concluído | `JinjaCompilationCache` integrado ao `DbtJinjaRenderer`; `DataBuildra.Jinja.Tests` 79/79 e diferencial `JinjaContractCompatibilityTests` 8/8 contra dbt OSS 2.0.11, cobrindo macros/imports. A suíte MiniJinja opcional permanece não executada por ausência do executável, limitação registrada em `docs/specs/p41-07-jinja-cache.md`. | P41.08 |
| P41.08 | Concluído | Baseline e profiling BenchmarkDotNet registrados, com alocações parse 7,39 KB, compile 2,07 KB, render cold 28,05 KB e cacheado 18,63 KB; `JinjaVirtualMachineTests` 13/13 em Release. Nenhuma otimização especulativa foi aplicada. | P41.09 |
| P41.09 | Concluído | `ExecutionEngine` migrado para `remainingParents` + adjacência + ready queue determinística; métricas `VisitedNodes`/`VisitedEdges` expostas; fixture linear de 10.000 nós e `GraphTests` 6/6, gate local de 2 s; `ExecutionRuntimeTests` 6/6 cobrindo bloqueio, fail-fast, timeout e cancelamento. | P41.10 |
| P41.10 | Concluído | Matriz de carga 1/2/4/8/16 workers, `ExecutionRuntimeTests` 11/11, quota nunca excedida, cancelamento/timeout drenados; baseline 64 nós/16 workers: 70,73 ms e 904,83 nós/s; `MemoryDiagnoser` 6.656 B/op como proxy documentado. A limitação de memória em carga completa está registrada em `docs/specs/p41-10-concurrency.md`. | P41.11 |
| P41.11 | Concluído | Loader executável cobre PostgreSQL/SQL Server, `env_var` com allowlist, connection strings e diagnóstico de tipos; testes focados 6/6, build 0/0; fixtures PostgreSQL e SQL Server passaram `debug`, `compile` e `build --apply` CLI com dados físicos. A falha anterior era a fixture SQL Server com duas barras invertidas literais no nome da instância e foi corrigida. | P41.12 |
| P41.12 | Concluído | Fluxo remoto estrito implementado: HTTPS, SHA-256 obrigatório, limite 16 MiB, timeout, extração segura em `target/packages` e lock determinístico. Fixture ZIP controlada passou download/hash/extração; `PackageResolverTests` 7/7, `DbtJinjaRendererTests` 16/16, diferencial dbt OSS 11/11 e build 0/0. A limitação é externa: a fixture remota é controlada pelo transporte de teste e não afirma paridade universal de registry. | P41.13 |
| P41.13 | Concluído | Governança validada antes do planejamento; `AccessPolicy` aplicado ao DAG; contratos enforced consultam catálogo após materialização; `governance.json` gravado em build/compile/docs. Fixture física positiva e negativa passou: build válido, artefato presente e coluna extra rejeitada. Build 0/0; CLI + Advanced 42/42. | P41.14 |
| P41.14 | Concluído | `PluginRegistry.RegisterPlugin` versionado, opt-in e com rollback; `PluginHost.CreateAdapterRegistry` compõe factories built-in e plugins explicitamente fornecidos, sem descoberta automática. `AdapterRegistryTests` 3/3, `PackageResolverTests` 8/8 e build 0/0; host mantém diagnósticos explícitos quando capability de seed/snapshot/freshness não existe. | P41.15 |
| P41.15 | Concluído | Instrumentação comum cobre DuckDB/PostgreSQL/SQL Server; `CatalogCache` session-local integrado ao decorator, com invalidação conservadora antes de `ExecuteAsync`. `AdapterMetricsTests` 1/1, `CatalogCacheTests` 1/1 e teste físico DuckDB 1/1 (`SessionsOpened=1`, `SessionsClosed=1`, `CatalogQueries=1` em duas leituras repetidas); build `--warnaserror` 0/0. O host não possui pooling global e a interface atual é por relação, portanto não há ganho de pooling nem agrupamento multi-relação declarado; limitação registrada na especificação. Detalhes em `docs/specs/p41-15-sessions-catalog.md`. | P41.16 |
| P41.16 | Concluído | `TransactionalMaterialization` validado fisicamente em DuckDB para primeira carga, incremental append/upsert/delete+insert, full-refresh e rollback atômico; `MaterializationPhysicalTests` 1/1 em Release; build `--no-restore --warnaserror -m:1` 0/0. A semântica de `delete+insert` (substitui somente chaves presentes) foi confirmada e documentada; diferencial dbt permanece condicionado ao ambiente de referência. Detalhes em `docs/specs/p41-16-materializations.md`. | P41.17 |
| P41.17 | Concluído | `IStreamingSeedAdapter` integrado ao CLI e aos três adapters, com inferência em primeira passagem, batches parametrizados/`SqlBulkCopy`, cancelamento e rollback. Testes Seed/Materialization 10/10, PostgreSQL físico 9/9 e SQL Server físico 1/1 em Release; benchmarks de 100.000 e 1.000.000 linhas; perfil de 1M: 561,25 ms, 414.584.408 bytes alocados e delta working set 1.736.704 bytes; build `--warnaserror` 0/0. Evidências em `docs/specs/p41-17-seeds-bulk.md` e `docs/performance/p41-17-memory.json`. | P41.18 |
| P41.18 | Concluído | Snapshots/freshness/qualidade/hooks validados: `DuckDbTests` 9/9, `PostgreSqlTests` 9/9 em PostgreSQL 17 descartável e `SqlServerAdapterTests` 7/7 em `localhost\\SQLEXPRESS02`; SQL Server cobre snapshot multi-run, freshness UTC, `accepted_values` e hook. Diferencial delimitado ao cenário SCD2 comum, com timestamps normalizados; limitações registradas. Build Release `--warnaserror` 0/0. Detalhes em `docs/specs/p41-18-snapshots-quality.md`. | P41.19 |
| P41.19 | Concluído | Artefatos nativos manifest/run_results/catalog/sources/lineage v1 validados; CLI docs grava catalog e sources; export dbt v12 restrito com round-trip; escrita atômica com redaction e lock por destino. `ArtifactTests` 10/10 cobrem corrupção, arquivo de 25.000 fontes e 24 escritas concorrentes; build Release `--warnaserror` 0/0. Memória de serialização permanece medida no benchmark P41.17; Parquet não tem requisito comprovado. Detalhes em `docs/specs/p41-19-artifacts-interoperability.md`. | P41.20 |
| P41.20 | Concluído | `SqliteStateStore` usa índice temporal, busy timeout e upsert transacional; fingerprints incorporam dependências transitivas, adapter e versão do compilador; testes cobrem versões concorrentes, substituição, cancelamento, defer e recovery transacional. `StateTests` 5/5 em Release. Detalhes em `docs/specs/p41-20-state-fingerprints.md`. | P41.21 |
| P41.21 | Concluído | Lineage por coluna com cache content-addressed limitado, chave por SQL/dialeto/catalogo, fixtures multidialeto e `Unknown` preservado para ambiguidades/dinâmico. `ColumnLineageTests` 19/19 em Release. Detalhes em `docs/specs/p41-21-column-lineage.md`. | P41.22 |
| P41.22 | Concluído | API despacha registros para `IRunQueue`, Worker atualiza status via sink e projetos persistem `projectRoot` validado sob `DATABUILDRA_PROJECTS_ROOT`. `ProjectEngineRunExecutor` executa fixture nativa no PostgreSQL 17 descartável, materializa `analytics.answer=42`, atualiza status `succeeded` e grava `target/run_results.json`; E2E físico 1/1, `ApiTests` 12/12, `WorkerTests` 6/6 e build Release 0/0. Detalhes em `docs/specs/p41-22-api-queue-worker.md`. | P41.23 |
| P41.23 | Concluído | Worker cobre claim único, lease expirado, fencing, cancelamento, retry limitado persistido (`attempts`) e heartbeat automático. Testes locais de fencing/retry/heartbeat 3/3; E2E PostgreSQL com dois `PostgresRunQueue` 1/1; fixture executável separada terminou abruptamente após claim e o Worker reiniciado recuperou o lease 1/1. Containers removidos ao final. | P41.24 |
| P41.24 | Concluído | Scheduler integrado ao `PostgresScheduleOccurrenceStore` com lease/deduplicação por ocorrência UTC; cron, retry, no-overlap, misfire `Skip/FireOnce`, relógio injetável e conversão timezone validados. `SchedulerTests` 6/6 com PostgreSQL 17 descartável, incluindo concorrência, DST determinístico e downtime; build Release 0/0. | P41.25 |
| P41.25 | Concluído | Segurança/isolamento endurecidos: idempotência composta por projeto (memória/PostgreSQL), RBAC/IDOR existente validado, referências de segredo sem credencial, roots absolutos sem symlink/junction, quotas/cancelamento e limites Jinja/extensões. `ApiTests` 15/15 e build Release `--warnaserror` 0/0; riscos residuais documentados em `docs/specs/p41-25-security-isolation.md`. | P41.26 |
| P41.26 | Concluído | Contrato opt-in de paginação estável por cursor opaco para projetos/runs, limites 1–200, cursor inválido 400 e preservação de resposta legada sem parâmetros; idempotência por projeto indexada. `ApiTests` 15/15 e build Release 0/0. Evidência em `docs/specs/p41-26-api-performance-contracts.md`; p50/p95 físico reservado ao benchmark P41.32. | P41.27 |
| P41.27 | Concluído | Angular usa signals/track, feedback acessível, cancelamento e guarda contra respostas obsoletas; Playwright v1.56.0/Chromium 141 executou 2/2 testes com `ChromeHeadlessNoSandbox`. Bundle de produção 260,74 kB inicial. Evidência em `docs/specs/p41-27-web-ux.md`. | P41.28 |
| P41.28 | Concluído | Observabilidade opt-in, métricas de baixa cardinalidade, health live/ready com `SELECT 1`, quota efetiva no Worker e tracing correlacionável via `traceparent` API→fila→Worker. Worker físico PostgreSQL 12/12, PostgreSQL/Scheduler 15/15, `ApiTests` 15/15 e build Release 0/0. Evidência em `docs/specs/p41-28-observability-quotas.md`. | P41.29 |
| P41.29 | Concluído | Dockerfile/API aspnet non-root, Worker/Scheduler executáveis, Angular/Nginx e Compose PostgreSQL 17 com volume/healthchecks. Smoke test Docker: API/Web/ready HTTP 200 antes e depois de reinício; memória API 40,21 MiB, Scheduler 4,72 MiB, Web 11,38 MiB, PostgreSQL 43,13 MiB. Evidência em `docs/specs/p41-29-deployment.md`; execução ELT físico requer credenciais de adapter. | P41.30 |
| P41.30 | Concluído | Gate integral no mesmo commit: 402/402 (282 `DataBuildra.Tests`, 11 dbt differential, 14 MiniJinja differential, 79 Jinja, 16 Jinja.Dbt), zero ignorados; Release `--warnaserror` 0/0; PostgreSQL 17 físico e referências dbt OSS 2.0.11/MiniJinja 2.5.0 fixadas. Evidência: `docs/specs/p41-30-quality-regression.md`. | P41.31 |
| P41.31 | Concluído | Auditoria diferencial expandida documentada em `docs/specs/p41-31-differential-audit.md`: matriz real de macros/vars/packages, seletores, ephemeral, incremental, snapshots, hooks, contratos, artefatos e testes, com resultados dbt OSS 2.0.11 versus DataBuildra e limites por adapter explicitados. | P41.32 |
| P41.32 | Concluído | Matriz comparativa reexecutada com processos alternados e cold/warm (10/100/500 modelos, 3 repetições): SQL igual em 610 validações; medianas/p95, CPU e limitações registradas em `docs/specs/p41-32-benchmark-comparative.md`; harness corrigido para não concatenar dimensões de caminho. | P41.33 |
| P41.33 | Concluído | Matriz Windows FDD/R2R/single-file e Linux FDD em container, com startup, p95 e tamanho medidos; trimming parcial smoke-tested e AOT/agressivo mantido NO-GO por plugins/reflection. Decisão e artefatos em `docs/specs/p41-33-runtime-publication.md`. | P41.34 |
| P41.34 | Concluído | Profiling final BenchmarkDotNet reexecutado para compile/DAG/execução/composição e Jinja; alocações/GC registradas. FrozenDictionary, pooling e source-generated logging avaliados e não aplicados por ausência de ganho confiável; NO-GO de otimização justificado em `docs/specs/p41-34-profiling-final.md`. | P41.35 |
| P41.35 | Concluído | Smoke CLI Windows/Linux, exit codes, help, logs JSON, dry-run offline e migração dbt delimitada validados; `CliTests` 20/20. Evidência em `docs/specs/p41-35-cli-diagnostics-migration.md`. | P41.36 |
| P41.36 | Concluído | Lockfiles em 30 projetos, restore locked, SBOM CycloneDX (129 pacotes), vulnerabilidade NuGet sem advisory, hashes SHA-256 e rollback local verificados. Assinatura externa permanece NO-GO explícito. Evidência em `docs/specs/p41-36-supply-chain.md`. | P41.37 |
| P41.37 | Concluído | README/quickstart/CLI/API/arquitetura/compatibilidade, segurança, operações, migração, performance e governança revisados; exemplos executados em Windows/Linux e limites explícitos. Evidência em `docs/specs/p41-37-documentation-governance.md`. | P41.38 |
| P41.38 | Concluído | Restore locked, build Release 0/0, gate 402/402 sem skips e Compose reconstruído com API/Web/ready HTTP 200. Uma regressão Angular encontrada no primeiro ensaio foi corrigida e revalidada. Evidência em `docs/specs/p41-38-reproducible-gate.md`. | P41.39 |
| P41.39 | Concluído — GO técnico (17/12/2026) | [Run remoto #19](https://github.com/gventurasistemas/Buildra/actions/runs/50075638705), commit `e4a2330`, passou build/test, instalação limpa Ubuntu/Windows, Docker smoke e proveniência/attestation. Nenhuma publicação, tag ou pacote foi criado. | Manter o resultado como evidência do gate; assinatura comercial continua separada |

### Demanda documental de paridade — Prompt 1 (21/12/2026)

**Estado: Concluído no escopo.** Em branch
`chore/fix-dbt-oss-reference`, a referência oficial foi reafirmada como dbt
OSS `v2.0.11`, commit `32b858a762d6d41c4b254f837fc926587a14c8a2`, asset
Windows x64 com SHA-256
`34e5455264913b5e1453b9a05f1c3fa580ce63d8ec2613a0fcdc487f2e524bcf` e
`dbt.exe` com SHA-256
`79fbca1e125ca12191e57e382e8fe1d188dbae3f593b703639c45441eab739bc`.
Foi incluída fixture mínima versionada e o verificador
`scripts/verify-dbt-reference.ps1`; ele usa DuckDB descartável, valida
identidade e executa `parse`, `compile` e `run` sem usar `../dbt-main` como
runtime.

O smoke real passou: versão `dbt-oss 2.0.11`, três comandos com exit code 0,
SQL `select 1 as id, 'reference' as name`, resultado `success` e entradas da
fixture inalteradas. A evidência derivada está em
`target/reference-environment/smoke-result.json`; o ambiente e as limitações
estão em `docs/REFERENCE_ENVIRONMENT.md`. `dotnet build DataBuildra.slnx
--configuration Release --no-restore --warnaserror -m:1` passou com 0/0 e os
testes focados de `DataBuildra.CompatibilityTests` passaram 3/3, sem
ignorados. Não há alegação de paridade além da identidade da referência e
desse smoke.

**Bloqueios externos registrados:** `git pull --ff-only origin main` foi
tentado antes da criação da branch, mas não alcançou GitHub por falha de DNS
(`Could not resolve host: github.com`). O binário dbt também recebeu `Access
denied` ao ler fixtures dentro do sandbox; a mesma execução passou fora dele,
em diretório temporário descartável. Nenhum desses bloqueios foi tratado como
sucesso ou como evidência diferencial. A próxima etapa é o Prompt 2: criar o
harness diferencial isolado com resultado explícito pass/fail/not-tested.

### Demanda documental de paridade — Prompt 2 (21/12/2026)

**Estado: Concluído no escopo.** O harness existente foi estendido com
`DifferentialExecution` e `DifferentialHarnessReport`, que registram snapshot,
comandos/exit codes/stdout/stderr, DAG e hashes dos artefatos. O resultado é
estritamente `Passed`, `Failed` ou `NotTested`: divergência de snapshot, DAG,
conjunto de artefatos ou exit code não-zero não é aceita silenciosamente.

O teste configurado real contra o dbt OSS fixado passou 1/1 fora do sandbox:
`parse`, `compile`, `run`, `build` e `test` retornaram zero e
`manifest.json` foi capturado. Os testes unitários focados passaram 5/5, sem
ignorados, cobrindo equivalência, divergências e `NotTested`. O cenário
CLI-to-CLI também passou 1/1 com DuckDB e diretórios de saída isolados;
SQL/schema/linhas coincidiram, enquanto o relatório completo foi corretamente
classificado como `Failed` para DAG/conjunto de artefatos divergentes. Assim,
a diferença observável não foi aceita silenciosamente e não há alegação de
paridade para esses dois itens.

**Bloqueio/limitação:** o dbt continua sem acesso às fixtures dentro do
sandbox (`Access denied`); o teste real só é executável no ambiente externo
aprovado, usando diretório temporário descartável. Próxima etapa: Prompt 3,
definir e testar a normalização segura; DAG e artefatos permanecem fora de
qualquer normalização até uma justificativa e testes específicos.

### Demanda documental de paridade — Prompt 3 (21/12/2026)

**Estado: Concluído no escopo.** `CompatibilityNormalizer` formaliza a lista
mínima de normalizações: CRLF/espaço terminal, catalog DuckDB temporário
explicitamente indicado, ordem de multiset/DAG e instantes UTC. O teste focado
passou 6/6, sem ignorados, incluindo equivalência de timestamp com offsets
distintos e rejeição de qualificador desconhecido. Tipos, valores,
multiplicidade, dependências, exit codes e artefatos continuam diferenças reais
e falham. Build Release do projeto de compatibilidade passou com 0 avisos/0
erros; `git diff --check` passou.

Não houve alteração de célula de compatibilidade ou alegação nova de paridade.
O bloqueio do sandbox para o binário dbt permanece registrado. Próxima etapa:
Prompt 4, diferencial de parse e compile, iniciando pela matriz publicada de
recursos e seus cenários `not-tested`.

### Demanda documental de paridade — Prompt 4 (21/12/2026)

**Estado: Concluído no escopo.** A matriz publicada em
`docs/specs/prompt-4-parse-compile.md` limita suporte às fixtures DuckDB
executadas. Os testes CLI-to-CLI de importação (`ref`, `source`, var escalar e
macro local) e de relações (`alias`, schema, `this`) passaram 2/2 contra dbt
OSS 2.0.11. Filtros permanecem `partial`, limitados à comparação histórica de
compile Jinja; configuração inline e diagnósticos de erro são `not-tested`.
Não houve normalização de erros, tipos, linhas ou dependências.

**Limitação/bloqueio:** a referência dbt continua exigindo execução fora do
sandbox para acesso às fixtures. Não há fixture executável que compare
diagnósticos de erro; ela permanece como lacuna, não como sucesso. Próxima
etapa: Prompt 5, diferencial de materialização.

### Demanda documental de paridade — Prompt 5 (21/12/2026)

**Estado: Concluído no escopo.** O cenário DuckDB de duas cargas incrementais
`delete+insert`, com chave `id`, foi reexecutado contra dbt OSS 2.0.11 e o
adapter nativo: 1/1 aprovado, com schema e multiset final equivalentes. A
matriz `docs/specs/prompt-5-materialization.md` registra table, view,
ephemeral, full-refresh, append, upsert/merge e rollback como `not-tested`
diferencialmente; seus contratos nativos não foram promovidos a paridade.

**Limitação:** PostgreSQL e SQL Server não foram executados contra dbt nesta
célula. O dbt ainda exige execução fora do sandbox. Próxima etapa: Prompt 6,
seeds, snapshots e freshness.

### Demanda documental de paridade — Prompt 6 (21/12/2026)

**Estado: Concluído no escopo.** As células DuckDB de seed CSV e snapshot
check foram reexecutadas contra dbt OSS 2.0.11: 2/2 aprovadas. Seed compara
schema/multiset; snapshot compara duas versões por chave, checksum e estado
ativo, sem confundir nomes internos de validade. Freshness, snapshot timestamp,
tombstone, SLA, nulo e erro permanecem `not-tested` diferencialmente, embora
existam contratos nativos UTC. A matriz está em
`docs/specs/prompt-6-seeds-snapshots-freshness.md`.

**Limitação:** somente DuckDB foi executado contra dbt; o sandbox continua
impedindo a execução direta do dbt. Próxima etapa: Prompt 7, qualidade, hooks
e falhas.

### Demanda documental de paridade — Prompt 7 (21/12/2026)

**Estado: Concluído no escopo.** A fixture DuckDB `not_null` com falha e
reparo foi reexecutada contra dbt OSS 2.0.11: 1/1 aprovada. Falha para valor
nulo e recuperação após reparo coincidiram nos dois lados. `unique`,
`accepted_values`, singular, hooks, armazenamento de falhas e cancelamento
continuam `not-tested` diferencialmente; sua cobertura nativa não é paridade.
A matriz está em `docs/specs/prompt-7-quality-hooks.md`.

**Limitação:** somente DuckDB foi executado contra dbt e o binário ainda exige
ambiente fora do sandbox. Próxima etapa: Prompt 8, repetir a matriz por
adapter.

### Demanda documental de paridade — Prompt 8 (21/12/2026)

**Estado: Concluído no escopo.** A matriz por adapter está em
`docs/specs/prompt-8-adapter-matrix.md`. DuckDB é o único adapter com
evidência diferencial dbt OSS 2.0.11; a célula física de freshness UTC foi
reexecutada nativamente e passou 1/1. PostgreSQL 17 e SQL Server têm somente
evidência física nativa histórica, registrada separadamente e mantida como
`not-tested` diferencialmente.

**Bloqueio:** não há fixtures dbt oficiais configuradas para PostgreSQL ou SQL
Server neste ambiente; não foram tratados como sucesso. Próxima etapa: Prompt
9, integração ao CI.

### Demanda documental de paridade — Prompt 9 (21/12/2026)

**Estado: Concluído no escopo.** O workflow
`.github/workflows/parity-differential.yml` separa o job unitário, a suite
diferencial DuckDB com referência dbt fixada e os status por adapter. Os jobs
PostgreSQL/SQL Server publicam artefatos JSON `not-tested` com a razão da
ausência da fixture dbt, em vez de executar uma comparação simulada. DuckDB
publica TRX mesmo em falha.

**Limitação:** o workflow não cria referência dbt para PostgreSQL ou SQL
Server; esses jobs não são evidência positiva. Próxima etapa: Prompt 10, gate
de paridade e release.

### Demanda documental de paridade — Prompt 10 (21/12/2026)

**Estado: Concluído no escopo — NO-GO explícito.** A matriz decisória em
`docs/specs/prompt-10-parity-release-gate.md` consolida o estado por célula
observável. O smoke da referência é `passed`; as evidências DuckDB são
`partial`; PostgreSQL e SQL Server permanecem `not-tested` diferencialmente;
e o workflow `.github/workflows/parity-differential.yml` ainda não possui uma
execução remota. Nenhum resultado nativo foi contado como equivalência dbt.

**Evidências/validação:** preservadas as execuções diferenciais dos Prompts
4–7 e a matriz por adapter do Prompt 8; P10 executou a validação documental,
`git diff --check`, o build Release da solução (0 avisos/0 erros) e os testes
focados do harness (6/6). O gate também mantém o NO-GO independente de
`docs/RELEASE_AUDIT.md`.

**Bloqueios e próxima etapa:** não há próximo prompt nesta série. Antes de
qualquer reabertura, devem existir fixtures dbt oficiais fixadas e execuções
diferenciais para PostgreSQL e SQL Server, a ampliação das células DuckDB
`partial` e um artefato de execução remota do workflow. Não foram criados
release, tag, push ou publicação.

**P41.00 — aceite (15/12/2026):** a auditoria reconcilia as autorizações
históricas, registra a substituição da trilha de 18 etapas, preserva o
histórico e mantém P42+ não autorizado. REA inspecionou o artefato legado
`artifacts/p17-tool/databuildra.exe`; a evidência
`ev_658581486a313586ef1e3cf407b9b38b57c5ad4249fe62678bb27f5875537803`
classifica-o como PE x64 sem metadados CLI, portanto sem valor probatório para
o assembly .NET atual. O baseline executado foi
`dotnet build DataBuildra.slnx --configuration Release --no-restore
--warnaserror -m:1`: falhou com 28 `NETSDK1004` por ausência de
`obj/project.assets.json`; isso é falha registrada, não aprovação.

**P41.01 — início (15/12/2026):** etapa ativa para tornar o runner reproduzível
e separar falhas de infraestrutura de resultados de teste. Nenhuma suíte foi
marcada como aprovada nesta etapa até a restauração e execução reais.

**P41.01 — aceite (15/12/2026):** `dotnet restore DataBuildra.slnx
--ignore-failed-sources -m:1` passou; `dotnet build DataBuildra.slnx
--configuration Release --no-restore --warnaserror -m:1` passou com 0 avisos e
0 erros. Sem ambiente externo, o baseline explícito foi 211/219, com 8 falhas
PostgreSQL por variável ausente e 21 falhas diferenciais por referências
ausentes; essas falhas não foram aprovadas. Com o executável dbt OSS 2.0.11,
MiniJinja CLI 2.5.0 e PostgreSQL 17 descartável configurados, o gate passou
336/336 (11 + 14 + 16 + 76 + 219), sem ignorados. O TRX foi gravado em
`tests/**/TestResults/p41-01-configured.trx`; o container
`databuildra-p4101-postgres` foi removido. P41.01 está concluído e P41.02 é a
única etapa ativa.

**P41.02 — baseline inicial (15/12/2026):** o benchmark atual foi executado
sem mudança de código. Médias observadas: SQL Compile 27.519 us/69.62 KB,
DAG 675.5 ns/3.05 KB, execução in-memory 1.958 us/6.50 KB, composição
11.83 ns/104 B, Jinja parse 2.003 us/7.39 KB, compile 514.5 ns/2.07 KB,
render frio 9.359 us/28.05 KB e render com bytecode 6.401 us/18.63 KB.
Relatório: `docs/performance/BASELINE.md`. P41.02 permanece **Em andamento**:
faltam macrobenchmarks escaláveis, profiling de processo e comparação dbt
equivalente; nenhum ganho de performance foi declarado.

**P41.02 — continuação (15/12/2026):** `scripts/performance/compile-wide.ps1`
gera projetos sintéticos isolados, executa as duas CLIs e compara SQL. Os
resultados brutos, comandos e limites estão em `docs/performance/BASELINE.md`.
As saídas coincidiram até 5.000 modelos; em 10.000 o DataBuildra atingiu o
timeout de 60 s e o dbt terminou, deixando 3.909 comparações sem comprovação.
Os ensaios não demonstram paridade geral nem ganho estatístico. Um trace
separado de tempo de threads identificou hipóteses em coleções e I/O, sem
atribuir as amostras exclusivamente à CPU. Build Release com `--warnaserror`
passou 0 avisos/erros; `DataBuildra.Jinja.Tests` passou 76/76, sem ignorados.
O teste do harness com 10–500 modelos passou; o ensaio maior retornou 1 em
razão do timeout e das saídas ausentes. Não se executou nova regressão integral.
P41.02 continua **Em andamento**: a matriz, profiling e budgets especificados
no baseline ainda não atendem ao aceite. Próxima ação: completar esses itens,
incluindo instrumentação e repetição, antes de iniciar P41.03.

**P41.02 — aceite (15/12/2026):** o harness foi repetido cinco vezes para
10, 100 e 500 modelos, alternando a ordem dos motores, e os resultados de
mediana/p95 estão em `docs/performance/RESULTS.md`. A matriz de 1.000, 5.000 e
10.000 modelos também foi executada com timeout explícito; DataBuildra atingiu
60 s em 10.000 e o dbt concluiu, permanecendo uma limitação declarada. Os
budgets estão em `docs/performance/BUDGETS.md`; os artefatos brutos, CSV/JSON,
logs e o trace `native-5000.nettrace` permanecem em `target/performance/`.

**P41.03 — início (15/12/2026):** foi criada `CompilationSession` com plano
lazy imutável, contador de materialização e teste de identidade/semântica.
O CLI offline passou a reutilizar a sessão. Build Release passou 0/0 e o teste
focado passou 1/1. A integração runtime ainda não foi aceita:
`CompileRuntimeAsync` mantém catálogo e renderização próprios durante
`run`/`build`. P41.03 permanece **Em andamento** e P41.04 não foi iniciada.

**P41.03 — aceite (15/12/2026):** `run` e `build` passaram a receber o plano
preparado pela sessão compartilhada; `CompileRuntimeAsync` não recompila o
catálogo global quando esse plano está disponível e continua consultando o
banco somente no contexto runtime. Build Release passou 0 avisos/erros e os
testes `CompilationSessionTests` + `IncrementalRuntimeTests` passaram 3/3.
SQL e dependências foram preservados pelo teste de contrato. P41.03 está
concluído e P41.04 passa a ser a única etapa ativa.

**P41.04 — bloqueio (15/12/2026):** a cobertura focada de runtime, ephemeral,
incremental, seleção e defer passou 30/30. PostgreSQL 17 descartável passou
9/9 e a suíte principal passou 220/220; o container foi removido. No SQL Server
local, a fixture descartável `DataBuildraP4104` foi criada pelo SSMS; `debug` e
`compile` do CLI passaram, mas `build --apply` ainda retorna `SqlException` sem
detalhe no resumo do CLI. A trilha para em P41.04 até a mensagem SQL detalhada
permitir corrigir a fixture ou o adapter e repetir o build físico.
Build Release passou 0 avisos/erros e `DataBuildra.Jinja.Tests` passou 76/76.
O aceite cobre os critérios de baseline, reprodutibilidade, comparação,
hotspots e limitações; não declara otimização nem equivalência geral. P41.02
está concluído e P41.03 passa a ser a única etapa ativa.

**P35 — validação física de procedure (15/12/2026):** com a instância local
`SQLEXPRESS02` e o banco descartável `DataBuildraP35_Integration`, a fixturecriou `ops.refresh_cube`, executou `build --apply --allow-procedures` e
confirmou `model:example`, `test:example` e `procedure:refresh` como sucesso.
A procedure incrementou `ops.procedure_probe.executed` de 0 para 1; o banco ea fixture foram removidos após a verificação. O primeiro ensaio também confirmou
que falha do modelo bloqueia a procedure downstream. Build Release com
`--warnaserror` passou 0 avisos/erros; 23 testes focados passaram. A regressão
completa sem os serviços/fixtures configurados do ambiente passou 3/11, 1/14,
16/16, 76/76 e 204/212; as falhas são dos portões dbt/MiniJinja e PostgreSQL
ausentes, não de P35. P35 permanece em andamento para os demais recursos;
P36–P40 continuam suspensos.

**P35 — contratos/versionamento declarativos:** o `ProjectLoader` agora aceita
`contracts` em `databuildra.yml` e expõe definições tipadas via
`ProjectAdvancedDefinitions`, preservando a separação entre `Core`, `Loader` e
`Advanced`. O loader valida `latest`, versões únicas e colunas com tipo e
nulabilidade; o teste cobre carregamento e rejeição de `latest` desconhecido.
Build Release com `--warnaserror` passou 0/0 e `LoaderTests` passou 12/12.
Access/groups, exposures e métricas continuam pendentes; P36–P40 permanecem
suspensos.

**P35 — revalidação do próximo subitem pendente (15/12/2026):** a auditoria
confirmou que os contratos de contratos/versionamento, access/groups,
exposures e métricas existem como APIs nativas e têm cobertura unitária, mas
ainda não possuem integração declarativa no `ProjectLoader`/CLI. Não foi criada
uma configuração especulativa nesta rodada. Build Release com `--warnaserror`
passou 0/0 e `AdvancedFeaturesTests` passou 22/22. O próximo trabalho autorizado
continua sendo especificar e integrar esse carregamento declarativo, mantendo
procedures e extensões já validadas; P36–P40 permanecem suspensos.
Atualizado em 14/12/2026. Esta é a fonte oficial do estado das etapas P01–P40, da decomposição P28.00–P28.30 e da trilha corretiva P28-HF.01–P28-HF.12. Os documentos `docs/PROMPTS.md` e a seção 17 de `docs/MASTER.md` preservam os mesmos quarenta prompts originais, com os mesmos títulos e critérios de aceite. O estado vigente de cada etapa está na tabela ao final deste documento.

## Convenções

- **Pendente**: ainda não iniciada ou há código pré-existente que não satisfaz o aceite da etapa.
- **Em andamento**: trabalho explicitamente iniciado para a etapa, com evidência registrada.
- **Bloqueado**: não é possível avançar por uma dependência externa; o motivo deve constar nesta página.
- **Concluído**: todos os critérios de aceite foram comprovados por evidências e testes reais.
- **Suspenso**: etapa deliberadamente fora da autorização vigente; não pode ser iniciada para contornar bloqueios.
- A implementação inicial é um *starter*, não uma conclusão antecipada de P05–P18. Código presente somente conta como evidência para inspeção posterior.

## Trilha P28 — execução sequencial autorizada

- A autorização cobre exclusivamente P28.00–P28.30, uma etapa ativa por vez, em ordem estrita. O P28 original permanece **Em andamento** até P28.30 ser aprovado com todas as evidências exigidas.
- `docs/PROMPTS_P28.md` e `docs/DataBuildra_Prompts_P28_Codex.pdf` são preservados como especificação complementar. A extração e a renderização visual das 15 páginas do PDF foram concluídas nesta etapa; o Markdown é o equivalente operacional textual.
- `../dbt-main` continua sendo a referência de código local em modo somente leitura: declara workspace 2.0.11, mas não possui `.git` e diverge da tag oficial. P28.02-HF01 recuperou separadamente o binário oficial dbt OSS 2.0.11 e seu commit fixado para testes diferenciais externos; versões, hashes e limites estão em `docs/REFERENCE_ENVIRONMENT.md`. A recuperação não introduz dbt/Python/Rust no runtime do produto.
- P35 foi autorizado após o aceite de P28-HF.12 e é a única etapa ativa.
  P36–P40 continuam **Suspensos**; nenhuma falha de P28 pode ser resolvida
  iniciando essas etapas.

## Uso operacional autorizado de P34

P34 permanece **Concluído**; não foi reaberto por esta atualização documental.
Seu recurso pode ser usado durante P28-HF pelo comando `databuildra docs
--project-dir <diretório>`, que gera `target/lineage.json` com
`column_edges` comprovadas e `column_unknowns` separados. Os limites, o
subconjunto SQL e o comportamento conservador `Unknown` são normativos em
`docs/specs/column-lineage.md`. Esta autorização é somente de consumo: não
autoriza alterar P34, iniciar P35–P40 ou inferir relações além da evidência.

**Registro desta atualização (14/12/2026):** documentação de controle,
prompt e especificação sincronizados. Nenhum código, artefato gerado ou estado
de etapa foi modificado; portanto não há build/teste novo a alegar.

## Execução P28.00 — Reorganização documental

**Estado: Concluído (P28.00-HF01).** A documentação de controle foi sincronizada sem alteração funcional fora da exceção autorizada: `AGENTS.md` agora registra a autorização sequencial e o protocolo de bloqueio; `docs/MASTER.md` delimita a trilha complementar; `docs/PROMPTS_P28.md` e o PDF original foram preservados; e esta tabela passa a registrar P28.00–P28.30. O histórico P01–P27 e P29–P34 permanece intacto.

**Especificação e aceite.** A etapa exige somente documentação, mas `AGENTS.md` também exige `dotnet build` e `dotnet test` de baseline quando a solução existe. Em 12/12/2026 foi executado `dotnet build DataBuildra.slnx --configuration Release --warnaserror`; a restauração passou, mas a compilação falhou com 12 erros em `tests/DataBuildra.Tests/AdvancedFeaturesTests.cs`: o assembly `DataBuildra.Advanced` existe apenas como projeto vazio, enquanto os testes referenciam `DataBuildra.Advanced.ResourceAccess`, `JoinCardinality` e `SemanticModelDefinition`, inexistentes. Por consequência, `dotnet test` não foi iniciado.

**P28.00-HF01 autorizado.** A autorização extraordinária de 12/12/2026 permite antecipar exclusivamente o subconjunto real de P35 necessário para recuperar o baseline, sem reduzir testes ou encerrar P35. A investigação prévia não encontrou `.git`, arquivo removido recuperável, definição dos símbolos em outro módulo ou fonte em `DataBuildra.Advanced`: há somente o `.csproj`, enquanto os símbolos aparecem em `AdvancedFeaturesTests.cs`. A especificação, TDD e resultados deste hotfix serão mantidos em `docs/BASELINE_RECOVERY.md`.

**Resultado HF01.** Foram antecipados somente contratos de modelo/versão, política access, exposição, métrica parametrizada com bloqueio de fan-out, procedure tipada opt-in e extensão isolada por processo com hash/allowlist/timeout. Após uma falha TDD que corrigiu a regra de `protected` para pacote (mantendo `private` em pacote+grupo), `AdvancedFeaturesTests` passou 15/15. `dotnet restore DataBuildra.slnx`, build Release com `--warnaserror`, teste Release 149/149 e `scripts/validate.ps1` passaram. P35 não foi concluída; o inventário completo, arquivos e limites estão em `docs/BASELINE_RECOVERY.md`.

## Execução P28.02-HF01 — reference environment recovery

**Estado: Concluído.** A release oficial `dbt-labs/dbt` `v2.0.11` foi identificada no commit `32b858a762d6d41c4b254f837fc926587a14c8a2`, clonada separadamente e executada pelo binário Windows oficial cujo ZIP foi validado contra SHA-256 publicado. A investigação demonstrou que `../dbt-main` não corresponde à árvore da tag apesar de declarar a mesma versão; ela não foi modificada. O ambiente completo, hashes, comandos, divergências e limites estão em `docs/REFERENCE_ENVIRONMENT.md`.

O `ReferenceRunner` foi transformado em executor real por configuração externa: executa `parse`, `compile`, `run`, `build` e `test`, lê `manifest.json` e consulta a relação DuckDB descartável para SQL, schema e dados. `ConfiguredReferenceRunnerPerformsRealSqlSchemaAndDataComparison` passou 4/4 com o binário oficial: um modelo mínimo comparou SQL normalizado, duas colunas e uma linha contra a compilação nativa. O cenário é limitado e não declara paridade ampla. P35–P40 continuam suspensos.

## Execução P28.03 — engenharia reversa do MiniJinja

**Estado: Concluído.** A investigação estática foi registrada em `docs/rea/JINJA.md`, com proveniência, licença, mapa de fluxo (ambiente/template, lexer, parser/AST, codegen, VM, valores e extensibilidade), símbolos e casos de teste rastreáveis sob `../dbt-main/crates/dbt-jinja`. O documento também separa o núcleo genérico MiniJinja dos crates dbt específicos `dbt-jinja-ctx`, `dbt-jinja-vars` e `dbt-jinja-utils`; `execute`, `ref`, `source`, `config`, `var` e `env_var` foram explicitamente adiados à camada `DataBuildra.Jinja.Dbt` da P28.16.

Não houve código de produto, cópia de código Rust, alteração da referência ou nova dependência runtime. A cópia local continua divergente da release oficial; essa limitação foi preservada no mapa. A validação documental passou; `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/0 erros e os testes passaram 149/149 nativos e 4/4 de compatibilidade.

## Execução P28.04 — arquitetura do DataBuildra.Jinja

**Estado: Concluído.** Foram criados e incluídos em `DataBuildra.slnx` os projetos `DataBuildra.Jinja`, `DataBuildra.Jinja.Tests`, `DataBuildra.Jinja.CompatibilityTests` e `DataBuildra.Jinja.Benchmarks`. O núcleo não tem referências de projeto; os três consumidores referenciam somente o núcleo. `JinjaContracts.cs` implementa contratos imutáveis de sintaxe, limites, ambiente, extensões declarativas, diagnósticos/spans e fronteira de loader, sem renderizador parcial ou dependência de SQL/dbt/adapters.

O SDD está em `docs/specs/jinja-engine.md` e a decisão de isolamento em `docs/adr/0004-independent-jinja-engine.md`. O primeiro ciclo TDD revelou a ausência esperada dos contratos após corrigir uma importação `Xunit` no teste; após a implementação, os smoke tests passaram 3/3 e o teste de fronteira do assembly passou 1/1. `dotnet restore DataBuildra.slnx`, build Release com `--warnaserror` e a suite completa passaram: 149/149 testes nativos, 4/4 de harness, 3/3 de Jinja e 1/1 de compatibilidade Jinja (157 no total). Lexer, parser, valores, bytecode, VM, loader e extensão dbt não foram antecipados.

## Execução P28.05 — lexer e tokenização

**Estado: Concluído.** `JinjaLexer` produz `JinjaLexResult` imutável com tokens de texto, variável, statement, comentário, identificador, string literal, número inteiro/float, operador, pontuação e EOF. Cada token e diagnóstico transporta `JinjaSourceSpan`; delimitadores não fechados, strings não fechadas, caracteres inválidos e tamanho máximo de fonte resultam em diagnóstico e não em sucesso. O lexer aplica `{{-`/`{%-` e `-}}`/`-%}` aos tokens de texto, preservando os flags de trim.

TDD: o teste inicialmente não compilou pela ausência esperada de `JinjaLexer`/tipos de token. A primeira execução após implementação revelou uma conversão inválida de builder e avisos CA1720 nos nomes de token; ambos foram corrigidos, sem suprimir warnings. `JinjaArchitectureTests` e `JinjaLexerTests` passaram 8/8. O teste diferencial configurável compilou o novo fixture externo `whitespace_comment.sql` no dbt OSS 2.0.11 e passou 2/2: `select 1 {# ignored lexical comment #} as id` resultou em `select 1  as id`, igual à projeção de texto do lexer após normalização. Essa evidência é restrita a comentário/whitespace, pois a CLI não expõe seu token stream interno.

O build Release com `--warnaserror` passou com 0 avisos/0 erros; a suite completa passou 149/149 testes nativos, 4/4 do harness, 8/8 de Jinja e 2/2 de compatibilidade Jinja (163 no total). O detalhe de comando/limite diferencial está em `docs/REFERENCE_ENVIRONMENT.md` e a especificação foi atualizada em `docs/specs/jinja-engine.md`.

## Referência externa e decisões vigentes

- A única referência externa local é `../dbt-main`, de leitura exclusiva. Ela não foi modificada nesta preparação.
- O código disponível em `../dbt-main` confirma um workspace Cargo/Rust: `Cargo.toml` declara edição 2024 e versão de workspace 2.0.11. Também há `pyproject.toml` para o pacote `dbt-core`, que declara `requires-python >=3.9`. Isso descreve a referência, não introduz Python, Rust ou dbt no runtime de DataBuildra.
- O diretório não disponibiliza metadados `.git` neste ambiente; portanto, não há commit verificável a registrar. P01 deve documentar esse bloqueio ou trabalhar com uma referência que forneça commit fixado.
- Não há diretórios ativos `references/`, `dbt-v1` ou `dbt-v2` na documentação do projeto. Quando a referência for necessária, usar somente `../dbt-main`.
- Motor próprio: C#/.NET 10, ADO.NET/Dapper quando necessário, sem Entity Framework e sem dependência de Python, Rust ou dbt no runtime. SQL, YAML e JSON têm uso restrito às suas finalidades. O frontend futuro será Angular/TypeScript.

## Implementação existente e evidência comum

O starter contém os projetos `Core`, `Loader`, `Compiler`, `Graph`, `Adapters.Abstractions`, `Adapters.SqlServer`, `Engine`, `Cli` e `DataBuildra.Tests`. `Core` não tem dependências de projeto; Loader, Compiler e Graph dependem de Core; Engine depende de Core, Graph e abstrações de adapter; o provider SQL Server depende de Core e abstrações; a CLI é a composição atual.

Dependências diretas atuais: YamlDotNet 18.1.0, Microsoft.Data.SqlClient 7.1.2, Microsoft.NET.Test.Sdk 17.14.1, xUnit 2.9.3 e o runner xUnit. Não foram encontrados Python, Rust ou dbt em fontes, projetos, solução ou no arquivo de assets de runtime da CLI.

O starter implementa apenas um subconjunto nativo: YAML limitado, `ref`/`source` literais, DAG de modelos, views SQL Server, tabelas `SELECT INTO` create-only, testes `not_null`/`unique`, execução sequencial e CLI limitada. Não é Jinja nem parser SQL geral, não é compatível com dbt e não é pronto para produção.

## Validação do starter — 09/12/2026

Escopo: validação de bootstrap; não é P01 e não altera o status de nenhuma etapa.

| Comando/teste | Resultado |
|---|---|
| `dotnet restore DataBuildra.slnx` | Aprovado; nove projetos restaurados. |
| `dotnet build DataBuildra.slnx --no-restore` | Aprovado; 0 avisos e 0 erros. |
| `dotnet test DataBuildra.slnx --no-restore --no-build` | Aprovado; 14/14 testes. |
| `powershell -ExecutionPolicy Bypass -File scripts/validate.ps1` | Aprovado; restore/build/test e smoke tests de compile/plan. |
| CLI `compile`, `plan`, `lineage`, `parse`, `--version` e `--help` em `examples/sales` | Aprovados; três modelos compilados, ordem estável e Mermaid de modelos emitido. |
| Suite SQL Server real, Docker e CI | Não executados; não foi fornecido banco SQL Server descartável nem ambiente de pipeline. |

Nenhum código de produção ou teste foi alterado durante a validação: não foi encontrado erro de bootstrap ou regressão. Os comandos geraram somente `bin/`, `obj/` e `examples/sales/target/`, todos ignorados pelo Git.

## Execução P01 — Inventário REA

Resultado: concluído. O inventário rastreável está em [P01-inventory.md](rea/P01-inventory.md). Foram examinados exclusivamente metadados e inventários de caminhos sob `../dbt-main` em modo leitura. A cópia observada expõe um workspace Cargo/Rust 2.0.11, uma licença Apache-2.0 e fontes/testes Rust e Python; a referência dbt v1 e o commit Git fixado não estão disponíveis neste ambiente. O documento registra hashes SHA-256 para identificar esta cópia, 91 crates com manifesto e inventário de caminhos de teste.

Comandos de evidência: leitura de `Cargo.toml`, `pyproject.toml` e `LICENSE`; `Get-FileHash -Algorithm SHA256`; enumeração de manifestos `crates/*/Cargo.toml`; e `rg --files` para arquivos Rust, Python e caminhos de teste. Não foi executado build/test da referência e não houve mudança nela. A verificação documental confirmou as seções obrigatórias do inventário, 40 linhas de prompts e P01 concluído. Para prevenir regressão no repositório próprio, `dotnet build DataBuildra.slnx --no-restore` passou com 0 avisos/erros e `dotnet test DataBuildra.slnx --no-restore --no-build` passou com 14/14 testes. Não houve alteração de código DataBuildra.

Decisão: manter `../dbt-main` como única referência local, somente leitura. P02 deve limitar-se a fluxos e símbolos apoiados em evidências; P28 exigirá uma referência com commit fixado e, se a comparação v1 for necessária, uma fonte v1 autorizada.

## Execução P02 — Arquitetura REA

Resultado: concluído. O mapa rastreável está em [P02-architecture.md](rea/P02-architecture.md). Ele registra diagramas e evidências de parse/load/resolução, compilação/templates, DAG/seleção/schedule, execução/adapters/cancelamento, materializações/transações e estado/metadados. Cada afirmação importante aponta para arquivo e símbolo da referência; os limites entre observação de código e comportamento validado estão explícitos.

Comandos de evidência: `rg --files`, `rg -n` e `Get-Content` em módulos selecionados sob `../dbt-main`. Não foi executado build/test da referência nem qualquer banco. Não houve alteração de código DataBuildra. A verificação documental de P02 confirmou seções, diagramas, fluxos e ligação ao inventário P01. Para prevenir regressão, `dotnet build DataBuildra.slnx --no-restore` passou com 0 avisos/erros e `dotnet test DataBuildra.slnx --no-restore --no-build` passou com 14/14 testes.

Decisão: os padrões observados serão insumos de especificação, não contratos copiados. P03 definirá contratos nativos C# e fixtures; não há alegação de compatibilidade.

## Execução P03 — Especificações

Resultado: concluído. Foram criados cinco documentos de especificação em `docs/specs/` para Core/Loader/Compiler/Graph/Planner, Engine/Adapters/Quality, State/Artifacts/Lineage, hosts/plataforma e fixtures/aceitação. Eles definem contratos nativos, requisitos de segurança, invariantes, limites do starter e critérios por etapa, sem declarar recursos como implementados.

Foram aceitos os ADRs 0002 (contratos nativos e fronteira de compatibilidade) e 0003 (compilação offline separada de execução). `docs/compatibility.md` agora possui a matriz inicial versionada e marca todos os cenários como `not-tested`, incluindo a referência observável 2.0.11 e a lacuna de dbt v1/commit fixado. A documentação referencia P01/P02 e não introduz dependência runtime de Python, Rust ou dbt.

Validação concluída: a verificação documental confirmou os cinco specs indexados, ADRs 0002/0003, matriz com referência/estado `not-tested` e status P03/P04; `dotnet build DataBuildra.slnx --no-restore` passou com 0 avisos/erros; `dotnet test DataBuildra.slnx --no-restore --no-build` passou com 14/14 testes. Não houve alteração de código de produção/teste nesta etapa.

## Execução P04 — Legal e governança

Resultado: concluído. A licença Apache-2.0 e NOTICE existentes foram preservados e verificados; nenhum titular ou licença foi inventado. Foram criados `GOVERNANCE.md`, `CODE_OF_CONDUCT.md` e `docs/legal/license-inventory.md`; contribuição, segurança, notices de terceiros e gate de nome foram atualizados.

O inventário verificou metadados locais dos cinco pacotes NuGet diretos nas versões restauradas e registra expressões MIT/Apache-2.0 com caminhos de evidência. Dependências transitivas, SBOM, vulnerabilidades e distribuição continuam pendentes, sem alegação de auditoria completa. O gate de marca continua fechado: não houve consulta externa, reserva, registro ou aprovação para publicar branding.

Validação concluída: a verificação documental confirmou licença Apache-2.0, NOTICE, políticas, inventário dos cinco pacotes diretos e gate de marca fechado; `dotnet build DataBuildra.slnx --no-restore` passou com 0 avisos/erros; `dotnet test DataBuildra.slnx --no-restore --no-build` passou com 14/14 testes. Não houve alteração de código de produção/teste e `../dbt-main` não precisou ser consultado nesta etapa.

## Execução P05 — Bootstrap .NET

Resultado: concluído. A solução `DataBuildra.slnx` já continha oito projetos de produção e um projeto xUnit, alvo `net10.0`, nullable/implicit usings, versões centralizadas e CI Windows/Linux. P05 preservou essa estrutura e completou a lacuna de análise estática: `Directory.Build.props` habilita explicitamente os analisadores integrados do SDK, nível `latest-recommended` e code style no build; o CI Release usa `--warnaserror`.

Foram corrigidos nove diagnósticos de analyzer revelados pela configuração: métodos utilitários sem estado em Loader/Compiler agora são estáticos; parâmetros do adapter SQL Server correspondem à interface; expectativas constantes de testes são reutilizadas. Não houve mudança de comportamento de produto. Não foram adicionados runtimes, dependências NuGet ou referências a Python, Rust ou dbt.

Validação concluída: `dotnet restore DataBuildra.slnx` passou; `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test DataBuildra.slnx --configuration Release --no-restore --no-build` passou com 14/14; smoke tests Release de `compile` e `plan` em `examples/sales` passaram. CI remoto não foi executado nesta etapa.

## Execução P06 — Core e SDK

Resultado: concluído. Foi criado `src/DataBuildra.Sdk`, dependente somente de Core, e foram adicionados ao Core tipos imutáveis de identidade, localização, diagnóstico, contexto de execução, capabilities e DTOs de contrato. O SDK define as fronteiras `IProjectLoader`, `IModelCompiler`, `IDependencyGraph`, `IExecutionPlanner`, `IEngine`, `IArtifactStore`, `IStateStore` e `IAdapterFactory`; operações de I/O recebem `CancellationToken`.

Foram incluídos testes de invariantes para `NodeId`, `Diagnostic`, `SourceLocation`, `RunContext`, coleções imutáveis e assinatura de cancelamento. Durante a validação, o teste revelou que versões numéricas eram rejeitadas por validação de identificador SQL; `NodeId` passou a aceitar versão limitada a letras, dígitos, ponto, sublinhado e hífen, mantendo package/nome como identificadores seguros. As implementações starter não foram reescritas para as interfaces novas; isso é deliberadamente postergado às etapas de seus módulos.

Validação concluída: restore da solução atualizada passou; `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test DataBuildra.slnx --configuration Release --no-restore --no-build` passou com 19/19; smoke tests Release de `compile` e `plan` passaram. Não houve consulta adicional nem alteração em `../dbt-main`.

## Execução P07 — Loader e perfis

Resultado: concluído. `ProjectLoader` agora implementa `IProjectLoader.LoadAsync` e retorna `ProjectDefinition` sem conexão. A configuração nativa starter valida diretório raiz/modelos, symlinks diretos, tamanho de arquivo, `config_version`, IDs, relações, chaves YAML duplicadas e chaves de topo desconhecidas. A precedência implementada é `defaults` → pasta em `models` → `model_overrides`; global/CLI e `schema.yml` são limites documentados, não recursos simulados.

Perfis continuam a usar somente `connection_string_env`: o loader retorna o handle da variável, sem ler ou serializar o segredo. Testes adicionados cobrem carga via SDK, precedência, YAML duplicado/desconhecido, diretório ausente e não vazamento do valor de uma variável de ambiente. A tentativa inicial de usar uma API ausente do YamlDotNet foi substituída por validação explícita das chaves de topo; a proteção contra YAML alias bomb e race de workspace permanece pendente.

Validação concluída: restore após a nova referência Loader→SDK passou; `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test DataBuildra.slnx --configuration Release --no-restore --no-build` passou com 25/25; smoke tests Release de `compile` e `plan` passaram. `../dbt-main` não foi consultado porque P01–P03 já definiram a evidência necessária.

## Execução P08 — Templates nativos

Resultado: concluído. O expansor regex foi substituído por `NativeTemplateRenderer` com `TemplateContext`, `TemplateLimits` e `TemplateException` localizada. O subconjunto literal resolve `ref`, `source`, `var`, `env_var`, `this` e `target`; `config()` aceita somente argumentos nomeados e não muda materialização nesta etapa. `env_var()` exige allowlist injetada, e o fluxo padrão não libera nenhuma variável.

Foram adicionadas fixtures para referências/contexto, `var`, allowlist/default de ambiente, delimitadores inválidos, localização e limite. Durante a validação, testes starter que esperavam exatamente `BuildException` foram ajustados para aceitar sua nova subclasse `TemplateException`, preservando cobertura específica de localização. Macros, dispatch, Jinja amplo, referências dinâmicas e versões de modelo permanecem fora do escopo e falham explicitamente.

Validação concluída: `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test DataBuildra.slnx --configuration Release --no-restore --no-build` passou com 31/31; smoke tests Release de `compile` e `plan` passaram. `../dbt-main` não foi consultado nesta etapa porque a especificação P03 e a arquitetura P02 já delimitam o comportamento próprio.

## Execução P09 — Macros e SQL compiler

Resultado: concluído. Foram adicionados `MacroDefinition`, `MacroRegistry`, seleção por adapter com fallback, `dispatch()`, `arg()` local, expansão aninhada, rastreio de dependências de macro e limite de recursão. O compilador continua determinístico e offline; a renderização trabalha somente em memória e não instancia adapter/conexão.

Golden tests cobrem SQL adapter-específico (`ISNULL` versus fallback `COALESCE`), dispatch, dependências aninhadas e recursão. Arquivos de macros, namespaces/pacotes, argumentos não literais e Jinja amplo permanecem explicitamente não implementados. O smoke `compile` escreve apenas artefatos gerenciados em `target/`, não realiza DDL/DML ou conexão de banco.

Validação concluída: `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test DataBuildra.slnx --configuration Release --no-restore --no-build` passou com 33/33; smoke tests Release de `compile` e `plan` passaram. `../dbt-main` não precisou ser consultado além das evidências P01/P02.

## Execução P10 — DAG e ciclos

Resultado: concluído. `TypedDependencyGraph` implementa o contrato `IDependencyGraph` e produz `GraphDefinition` imutável com nós topologicamente ordenados e índices de `Parents`/`Children`. A API starter `DependencyGraph.Sort` foi preservada; `DependencyGraph.Build` agora também expõe `ModelGraph` com índices de pais e filhos. As arestas permanecem no sentido upstream → downstream, nomes duplicados e referências ausentes falham antes do plano, e ciclos incluem caminho legível.

Foram adicionados testes para um diamante com índices, caminho de ciclo, fonte externa não executável, contrato tipado e 100 DAGs pseudoaleatórios com seed fixa, verificando que toda dependência precede seu consumidor. Kahn usa uma fila ordenada por identificador, garantindo desempate estável. O escopo não inclui seleção, exclusão ou `ExecutionPlan`: esses recursos pertencem exclusivamente ao P11. `../dbt-main` não foi consultado, pois P02 e a especificação própria já delimitam o comportamento do grafo nativo.

Validação concluída: `dotnet restore` passou; `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 38/38; smoke tests Release de `compile` e `plan` em `examples/sales` passaram. Os smokes permanecem offline e não executaram DDL/DML nem conexão de banco.

## Execução P11 — Seleção e plano

Resultado: concluído. Foi criado `DataBuildra.Planner`, dependente apenas de Core e SDK. `NativeExecutionPlanner` recebe grafo, request de seleção e capabilities declaradas, produz `ExecutionPlan` imutável com índices internos fatiados e não recebe adapter, provider ou conexão. O contrato `IExecutionPlanner` agora inclui `SelectionRequest`; cada `CompiledNode` carrega path relativo, tags imutáveis e capabilities requeridas.

Selectors nativos suportam nome, `fqn:`, `path:`, `tag:`, `type:` e `package:`, com ancestrais (`+node`), descendentes (`node+`), interseção por vírgula e união entre selectors. A política de dependências é explícita: `IncludeTransitive` acrescenta dependências, enquanto `RequireExplicit` falha; exclusão explícita de dependência sempre falha. Testes são incluídos indiretamente quando todos os pais diretos estão selecionados. Capability ausente falha antes de qualquer execução.

Testes de contrato cobrem todas as formas de seleção, interseção, expansões, testes indiretos, plano reproduzível, índices, exclusão/dependência, capability, cancelamento e ausência de referência a assemblies de adapter. `../dbt-main` não foi consultado: P02 e as especificações próprias bastaram para o comportamento nativo, sem alegação de paridade.

Validação concluída: `dotnet restore` passou; `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 44/44; smoke tests Release de `compile` e `plan` em `examples/sales` passaram. Os smokes são offline, não executaram DDL/DML nem abriram conexão de banco.

## Execução P12 — Adapter SDK

Resultado: concluído. `DataBuildra.Adapters.Abstractions` agora contém o contrato público v1 para `IDataBuildraAdapter`, dialeto, sessão e transação async descartáveis. O contrato separa quoting/renderização de I/O e cobre comandos parametrizados, consultas, catálogo, commit/rollback, capabilities e cancelamento. DTOs de relação, coluna, catálogo, comando, parâmetro, resultado e linha são imutáveis; identificadores são validados antes de renderização.

Foi criada uma suite comum reutilizável e um `FakeAdapter` em memória que a executa de ponta a ponta: quote/relação, execução parametrizada, query, catálogo, commit, rollback, descarte e cancelamento. O contrato de adapter é versionado como 1.0. O adapter SQL Server starter/legado foi preservado: sessão SqlClient, TLS, introspecção e teste de contrato contra banco real pertencem exclusivamente ao P13.

Validação concluída: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 46/46; smoke tests Release de `compile` e `plan` em `examples/sales` passaram offline. `../dbt-main` não foi consultado: as especificações nativas e a arquitetura P02 bastaram, sem alegação de paridade ou integração real.

## Execução P13 — SQL Server

Resultado: concluído com bloqueio de integração registrado. `SqlServerAdapter` implementa `IDataBuildraAdapter` v1 e mantém a interface legacy do executor starter. O provider exige TLS (`Encrypt=True`) e valida certificado por padrão; a exceção local `trust_cert: true` é documentada abaixo. Ele declara somente capabilities efetivamente disponíveis, implementa quoting de SQL Server, comandos parametrizados, query, introspecção via `INFORMATION_SCHEMA` e transação por sessão com rollback seguro ao descarte de transação pendente.

Foram adicionados testes unitários de contrato/TLS: versão, capabilities, quote/relação e rejeição de conexão insegura ou inválida. A inspeção não invasiva do host identificou um serviço SQL Server local ativo, mas `sqlcmd` não está instalado e não há variável `DATABUILDRA_TEST_SQLSERVER_CONNECTION`, schema descartável nem autorização explícita para conectar ou executar DDL. Para preservar mínimo privilégio, nenhuma credencial implícita foi tentada e nenhuma instância foi alterada. Esse é o bloqueio verificável que atende a alternativa do aceite; não há alegação de integração real.

Validação concluída: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 50/50; `dotnet test --filter FullyQualifiedName~SqlServerAdapterTests` passou com 4/4; smoke tests Release de `compile` e `plan` em `examples/sales` passaram offline. `../dbt-main` não foi consultado pois não era necessário à implementação nativa.

## Execução P14 — Materializações básicas

Resultado: concluído com validação unitária e limite de integração herdado do P13. Foram implementadas views, tabelas por staging/swap e modelos `ephemeral`. O compilador injeta dependências ephemeral como CTEs em ordem e rejeita ciclos; o executor não tenta materializar esses nós. Para tabelas SQL Server, o script usa nome staging único por run, `sp_getapplock` transacional, criação do staging antes de qualquer rename, backup do alvo somente no momento da promoção, rollback no `CATCH` e limpeza apenas de staging gerenciado. O alvo anterior nunca é `DROP`ado pelo script.

Testes exercitam CTE e ciclo ephemeral, sequência segura de staging/backup/promoção, lock, rollback e ausência de drop do alvo. Isso prova o contrato de geração e a preservação modelada em falha; não prova DDL/rollback no SQL Server real porque o bloqueio de conexão descartável autorizada do P13 permanece. Não foram implementados incremental, seed, snapshot ou executor paralelo.

Validação concluída: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 54/54; `dotnet test --filter FullyQualifiedName~MaterializationTests` passou com 4/4; smoke tests Release de `compile` e `plan` em `examples/sales` passaram offline. `../dbt-main` não foi consultado, pois as especificações nativas bastaram.

## Atualização operacional TLS — 10/12/2026

Por autorização explícita do usuário, foi implementado o opt-in `trust_cert: true`, alinhado ao nome documentado pelo adapter dbt-sqlserver e limitado a `local_development: true` e a endpoint localhost/máquina atual. O padrão permanece seguro (`false`), e uma connection string com `TrustServerCertificate=True` não pode ignorar a política sem os dois flags de perfil. Build Release e 56 testes passaram. O perfil de exemplo foi alterado apenas durante o diagnóstico e restaurado antes do término.

Com o opt-in temporário `trust_cert: true`, autenticação integrada do Windows e `Encrypt=True`, o comando somente leitura `debug` conectou a `localhost\SQLEXPRESS02` e retornou `Connection OK`. Não foram executados DDL/DML, nem acessados objetos do usuário. A integração P13/P14 que exige schema descartável autorizado continua bloqueada; não declarar suite real executada.

## Execução P15 — Executor e DAG runtime

Resultado: concluído. O executor agora recebe `ExecutionOptions` e usa scheduler concorrente limitado por `MaxParallelism`, preservando a assinatura starter como wrapper sequencial. Estados foram ampliados para Pending/Ready/Running/Success/Failed/Skipped/Cancelled. Descendentes de falha, timeout ou skip são bloqueados; independentes continuam, salvo `FailFast`, que marca pendentes como skipped. Cancelamento externo chega ao adapter; timeout por nó gera falha terminal.

Retry é explicitamente seguro: apenas `CountFailuresAsync` pode repetir e somente quando o adapter classifica a exceção como transitória; materialização/DDL nunca é repetida automaticamente. Testes em adapter de memória validam concorrência limitada, falha/bloqueio, independência, fail-fast, timeout e retry; o teste starter de cancelamento pré-dispatch continua verde. Timeout global, telemetria/eventos, retries de DDL e execução distribuída permanecem fora do escopo.

Validação concluída: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 61/61; `dotnet test --filter FullyQualifiedName~ExecutionRuntimeTests` passou com 5/5; smoke tests Release de `compile` e `plan` em `examples/sales` passaram offline. `../dbt-main` não foi consultado, pois P02 e os contratos nativos foram suficientes.

## Execução P16 — Artefatos e logs

Resultado: concluído. Foi criado o projeto nativo `DataBuildra.Artifacts`, integrado à CLI. `compile` agora grava cada SQL em `target/compiled/` e emite `target/manifest.json` v1; `run`, `test` e `build` emitem `target/run_results.json` v1. O manifesto inclui projeto, versão do motor, nós, edges, configuração redigida, hashes SHA-256, adapter e capabilities. O resultado de execução inclui run ID, timestamps UTC, status, elapsed, diagnósticos e resultados por nó com `affected_rows` explícito como desconhecido quando não disponível.

As definições públicas estão em `schemas/manifest.schema.json` e `schemas/run_results.schema.json`; as fixtures correspondentes são validadas nos testes. `AtomicFileArtifactStore` rejeita caminhos absolutos/travessia e diretórios vinculados, escreve em arquivo temporário e substitui o destino no mesmo volume. Objetos JSON têm chaves sensíveis e valores semelhantes a connection strings redigidos. SQL compilado é deliberadamente texto, mas também passa pela escrita atômica; modelos não devem conter segredos. Não há alegação de compatibilidade com artefatos dbt, nem suporte a catálogo/freshness/lineage/state — essas etapas continuam pendentes.

Validação concluída: `dotnet restore` passou; `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 65/65; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~ArtifactTests` passou com 4/4; smoke Release `compile --project-dir examples/sales` passou e produziu manifesto v1 e 3 SQLs compilados. A busca de dependências nos `.csproj`, `Directory.Packages.props` e `.slnx` não encontrou Python, Rust ou dbt. `../dbt-main` não foi consultado: o contrato nativo definido no MASTER foi suficiente.

## Execução P17 — CLI MVP

Resultado: concluído. A CLI agora oferece `init`, `debug`, `parse`, `compile`, `plan`, `run`, `build`, `test`, `list`, `lineage` e `version`. Foram implementadas as flags `--project-dir`, `--profiles-dir`, `--target`, `--select`, `--exclude`, `--threads`, `--timeout`, `--fail-fast`, `--log-format` e `--apply`. Seleção suporta nome exato e expansões `+modelo`/`modelo+`; exclusão de dependência requerida falha explicitamente. `run`/`build` requerem `--apply`; uso/configuração inválidos retornam 2, falha da execução retorna 1 e SIGINT retorna 130. `--target` e `--profiles-dir` são encaminhados ao loader; o target `local` do exemplo é opt-in para certificado local não confiável.

Foram adicionados testes de processo para `init`, `parse`, `list` com seleção e o exit code de `run` sem `--apply`. O pacote da CLI foi criado e instalado com `dotnet tool install --tool-path` em diretório temporário do repositório; a ferramenta instalada executou `version`, `init` e `compile`. O smoke somente leitura `debug --project-dir examples/sales --target local --log-format json`, com autenticação integrada local e `Encrypt=True`, retornou `{"status":"ok","adapter":"sqlserver"}`. Não houve DDL/DML, criação de schema/tabela nem execução de `run`/`build` contra a instância SQL Server.

Validação concluída: `dotnet restore` passou; `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 67/67; a tool instalada concluiu `version`, `init` e `compile`; o debug SQL Server somente leitura passou. `../dbt-main` não foi consultado porque o escopo foi nativo e os contratos existentes foram suficientes. Persistem fora de escopo: seletor completo do P11 na CLI, `--vars`, full-refresh, seeds, snapshots, docs e comando clean.

## Execução P18 — Data quality

Resultado: concluído. Foram implementados testes genéricos `not_null`, `unique`, `accepted_values` e `relationships`, além de teste singular SQL que conta as linhas inválidas retornadas. YAML aceita `severity: warn|error`, valores aceitos, relação, SQL singular e `store_failures`. O resultado por nó agora diferencia `QualityOutcome.Violation` (dados inválidos) de `QualityOutcome.ExecutionError` (falha de consulta/persistência), e `Warning` não falha o build. Esse outcome é registrado no `run_results` nativo.

`store_failures` é duplo opt-in: o profile precisa declarar `allow_store_failures: true` e a CLI receber `--store-failures`. O adapter grava apenas `recorded_at_utc`, modelo, tipo do teste e contagem em `[databuildra_quality].[failure_counts]`, que precisa ter sido provisionada/permitida; nenhuma amostra de linha ou PII é persistida. O `setup.sql` do exemplo foi atualizado somente para preparar essa tabela em banco descartável, mas não foi executado nesta etapa.

Validação concluída: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 72/72; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~QualityTests` passou com 5/5; smoke Release de `compile --select revenue` passou offline. Os testes cobrem fixture YAML, os quatro tipos genéricos, singular, warn, violação, falha de execução, opt-in e contagem sem amostras. Não houve teste de qualidade contra SQL Server real, DDL/DML ou dados do usuário; falta schema descartável autorizado com dados de falha para essa integração. `../dbt-main` não foi consultado porque a especificação nativa bastou.

## Execução P19 — Incremental

Resultado: concluído por contrato e testes unitários. Modelos incrementais aceitam `append`, `upsert` e `delete_insert`, com `unique_key` simples ou composta no YAML. Upsert/delete-insert rejeitam chave vazia. SQL Server gera staging único, `sp_getapplock`, transação, delete+insert para atualização e insert de novos dados; `MERGE` não é usado. A primeira execução cria a tabela, e exceções fazem rollback e limpam somente o staging gerenciado. `{{ is_incremental() }}` resolve para `0` em compile offline. `--full-refresh` exige `run`/`build` e o já obrigatório `--apply`, e troca a estratégia incremental pelo swap seguro de tabela.

Validação concluída: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~IncrementalTests` passou com 5/5; a suite completa passou com 77/77. Os testes comprovam geração transacional para as três estratégias, ausência de MERGE, exigência de chave, `is_incremental` offline, idempotência lógica e atualização de dado tardio. Não houve execução contra SQL Server real, portanto idempotência física, timeout, concorrência e schema drift permanecem sem evidência de integração por falta de schema descartável autorizado. `../dbt-main` não foi consultado, pois o contrato nativo do MASTER bastou.

## Execução P21 — Snapshots SCD2

Resultado: concluído por contrato e testes unitários. O motor puro suporta as estratégias `check` e `timestamp`, somente com clock/timestamps UTC, e mantém intervalos `valid_from_utc`/`valid_to_utc` e uma chave de versão determinística. Uma alteração encerra a versão ativa e abre outra; repetição é idempotente. Dado timestamp atrasado preserva a versão atual, e alteração com timestamp igual gera explicitamente uma substituição de duração zero. O histórico rejeita mais de uma versão ativa por chave. Hard delete é opt-in por política `ignore`, `invalidate` ou `tombstone`; o padrão não elimina histórico.

O loader aceita `snapshots` no YAML e o adapter SQL Server renderiza fechamento/inserção transacionais com `XACT_ABORT`, `TRY/CATCH` e rollback; `ApplySnapshotAsync` executa esse plano. A validação foi feita em memória e por contrato de SQL gerado: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~SnapshotTests` passou com 7/7; a suíte completa passou com 87/87. Não foi necessário consultar `../dbt-main`, pois os requisitos nativos do MASTER definem o escopo. Limitações registradas: não há comando `snapshot` na CLI, schema/DDL de histórico nem teste de rollback físico contra SQL Server; consequentemente, não há alegação de compatibilidade dbt ou de integração real.

## Execução P22 — Sources e freshness

Resultado: concluído por contrato e fixtures unitárias. Fontes agora retêm catálogo declarativo de colunas, owner e SLA por tabela. O SLA exige `loaded_at`, `warn_after_minutes`, `error_after_minutes` e UTC; o avaliador classifica fonte em `Fresh`, `Warn`, `Error` ou `Unavailable`, com diagnóstico explícito para timestamp nulo, futuro, timezone inválido e falha de acesso. A fonte permanece read-only: hooks YAML são rejeitados pelo loader, não interpretados nem executados.

O adapter SQL Server passou a renderizar e executar apenas `SELECT MAX([loaded_at])` para uma relação/coluna validadas; o contrato de catálogo do adapter permanece separado do catálogo declarado pelo projeto. O exemplo `sales` recebeu owner, colunas e política freshness de `raw.orders`. Validação: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~FreshnessTests` passou com 8/8; a suíte completa passou com 95/95. `../dbt-main` não foi consultado porque o contrato nativo do MASTER foi suficiente. Limitações: não há comando CLI `freshness`, artefato `freshness.json` nem execução/diagnóstico de conexão contra SQL Server real; portanto não há alegação de compatibilidade dbt.

## Execução P23 — Packages e extensões

Resultado: concluído por contrato, fixtures e smoke local. `packages.yml` aceita somente dependências locais allowlisted, com nome, versão fixa e path relativo sob o projeto. O resolvedor valida manifesto, namespace, dependências de versão exata, conflitos e ciclos; paths absolutos/traversal, reparse points, Git, registry remoto e scripts de instalação são bloqueados. `databuildra deps` calcula SHA-256 determinístico do conteúdo e grava `packages.lock.json` atômico. O exemplo `sales` inclui um pacote sintético local e seu lockfile gerado.

O SDK agora define contrato de plugin v1, descritor de compatibilidade e registry explícito de factories de adapter. Nenhuma assembly de pacote é descoberta, carregada ou executada pelo host — código C# arbitrário não é tratado como sandbox seguro. Validação: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~PackageResolverTests` passou com 5/5; a suíte completa passou com 100/100; smoke `dotnet run --project src/DataBuildra.Cli --configuration Release --no-build -- deps --project-dir examples/sales` passou e gerou lock com hash. `../dbt-main` não foi consultado: o contrato nativo bastou. Limites: não há suporte a registry/Git, resolução transitiva remota, instalação de plugin nem worker isolado para extensões C#.

## Execução P24 — Estado e recuperação

Resultado: concluído por contrato e testes locais. Foi criado `DataBuildra.State` com `SqliteStateStore`, migration SQL mínima e upsert de snapshots versionados. Os fingerprints SHA-256 incorporam SQL, adapter, versão do compilador e hashes transitivos dos pais; `Modified` invalida nó alterado e descendentes. A seleção de retry é determinística e inclui falha e descendentes, preservando um snapshot de configuração sem secrets.

Validação: `dotnet restore` passou após adicionar SQLite; a primeira restauração revelou a vulnerabilidade alta transitiva de `SQLitePCLRaw.lib.e_sqlite3` 2.1.11, corrigida por pin explícito 2.1.14 antes da validação final. `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~StateTests` passou com 2/2; a suíte completa passou com 102/102. `../dbt-main` não foi consultado, pois o contrato nativo bastou. Limitações: não há CLI `state:modified`/`retry`, defer com catálogo autorizado, histórico de runs completo, reconciliação pós-commit ou limpeza de relações físicas.

## Execução P25 — Docs e lineage

Resultado: concluído por geração offline e fixtures. `ArtifactBuilder` passou a produzir `lineage.json` com relações upstream/downstream explícitas, `catalog.json`, `freshness.json` e HTML estático em `docs/index.html`. A documentação aplica HTML encoding em dados do projeto; a fixture verifica que conteúdo semelhante a tag não é executável/renderizado como markup. O comando `databuildra docs --project-dir examples/sales` gera os quatro arquivos em `target/`; o comando `lineage` continua a oferecer Mermaid no stdout.

Validação: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~DocumentationTests` passou com 1/1; a suíte completa passou com 103/103; smoke da CLI `docs` passou. `../dbt-main` não foi consultado, pois o comportamento nativo definido no MASTER bastou. Limitações: catálogo é declarativo, freshness não consulta banco nessa CLI, HTML não tem servidor e lineage por coluna/SQL inferido permanece fora do escopo.

## Execução P26 — PostgreSQL

Resultado: concluído por contrato e teste unitário. Foi criado `DataBuildra.Adapters.PostgreSql`, baseado em Npgsql e ADO.NET, com dialeto de quoting duplo, sessão async, parâmetros, transações e capabilities. O provider possui planos próprios para tabela, seed e snapshot, sem reutilizar SQL Server. A fixture valida quoting e a presença dos comandos PostgreSQL esperados.

Validação: `dotnet restore` passou após adicionar Npgsql; `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~PostgreSqlTests` passou com 1/1; a suíte completa passou com 104/104. Não havia instância PostgreSQL descartável autorizada, portanto não houve conexão, DDL/DML, suite comum contra banco real nem fixture física de seed/snapshot. `../dbt-main` não foi consultado: o contrato nativo bastou.

## Execução P27 — DuckDB

Resultado: concluído por contrato e fixture local. Foi criado `DataBuildra.Adapters.DuckDb` com dependência `DuckDB.NET.Data.Full`, dialeto próprio de aspas duplas, planos específicos para tabela, seed e snapshot e limite explícito de uma gravação concorrente. O contrato declara que promoção/swap e locks não são suportados. A fixture valida quoting e os planos, sem reutilização de SQL Server/PostgreSQL.

Validação: `dotnet restore` passou; `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~DuckDbTests` passou com 1/1; a suíte completa passou com 105/105. O host ainda não fornece path local para abrir sessão DuckDB, portanto não houve I/O, materialização física, seed ou snapshot executados. `../dbt-main` não foi consultado.

## Execução P28 — Compatibilidade dbt

Resultado: em andamento, sem implementação de compatibilidade declarada. Foi feita auditoria somente leitura de `../dbt-main`: a cópia contém workspace Cargo/Rust v2.0.11 e `pyproject.toml`, mas não possui `.git`/commit fixável, fonte v1 local nem CLI/runtime dbt instalado e executável. A busca encontrou componentes Rust que leem `dbt_project.yml`, mas isso é evidência arquitetural e não substitui a execução comparativa. Nenhum arquivo da referência foi modificado.

Consequentemente, não foi possível executar o harness diferencial, comparar DAG/SQL/erros/artefatos nem validar um importador contra dbt. A matriz permanece `not-tested`; não há alegação de subconjunto Jinja ou de compatibilidade. Para completar P28 será necessário fornecer uma referência dbt v1/v2 com commit fixado, runtime executável isolado e fixtures/schemas descartáveis autorizados. Não foram alterados código de produto ou testes nesta tentativa.

## Execução P29 — API e metadados

Resultado: concluído por contrato HTTP, migration SQL e testes locais. Foi criado o host `DataBuildra.Api` em ASP.NET Core/.NET 10, com OpenAPI em `/openapi/v1.json`, health check, CRUD inicial de projetos, criação idempotente de runs e evento SSE de status. O contrato está em `docs/specs/api-v1.md`.

Com `DATABUILDRA_API_CONNECTION_STRING`, o host usa `PostgresMetadataStore`, Npgsql e Dapper com comandos parametrizados. A migration versionada `src/DataBuildra.Api/Migrations/001_initial.sql` cria `databuildra_projects` e `databuildra_runs`, incluindo a restrição única da chave de idempotência. Sem essa configuração, há armazenamento em memória estritamente para desenvolvimento e testes HTTP; ele não é persistência de produção. Não há Entity Framework, Python, Rust ou dbt no runtime.

Validação real: `dotnet restore` passou; `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~ApiTests` passou com 3/3; a suíte completa passou com 108/108. Os testes exercitam OpenAPI, validação de payload, CRUD HTTP, idempotência de run, SSE, conteúdo da migration e redaction de uma string de conexão enviada como campo desconhecido. O pacote Dapper 2.1.100 foi fixado centralmente. `../dbt-main` não foi consultado: a etapa é nativa e o contrato do MASTER foi suficiente.

Limitações: não há PostgreSQL descartável autorizado neste ambiente, então a aplicação física da migration e I/O Dapper contra um servidor real não foram executados; a operação deve aplicar a migration antes de configurar a API com a connection string. A execução de run é apenas o registro de estado `queued`; worker, claim, lease, recuperação e cancelamento pertencem ao P30.

## Execução P30 — Worker persistente

Resultado: concluído por contrato, migration e testes de recuperação. Foi criado `DataBuildra.Worker` com `IRunQueue`, fila em memória para teste e `PostgresRunQueue` parametrizada com Dapper/Npgsql. Jobs têm chave de idempotência, claim atômico, lease, heartbeat, cancelamento e estados terminais. A migration `002_run_queue.sql` registra payload JSONB, owner/expiração do lease, intenção de cancelamento e índice de claim. O SQL de claim usa `FOR UPDATE SKIP LOCKED`.

O `PersistentWorker` recebe uma abstração de executor e `EngineRunExecutor` delega explicitamente ao `ExecutionEngine` existente após resolver os modelos e opções, sem duplicar a execução do motor. Os 5 testes P30 comprovam disputa concorrente (um único claim), recuperação após expiração de lease simulando crash, idempotência, heartbeat, cancelamento de job em fila e campos essenciais da migration.

Validação: `dotnet restore` passou; `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~WorkerTests` passou com 5/5; a suíte completa passou com 113/113. `../dbt-main` não foi consultado porque esta é uma infraestrutura nativa e o MASTER definiu o comportamento.

Limitações: não houve PostgreSQL descartável para executar a migration ou confirmar lock/lease em I/O real; não há host/serviço de longa duração, polling contínuo, endpoint HTTP de cancelamento ou integração do resolver de modelos com o armazenamento de projetos. Esses pontos exigem composição operacional posterior, sem invalidar os contratos testados desta etapa.

## Execução P31 — Scheduler

Resultado: concluído por contrato e testes de relógio. Foi criado `DataBuildra.Scheduler` com cron de cinco campos, timezone via `TimeZoneInfo`, misfire `Skip`/`FireOnce`, no-overlap, histórico e retry limitado. `SchedulerEngine` recebe `TimeProvider`; os dois testes usam relógio determinístico e cobrem cron/retry/histórico e misfire. Build Release passou com 0 avisos/erros; testes P31 passaram 2/2 e a suíte completa 115/115. `../dbt-main` não foi necessário.

Limitações: não há persistência de agenda/histórico, daemon de polling, suporte completo a expressões cron nem execução física em transições DST ambíguas; tais aspectos requerem integração operacional posterior.

## Execução P32 — Segurança e RBAC

Resultado: concluído por configuração e evidências locais. Foram adicionados guard de identidade, escopo de projeto, auditoria sem secrets, `EnvironmentSecretProvider` e JWT bearer/OIDC configurável por `Authentication:Oidc:Authority` e `Authentication:Oidc:Audience`. Testes HTTP provam 401 sem identidade e 403 para execução fora do escopo; build Release passou com 0 avisos/erros e testes API 4/4 passaram.

O usuário autorizou IdP descartável: foram criados `docker-compose.keycloak.yml` e realm sintético. `docker compose ... config` passou. Após iniciar Docker Desktop, o Keycloak foi iniciado em `http://localhost:8180`; metadata do realm e token por password grant do usuário sintético foram obtidos com sucesso. A porta 8080 estava ocupada e a configuração foi movida para 8180. O container permanece local/descartável; não há credencial real no repositório.

## Registro de prompts

## Execução P33 — Angular

Resultado: concluído. O dashboard Angular consome contratos HTTP reais para projetos, runs, cancelamento, conexões, agenda, DAG, testes e freshness. Os recursos de conexão e agenda no host API persistem em memória ou PostgreSQL/Dapper pelas migrations `002_dashboard_resources.sql` e `003_project_insights.sql`. A conexão armazena apenas `name`, `adapter` e uma referência de segredo em formato de variável de ambiente; não aceita nem devolve connection string, senha ou valor de secret. A agenda é validada pelo mesmo parser do Scheduler e pode solicitar manualmente um run idempotente por minuto UTC. A UI importa explicitamente artefatos reais de `target/`, e a API extrai DAG, freshness e resultados sem guardar/devolver o JSON bruto.

E2E integrado sem mocks: Keycloak local em `http://localhost:8180`, API em `http://localhost:5099` e Angular em `http://localhost:4300` foram executados simultaneamente. No navegador, o botão de entrada iniciou Authorization Code + PKCE, o usuário sintético autenticou no Keycloak, o callback removeu o código da URL e a UI passou ao estado autenticado. Pela própria UI foi criado/listado o projeto `e2e-sales` e carregado seu painel com DAG, runs, conexão, agenda, testes e freshness. O proxy Angular encaminhou `/api` à API e o interceptor enviou o Bearer. A API preserva `sub`/`realm_access` com `MapInboundClaims = false`; o teste `SignedBearerWithIssuerAudienceAndKeycloakRoleReachesProtectedRoute` cobre issuer, audience, assinatura e role Keycloak.

Persistência física: um container descartável `postgres:17-alpine` recebeu, com `ON_ERROR_STOP`, as migrations `001_initial.sql`, `002_dashboard_resources.sql` e `003_project_insights.sql`. O primeiro smoke revelou que Dapper não materializava diretamente `timestamptz` nos records públicos; `PostgresMetadataStore` passou a usar rows internos `DateTime` e conversão UTC explícita para `DateTimeOffset`. Após a correção, um token real do Keycloak criou e releu projeto, conexão, agenda, run, dois nós/uma aresta de DAG e freshness no PostgreSQL. O container foi removido ao final.

Validação final: `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore` passou 120/120; `npm run build` passou; `npm test -- --watch=false --browsers=ChromeHeadless` compilou e reportou `TOTAL: 1 SUCCESS` no Edge 158. O launcher registrou três falhas ao iniciar o processo headless e a sessão permaneceu aberta após o resultado, sendo interrompida manualmente; a asserção passou, mas o encerramento limpo desse runner local permanece uma limitação de infraestrutura. Não houve consulta a `../dbt-main`, pois P33 implementa contratos próprios da plataforma e não exigiu REA.

Comandos adicionais de integração: `docker compose -f docker-compose.keycloak.yml up -d --force-recreate`, `dotnet run --no-build --configuration Release --project src/DataBuildra.Api/DataBuildra.Api.csproj`, `npm start -- --host 127.0.0.1 --port 4300`, `docker run --rm ... postgres:17-alpine` e `psql -v ON_ERROR_STOP=1` para cada migration. Arquivos criados/modificados nesta conclusão: `src/DataBuildra.Api/Program.cs`, `src/DataBuildra.Api/MetadataStore.cs`, `tests/DataBuildra.Tests/ApiTests.cs`, `src/DataBuildra.Web/package.json`, `src/DataBuildra.Web/proxy.conf.json`, `docker/keycloak/databuildra-dev-realm.json`, `docs/specs/security-rbac.md`, `docs/specs/api-v1.md` e `docs/status.md`.

Limitações registradas, sem bloquear o aceite de P33: renovação automática do access token ainda não existe; o read-model de insights é escopado por projeto, não por revisão/run; e a agenda persistida ainda não é consumida por um daemon do `DataBuildra.Scheduler`. Esses itens pertencem ao endurecimento operacional posterior e não foram declarados como concluídos.

## Execução P34 — Lineage por coluna

Resultado: concluído. Foi criado o módulo puro `DataBuildra.Lineage`, sem I/O ou dependência de adapter, com lexer, AST e resolvedor conservador para o subconjunto documentado de SQL Server, PostgreSQL e DuckDB. Ele resolve aliases de relação/coluna, CTEs não recursivas, joins, referências qualificadas/não qualificadas e expansão de estrela por catálogo. Cópia direta é `Exact`, expressão inteiramente resolvida é `Derived` e ambiguidade ou sintaxe fora do subconjunto é `Unknown` sem origens. Limites explícitos: SQL de 1 MiB, 256 projeções, 64 fontes e 32 CTEs.

O `ArtifactBuilder` integra o resultado ao `lineage.json`: `column_edges` contém somente relações comprovadas e `column_unknowns` registra coluna/motivo separadamente. O schema público `schemas/lineage.schema.json` versiona esses campos. No smoke `examples/sales`, o comando `docs` gerou 3 nós, 2 arestas de tabela, 6 arestas de coluna e 1 unknown para `COUNT(*)`; nenhuma origem foi inventada para o aggregate sem coluna resolvível.

REA somente leitura: [P34-column-lineage.md](rea/P34-column-lineage.md) registra hashes e símbolos da cópia observada 2.0.11. A referência expõe contratos de aresta e erros de ambiguidade/plano não suportado, mas declara o provider concreto citado como indisponível no crate aberto. Não houve execução, cópia literal, tradução de algoritmo ou alegação de paridade; `.git` continua ausente e P28 não muda de estado.

TDD e validação: a primeira execução específica falhou 9/9 com `NotImplementedException`, comprovando o teste antes da implementação. Após implementar e ampliar as fixtures, `dotnet restore DataBuildra.slnx` passou; `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; testes P34 passaram 14/14; a suíte completa passou 134/134; e `dotnet run --project src/DataBuildra.Cli/DataBuildra.Cli.csproj --configuration Release --no-build -- docs --project-dir examples/sales` passou. O primeiro smoke, executado antes de um novo restore após alterar referências de projeto, falhou com `FileNotFoundException` por `.deps.json` desatualizado; restore/build corrigiram a composição e o smoke seguinte passou.

Arquivos criados: `src/DataBuildra.Lineage/DataBuildra.Lineage.csproj`, `src/DataBuildra.Lineage/ColumnLineage.cs`, `tests/DataBuildra.Tests/ColumnLineageTests.cs`, `schemas/lineage.schema.json`, `docs/specs/column-lineage.md` e `docs/rea/P34-column-lineage.md`. Arquivos modificados: `DataBuildra.slnx`, `src/DataBuildra.Artifacts/DataBuildra.Artifacts.csproj`, `src/DataBuildra.Artifacts/ArtifactStore.cs`, `tests/DataBuildra.Tests/DataBuildra.Tests.csproj`, `docs/specs/README.md`, `docs/specs/state-artifacts-lineage.md` e `docs/status.md`. Nenhum pacote NuGet ou runtime Python, Rust ou dbt foi adicionado.

Limitações: o subconjunto não analisa SQL dinâmico, DML, procedures, CTE recursiva, lateral/apply, set operations, subqueries, semântica de UDF ou tipos. Catálogo é fornecido pelo chamador e não é consultado no banco. Construções fora desse limite permanecem `Unknown`; não são tratadas como erro de compilação do modelo nem como lineage comprovado.

| ID | Descrição | Status | Dependências | Critério de aceite | Evidências / testes / pendências e decisões |
|---|---|---|---|---|---|
| P01 | Inventário REA | Concluído | Nenhuma | Inventário rastreável e lacunas registradas | Aceite atendido: [inventário P01](rea/P01-inventory.md) registra referência v2 observada, licença, hashes, módulos, testes e lacunas v1/commit. |
| P02 | Arquitetura REA | Concluído | P01 | Diagramas e fluxos com evidência | Aceite atendido: [mapa P02](rea/P02-architecture.md) contém diagramas, fluxos, símbolos, invariantes, casos extremos e limites de evidência. |
| P03 | Especificações | Concluído | P01, P02 | Contratos e critérios de aceite versionados | Aceite atendido: specs versionadas, fixtures, ADRs 0002/0003 e matriz inicial `not-tested` registrados. |
| P04 | Legal e governança | Concluído | P01, P03 | Sem licenças inventadas ou branding liberado | Aceite atendido: licença/NOTICE preservados, políticas e inventário com limites explícitos, gate de marca fechado. |
| P05 | Bootstrap .NET | Concluído | P03, P04 | Build e testes iniciais reais | Aceite atendido: solução .NET 10, CPM, analyzers, xUnit e CI básico verificados; build/test Release reais passaram. |
| P06 | Core e SDK | Concluído | P03, P05 | Contratos compilam e testes passam | Aceite atendido: Core imutável e SDK compilam; invariantes e `CancellationToken` cobertos por 5 novos testes. |
| P07 | Loader e perfis | Concluído | P03, P05, P06 | Projeto válido carrega; segredo não vaza | Aceite atendido: projeto nativo válido carrega pelo SDK e testes comprovam que o segredo não é lido/exposto. |
| P08 | Templates nativos | Concluído | P03, P06, P07 | Fixtures resolvem referências e rejeitam inválidos | Aceite atendido: fixtures resolvem contexto/referências e rejeitam sintaxe, allowlist e limites inválidos com localização. |
| P09 | Macros e SQL compiler | Concluído | P03, P08 | Golden tests e zero escrita no banco | Aceite atendido: golden tests de macro/dispatch passam e a compilação permanece offline, sem escrita no banco. |
| P10 | DAG e ciclos | Concluído | P03, P06, P09 | DAG diamante e ciclos validados | Aceite atendido: `TypedDependencyGraph`, índices imutáveis, ordenação estável, diamante, caminho de ciclo, fonte externa não executável e 100 DAGs aleatórios foram validados em 38 testes. |
| P11 | Seleção e plano | Concluído | P03, P10 | Seleções reproduzíveis e plano sem DDL | Aceite atendido: selectors determinísticos, políticas explícitas de dependência, plano imutável, capability checks e 44 testes validados sem adapter/DDL. |
| P12 | Adapter SDK | Concluído | P03, P06, P11 | Fake adapter e testes de contrato reais | Aceite atendido: contrato v1 de adapter/sessão/dialeto/transação/catálogo/capabilities, fake em memória e suite comum foram exercitados em 46 testes. |
| P13 | SQL Server | Concluído | P03, P12 | Suite de contrato com banco real ou bloqueio registrado | Aceite alternativo atendido: provider v1/TLS/sessão/introspecção/transação e 4 testes unitários; integração real bloqueada sem conexão descartável autorizada, registrada acima. |
| P14 | Materializações básicas | Concluído | P03, P09, P12, P13 | Sem perda da tabela anterior em falha testada | Aceite atendido por geração/teste: staging, lock, rollback, backup/promoção e ausência de drop do alvo; validação real de DDL permanece bloqueada conforme P13. |
| P15 | Executor e DAG runtime | Concluído | P03, P10, P11, P14 | Testes de concorrência e cancelamento | Aceite atendido: scheduler limitado, estados, bloqueio, fail-fast, timeout, cancelamento e retry seguro foram validados em 61 testes. |
| P16 | Artefatos e logs | Concluído | P03, P15 | Schemas e fixtures de artefatos validados | Aceite atendido: schemas v1 públicos, fixtures validadas, redaction e escrita atômica cobertas por 4 testes; smoke compile gerou manifesto e SQL. |
| P17 | CLI MVP | Concluído | P03, P07, P11, P15, P16 | CLI instalada/testada com fluxo SQL Server | Aceite atendido: tool empacotada/instalada e smoke `init`/`compile`; `debug` SQL Server somente leitura passou. DDL/DML continuam não executados. |
| P18 | Data quality | Concluído | P03, P14, P15 | Violações e falhas de execução distintas | Aceite atendido: outcome explícito, fixtures unitárias, severidade, singular e store failures duplo opt-in foram validados em 5 testes. |
| P19 | Incremental | Concluído | P03, P14, P15 | Idempotência, late data e falhas testadas | Aceite atendido por contrato: estratégias e falhas de renderização testadas; integração real de idempotência/late data continua explicitamente limitada. |
| P20 | Seeds CSV | Concluído | P03, P12, P15 | Repetição não duplica registros | Aceite atendido: `seed --apply` carregou `customers.csv` duas vezes no `DataBuildraDemo` descartável, com substituição transacional e 2 linhas por carga. |
| P21 | Snapshots SCD2 | Concluído | P03, P12, P15 | Histórico consistente nos cenários definidos | Aceite atendido por contrato: motor UTC SCD2, version key, idempotência, timestamp igual/atrasado, duplicidade ativa e deleções foram validados em 7 testes; plano SQL contém transação e rollback gerados. Integração física e CLI continuam fora da evidência. |
| P22 | Sources e freshness | Concluído | P03, P07, P12 | Fixtures de SLA, nulos e erros | Aceite atendido por 8 fixtures: SLA/futuro/nulo/erro de acesso, metadados YAML, quoting e política de hooks read-only. Acesso SQL Server físico e CLI/artefato permanecem pendentes. |
| P23 | Packages e extensões | Concluído | P03, P06, P07 | Resolução reproduzível e segura | Aceite atendido: lock SHA-256 determinístico, allowlist, namespace, conflitos, ciclo, traversal e registry SDK explícito foram validados em 5 testes e smoke CLI. Fontes remotas e execução de assemblies permanecem bloqueadas. |
| P24 | Estado e recuperação | Concluído | P03, P16, P19, P21, P23 | Cache invalida corretamente e retry rastreável | Aceite atendido por 2 testes SQLite/puro: snapshot persistente, invalidação transitiva e retry determinístico. Defer/reconciliação física continuam limitados. |
| P25 | Docs e lineage | Concluído | P03, P16, P22, P24 | Grafo correto e HTML sanitizado | Aceite atendido: artefatos lineage/catalog/freshness, HTML encoded e smoke CLI docs; 1 fixture prova sanitização. Catálogo físico permanece uma limitação; lineage por coluna foi entregue separadamente em P34. |
| P26 | PostgreSQL | Concluído | P03, P12, P14, P20, P21 | Contrato por banco com evidência | Aceite atendido por contrato/renderização Npgsql e 1 teste; integração real de materializações, seeds e snapshots permanece sem evidência. |
| P27 | DuckDB | Concluído | P03, P12, P14, P20, P21 | Contrato por banco e restrições documentadas | Aceite atendido por dialeto/planos e 1 fixture; limite single-writer documentado. Execução local real permanece pendente. |
| P28.00 | Reorganização documental | Concluído (HF01) | P28 original em andamento | Documentos sincronizados, baseline validado e exceção registrada | HF01 antecipou apenas o subconjunto P35 exercitado por `AdvancedFeaturesTests`; restore, build Release sem avisos, 149/149 testes e script de validação passaram. P35 continua suspensa. |
| P28.01 | Auditoria técnica e roadmap | Concluído | P28.00 | Inventário rastreável, roadmap, matriz e bloqueios | `COMPATIBILITY_AUDIT.md` e `COMPATIBILITY_ROADMAP.md` registram referência, lacunas, severidade, capacidades, soluções e aceites. Build Release sem avisos e 149/149 testes passaram; nenhum código de produto foi alterado nesta etapa. |
| P28.02 | Infraestrutura de testes diferenciais | Concluído (HF01) | P28.01 | Harness executável e referência real identificada | `ReferenceRunner` configurável executou dbt OSS 2.0.11 oficial (commit e ZIP SHA-256 em `REFERENCE_ENVIRONMENT.md`), capturou SQL/schema/linhas DuckDB e comparou cenário real; 4/4 testes do harness passaram com ambiente configurado. `../dbt-main` diverge da tag e permanece somente leitura. |
| P28.03 | Engenharia reversa do MiniJinja | Concluído | P28.02 | Mapa de arquivos/símbolos e casos verificáveis | `docs/rea/JINJA.md` registra MiniJinja 2.5.0, arquitetura, símbolos, suites e fronteira verificável entre o núcleo Jinja e extensões dbt; a cópia local divergente e a licença Apache-2.0 estão explícitas. |
| P28.04 | Arquitetura DataBuildra.Jinja | Concluído | P28.03 | Projetos acíclicos, contratos e smoke tests | Projetos `Jinja`, testes, compatibilidade e benchmark estão incluídos sem ciclos; contratos, ADR 0004, especificação e 4 smoke tests passaram. |
| P28.05 | Lexer e tokenização | Concluído | P28.04 | Tokens/whitespace positivos, negativos e diferenciais | `JinjaLexer` e 8 testes cobrem tokens/spans/trim/erros; dbt OSS 2.0.11 confirmou comentário/whitespace em fixture real configurável. |
| P28.06 | Parser e AST | Concluído | P28.05 | AST, precedência, profundidade e diagnósticos | AST tipada e parser Pratt cobrem precedência, chamadas, membro/índice, `if`/`elif`/`else`, `set`, `for`/`else`, localização, entradas inválidas e profundidade. O TDD corrigiu teste de igualdade estrutural de `ImmutableArray`; build Release 0/0 e 149+4+14+2 = 169 testes passaram. |
| P28.07 | Valores e tipos | Concluído | P28.06 | Semântica e incompatibilidades diferenciais | `JinjaValue` cobre undefined/none/bool/integral/float/text/list/map/objeto autorizado, truthiness, igualdade, comparação, concatenação/soma e erro de tipo. dbt OSS 2.0.11 confirmou `1 + 2` e booleano renderizado `True`; build 0/0 e 149+4+18+3=174 testes passaram. |
| P28.08 | Compilador de bytecode | Concluído | P28.07 | Integridade, pilha, saltos e determinismo | IR próprio com constantes, opcodes, source map, if/saltos remendados e verificador de alvo/pilha/junção; 3 testes cobrem determinismo, saltos e bytecode inválido. Build 0/0 e 149+4+21+3=177 testes passaram. |
| P28.09 | Máquina virtual | Concluído | P28.08 | Renderização, erros e cancelamento | VM executa pilha/nome/saída/saltos e operadores do bytecode, diagnósticos, CancellationToken e limite de instruções; 3 testes passam. Build 0/0 e 149+4+24+3=180 testes passaram. |
| P28.10 | Expressões e fluxo | Concluído | P28.09 | Resultados, escopos e loops equivalentes | `for/else`, restauração de escopo e short-circuit foram compilados/executados. A fixture dbt OSS `flow_semantics.sql` coincidiu com a VM; build 0/0 e 149+4+26+4=183 testes passaram. |
| P28.11 | Filtros, funções e testes | Concluído | P28.10 | Argumentos, tipos, encadeamento e erros | `JinjaBuiltins` usa registries imutáveis e extensíveis para filtros, funções e testes. O parser→bytecode→VM cobre encadeamento, argumentos e erros explícitos; os filtros prioritários, inclusive `map/select/reject`, têm testes. A fixture `filter_semantics.sql` confirmou `trim/lower/upper`, `range` e `join` contra dbt OSS 2.0.11. Build Release 0/0; 149+4+32+5 = 190 testes passaram, e a comparação configurada passou 5/5. |
| P28.12 | Macros Jinja | Concluído | P28.11 | Macros, escopo, argumentos e recursão | AST/opcodes/VM próprios cobrem declaração, posicionais/nomeados, defaults, escopo local, chamadas entre macros, recursão limitada e `call`/`caller`. Fixtures dbt OSS 2.0.11 confirmaram macros, escopo, recursão e argumento desconhecido; a divergência observada foi corrigida. Build 0/0; 149+4+37+8 = 198 testes passaram, e a comparação configurada passou 8/8. |
| P28.13 | Templates múltiplos e imports | Concluído | P28.12 | Composição, ciclos, resolução e isolamento | Loader allowlisted, include, herança por blocks, import/from-import e imports aninhados são executados pela VM. Resoluções internas de importação recebem aliases privados por módulo, evitando vazamento quando módulos distintos reutilizam o mesmo namespace. Traversal, nomes absolutos, ciclos diretos/mistos e profundidade são rejeitados. Os 65 testes Jinja e a suite integral configurada passaram; a CLI dbt OSS não expõe templates de projeto para uma comparação diferencial de import, limitação registrada sem alegar paridade. |
| P28.14 | Segurança e robustez Jinja | Concluído | P28.13 | Sandbox, limites, negativos e fuzzing | Valores somente permitem primitivos/coleções imutáveis ou `IJinjaObject` explicitamente autorizado; reflection e I/O não são capacidades do registro padrão. Orçamentos de instrução/prazo são globais à árvore de execução, loaders recebem cancelamento, materialização de coleção é limitada a 100.000 itens e 256 entradas adversariais são exercitadas. Build 0/0 e 149+4+73+8=234 testes configurados passaram. |
| P28.15 | Compatibilidade e performance Jinja | Concluído | P28.14 | Matriz diferencial e benchmarks reais | Harness configurável executou 14 comparações reais com MiniJinja CLI upstream 2.5.0, cobrindo saída, valor, escopo, macro, filtro e falha estrita. A matriz registra a divergência de apresentação booleana entre upstream e dbt. BenchmarkDotNet 0.14.0 mediu parse, compilação e renderização fria/quente com artefatos reproduzíveis. Build 0/0 e 149+4+73+14=240 testes configurados passaram. |
| P28.16 | Camada DataBuildra.Jinja.Dbt | Concluído | P28.15 | Contextos, dependências, fases e secrets | `DataBuildra.Jinja.Dbt` é consumidor separado do núcleo e fornece contextos parse/compile/execute, `ref`, `source`, `this`, `target.name/type`, `execute`, `var`, `env_var`, dependências e renderização injetável de relações. Environment usa allowlist explícita. Build 0/0 e 149+4+73+14+3=243 testes configurados passaram. |
| P28.17 | Configuração inline e precedência | Concluído | P28.16 | Precedência, conflitos e materialização efetiva | `config()` recebe argumentos nomeados, e `DbtJinjaConfigResolver` resolve camadas para materialized, schema, alias, unique_key, incremental_strategy, tags, enabled, hooks e on_schema_change. Conflitos e chaves inválidas falham explicitamente; a configuração efetiva transforma o `Model` usado pelo compilador. Build 0/0 e 149+4+74+14+7=248 testes configurados passaram. |
| P28.18 | Importação de projetos dbt | Concluído | P28.17 | Fixtures preservadas e diagnósticos explícitos | Importador declarativo somente leitura cobre projeto/perfil/target, paths, vars escalares, tags, hierarquia de configs, propriedades, sources, modelos e testes. A fixture temporária cobre seeds/macros/snapshots e verifica SHA-256 sem modificação; estruturas não suportadas falham explicitamente. Build 0/0 e 151+4+74+14+7=250 testes configurados passaram. |
| P28.19 | Macros e packages | Concluído | P28.18 | Dispatch, retorno, conflitos e isolamento | Registro allowlisted de macro SQL por projeto/package, namespaces, precedência por adapter e `adapter.dispatch()` chamável. `return()` é tipado; logs/exceções são explícitos. Build 0/0 e 151+4+74+14+12=255 testes configurados passaram. |
| P28.20 | Substituição do compilador limitado | Concluído | P28.19 | E2E, CTEs, SQL válido/inválido e regressões | `ModelCompiler` agora usa DataBuildra.Jinja.Dbt; CLI declara runtime dependencies. CTE, comentários, literais com semicolon e múltiplas instruções foram cobertos. Build 0/0 e 153+4+74+14+12=257 testes configurados passaram. |
| P28.21 | Incremental em runtime | Concluído | P28.20 | Cargas, atualização, full-refresh e offline | `CompileRuntimeAsync` usa uma sessão `IDataBuildraAdapter`; fixture DuckDB física cobre ausência, tabela, view, full-refresh, `run_query`, `statement` e compilação offline. A antecipação não conclui P28.22/P28.23. Build 0/0 e 155+4+75+14+15=263 testes configurados passaram. |
| P28.22 | Arquitetura de adapters | Concluído | P28.21 | Registry, profile, quoting e regressão SQL Server | Registry/factories imutáveis em abstrações, composição do CLI e profiles para SQL Server/PostgreSQL/DuckDB; smoke CLI DuckDB e regressão SQL Server passaram. Build 0/0 e 159+4+75+14+15=267 testes configurados passaram. |
| P28.23 | PostgreSQL e DuckDB operacionais | Concluído | P28.22 | Operações físicas descartáveis por adapter | Sessões ADO.NET, catálogo, transações e views foram validados fisicamente em PostgreSQL 17 descartável e arquivo DuckDB; tabela/incremental seguro permanece P28.24. Build 0/0 e 161+4+75+14+15=269 testes configurados passaram. |
| P28.24 | Materializações e incrementais | Concluído | P28.23 | Estratégias físicas/diferenciais sem perdas | Staging/promoção transacional, colunas explícitas, append/upsert/delete+insert, schema estrito e chaves foram validados em DuckDB/PostgreSQL; diferencial dbt OSS DuckDB passou. |
| P28.25 | DAG, seletores e paralelismo | Concluído | P28.24 | Seleção parcial, runtime e determinismo | Seleção CLI/planner, fechamento transitive de pais, paralelismo, skip, fail-fast, timeout e cancelamento validados. |
| P28.26 | Seeds, snapshots e freshness | Em andamento | P28.25 | Tipos, histórico, timestamps e SLAs físicos | Iniciada após aceite P28.25; auditoria pendente. |
| P28.27 | Hooks, testes e build | Pendente | P28.26 | Fluxo build, hooks, falhas e transações | Não iniciada. |
| P28.28 | Artefatos, state e defer | Em andamento | P28.27 | Round-trip, schemas, state e defer | Auditoria iniciada após aceite P28.27. |
| P28.29 | Auditoria diferencial completa | Pendente | P28.28 | Cenários executados/equivalentes por adapter | Não iniciada. |
| P28.30 | Release de compatibilidade e benchmarks | Pendente | P28.29 | Auditoria e proposta 0.2.0 comprovada | Não iniciada. |
| P28 | Compatibilidade dbt | Em andamento | P01, P02, P03, P07, P09, P26, P27 | Resultados comparados, lacunas explícitas | Auditoria REA v2 realizada; bloqueiam o aceite: commit/runtime v2, fonte/runtime v1 e fixtures diferenciais executáveis. Matriz permanece `not-tested`. |
| P29 | API e metadados | Concluído | P03, P16, P24 | Testes HTTP, migrations e redaction | Aceite atendido: host API v1/OpenAPI, migrations PostgreSQL, repositório Dapper/Npgsql parametrizado, CRUD, run idempotente/SSE e testes HTTP/migration/redaction. As migrations 001–003 e o CRUD/read-model foram validados em PostgreSQL 17 descartável durante P33. |
| P30 | Worker persistente | Concluído | P03, P15, P24, P29 | Testes de crash, disputa e recuperação | Aceite atendido por 5 testes: disputa exclusiva, crash/lease expirado recuperável, idempotência, heartbeat e cancelamento; migration e implementação PostgreSQL Dapper presentes. I/O PostgreSQL real permanece sem infraestrutura descartável. |
| P31 | Scheduler | Concluído | P03, P30 | Agenda previsível e testes de relógio | Aceite atendido: cron/timezone, misfire, no-overlap, histórico/retry e 2 testes com TimeProvider; suíte total 115/115. |
| P32 | Segurança e RBAC | Concluído | P03, P07, P29, P30 | Acesso indevido bloqueado e auditado | RBAC/auditoria, testes 401/403, JWT/OIDC configurável e Keycloak descartável com metadata/token validados. |
| P33 | Angular | Concluído | P03, P25, P29, P30, P31, P32 | Fluxo real sem mocks em E2E integrado | Aceite atendido: browser → Keycloak PKCE → Angular → proxy → API Bearer comprovado; projeto criado/listado e painel real carregado. Migrations 001–003 e recursos do dashboard foram validados em PostgreSQL 17 descartável. Build sem avisos, 120/120 testes .NET, build Angular e 1/1 teste Angular passaram. Renewal, vínculo insight–run/revisão e daemon da agenda permanecem limitações explícitas. |
| P34 | Lineage por coluna | Concluído | P03, P09, P22, P25, P26, P27 | Casos ambíguos não inventam relações | Aceite atendido: lexer/AST e resolução de aliases, CTEs, joins e estrela nos três dialetos; `Exact`/`Derived`/`Unknown`; ambiguidades sem origem; schema/artefato integrado; 14/14 testes P34, 134/134 totais e smoke CLI aprovados. |
| P35 | Recursos avançados | Concluído | P03, P06, P09, P22, P32 | Contratos e testes por recurso; isolamento validado | Build Release sem avisos/erros; regressão configurada 333/333 aprovada; declarações YAML, procedure SQL Server física e extensões isoladas documentadas. P36–P40 seguem suspensos. |
| P36 | Observabilidade e performance | Concluído | P03, P15, P29, P30 | Métricas reais e ambiente descrito | OTel opt-in, healthchecks, quota, baseline BenchmarkDotNet e carga controlada validados; P37–P40 continuam suspensos. |
| P37 | Docker e pipelines | Concluído | P03, P05, P26, P27, P29, P30, P33, P36 | Builds e smoke tests verificados | Dockerfile non-root, Compose, CI, SBOM CycloneDX Syft, build da imagem e Trivy 0.77.0 validados; 45 findings (40 medium, 5 low, 0 high/critical) registrados para remediação. P38–P40 seguem suspensos. |
| P38 | Distribuição | Concluído | P03, P17, P26, P27, P37 | Instalação em ambiente limpo ou bloqueio explícito | `dotnet pack`/instalação local, publishes self-contained `win-x64`/`linux-x64`, smoke do Windows e SHA-256 validados; publicação externa não realizada. Suíte completa: 211 aprovados e 8 falhas condicionais por dbt OSS/PostgreSQL ausentes. P39–P40 permanecem suspensos. |
| P39 | Documentação final | Concluído | P03, P17, P25, P26, P27, P29, P33, P38 | Comandos documentados correspondem ao código | README e guias finais concluídos; build Release, DocumentationTests e git diff --check aprovados. P40 é a única etapa ativa. |
| P40 | Auditoria de release | Concluído | P01–P39 | Sem alegar conclusão sem evidência; publicação exige aprovação | Auditoria registrada em `docs/RELEASE_AUDIT.md`; decisão explícita NO-GO para publicação pública por ausência de ambientes diferenciais, assinatura/rollback e autorização de publicação. |

## Evidência de aceite P28.11

- Implementação: `src/DataBuildra.Jinja/JinjaBuiltins.cs`, `tests/DataBuildra.Jinja.Tests/JinjaBuiltinTests.cs`, `tests/DataBuildra.Jinja.CompatibilityTests/JinjaContractCompatibilityTests.cs` e a fixture externa descartável `reference-environments/fixtures/dbt_v2_0_11_minimal/models/filter_semantics.sql`.
- `dotnet test tests/DataBuildra.Jinja.Tests/DataBuildra.Jinja.Tests.csproj --configuration Release --no-restore`: aprovado, 32/32.
- Com `DATABUILDRA_DBT_REFERENCE_EXECUTABLE`, `DATABUILDRA_DBT_REFERENCE_FIXTURE` e `DATABUILDRA_DBT_REFERENCE_TARGET=dev`: `dotnet test tests/DataBuildra.Jinja.CompatibilityTests/DataBuildra.Jinja.CompatibilityTests.csproj --configuration Release --no-restore`: aprovado, 5/5, incluindo comparação real com dbt OSS 2.0.11.
- `dotnet build DataBuildra.slnx --configuration Release --warnaserror --no-restore`: aprovado, 0 avisos e 0 erros.
- `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore`: aprovado, 149 + 4 + 32 + 5 = 190 testes.
- `git diff --check`: aprovado; nenhum erro de whitespace. P35–P40 não foram iniciados.

## Evidência de aceite P28.12

- Implementação: `JinjaParser.cs`, `JinjaBytecode.cs`, `JinjaVirtualMachine.cs`, `JinjaMacroTests.cs`, `JinjaContractCompatibilityTests.cs` e fixtures externas descartáveis `macro_semantics.sql`, `macro_scope.sql`, `macro_recursion.sql` e `macro_invalid.sql`.
- REA somente leitura: `minijinja/src/compiler/{ast,parser,codegen,instructions}.rs` e `vm/context.rs`; contratos e limites documentados em `docs/rea/JINJA.md` e `docs/specs/jinja-engine.md`.
- `dotnet test tests/DataBuildra.Jinja.Tests/DataBuildra.Jinja.Tests.csproj --configuration Release --no-restore`: aprovado, 37/37.
- Com referência configurada: `dotnet test tests/DataBuildra.Jinja.CompatibilityTests/DataBuildra.Jinja.CompatibilityTests.csproj --configuration Release --no-restore`: aprovado, 8/8.
- `dotnet build DataBuildra.slnx --configuration Release --warnaserror --no-restore`: aprovado, 0 avisos e 0 erros.
- `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore`: aprovado, 149 + 4 + 37 + 8 = 198 testes. P35–P40 não foram iniciados.

## Próximo prompt

### Evidência de aceite P28.13

- Implementação: `src/DataBuildra.Jinja/JinjaTemplateLoader.cs`, `JinjaParser.cs`, `JinjaBytecode.cs` e `JinjaVirtualMachine.cs`; testes em `tests/DataBuildra.Jinja.Tests/JinjaTemplateLoaderTests.cs`.
- Imports aninhados executam a inicialização de módulos em ordem, carregam dependências sob o mesmo detector de ciclo e mantêm tabela de resolução por módulo. Isso permite que duas bibliotecas usem o mesmo alias interno sem cruzar macros. Inclusões, herança, importação direta/por namespace, traversal, identidade de loader, ciclos e profundidade têm cobertura nativa.
- `dotnet test tests/DataBuildra.Jinja.Tests/DataBuildra.Jinja.Tests.csproj --configuration Release --no-restore`: aprovado, 65/65.
- `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror`: aprovado, 0 avisos e 0 erros.
- Com `DATABUILDRA_DBT_REFERENCE_EXECUTABLE`, `DATABUILDRA_DBT_REFERENCE_FIXTURE` e `DATABUILDRA_DBT_REFERENCE_TARGET=dev`: `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore`: aprovado, 149 + 4 + 65 + 8 = 226 testes. A sonda real `dbt compile` de 13/12/2026 rejeitou `import 'macros/p28_13_presentation.sql'` e `import 'models/p28_13_presentation.sql'` como templates inexistentes; a fixture experimental foi removida. Portanto não há alegação de equivalência diferencial para composição de templates nesta CLI. P35–P40 não foram iniciados.

### Próximo prompt

### Evidência de aceite P28.14

- Implementação: `JinjaContracts.cs`, `JinjaValue.cs` e `JinjaVirtualMachine.cs`; testes em `JinjaValueTests.cs` e `JinjaVirtualMachineTests.cs`.
- A VM compartilha orçamento de instruções e prazo por toda a execução lógica, inclusive macros, imports e includes. `JINJA4002`, `JINJA4003` e `JINJA4005` são preservados através de frames. `RenderAsync` vincula o `CancellationToken` do chamador a um timeout de 30 segundos por padrão e o encaminha ao loader.
- O motor não expõe reflection CLR, filesystem, rede, ambiente ou comandos no registry padrão. Valores externos requerem `IJinjaObject` e suas propriedades retornam somente `JinjaValue`; extensões registradas pelo próprio host são deliberadamente uma fronteira confiável, não um sandbox para código de terceiros. A materialização aceita no máximo 100.000 itens, o que evita consumir sequências ilimitadas. Não há garantia de isolamento de processo ou de memória contra extensões confiadas que executem código arbitrário.
- `dotnet test tests/DataBuildra.Jinja.Tests/DataBuildra.Jinja.Tests.csproj --configuration Release --no-restore`: aprovado, 73/73, incluindo orçamento recursivo, timeout de loader, 256 entradas adversariais, I/O/processo/rede/ambiente default e exaustão de coleção.
- Com a referência configurada: `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/0 erros e `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore` passou 149 + 4 + 73 + 8 = 234 testes. P35–P40 não foram iniciados.

### Próximo prompt

### Evidência de aceite P28.15

- O `minijinja-cli` upstream 2.5.0 foi compilado fora do produto em `reference-environments/minijinja-cli-2.5.0`; SHA-256 `8B09388B88537909D9D1AD903FCD020D4A4E06A9C5E254D128DE6ACFFE6199EA`. A cópia do dbt fixada no commit `32b858a762d6d41c4b254f837fc926587a14c8a2` também declara MiniJinja 2.5.0, mas seu CLI não pertence ao workspace Cargo; ela não foi modificada.
- `MiniJinjaDifferentialTests` executou 14/14 com `DATABUILDRA_MINIJINJA_REFERENCE_EXECUTABLE`: saída, whitespace simples, valor inteiro, escopo de loop, macro/default, filtros e erro strict. A matriz e a diferença de booleanos entre referências constam em `docs/JINJA_COMPATIBILITY.md`.
- BenchmarkDotNet 0.14.0 executou Parse 1.957 µs/7.39 KB, Compile 486.2 ns/2.00 KB, Render frio 9.244 µs/27.84 KB e bytecode reutilizado 6.250 µs/18.48 KB, no ambiente e comando registrados em `docs/JINJA_COMPATIBILITY.md`; os artefatos estão em `BenchmarkDotNet.Artifacts/results/`.
- Com dbt e MiniJinja configurados: build Release `--warnaserror --no-restore` aprovado (0/0), suite completa aprovada 149 + 4 + 73 + 14 = 240 e `git diff --check` aprovado. P35–P40 não foram iniciados.

### Próximo prompt

### Evidência de aceite P28.16

- Projetos incluídos na solução: `src/DataBuildra.Jinja.Dbt` e `tests/DataBuildra.Jinja.Dbt.Tests`. A camada referencia somente `DataBuildra.Jinja` e `DataBuildra.Core`; o projeto Jinja genérico continua sem referência a dbt, SQL ou adapters.
- `DbtJinjaContext` é imutável para modelos, sources, vars e allowlist de environment. `DbtJinjaRenderer` fornece `ref`, `source`, `this`, `target.name`, `target.type`, `execute`, `var` e `env_var`; captura dependências e recebe a renderização de relações por função injetada. Membros são resolvidos somente em mapas/`IJinjaObject`, sem reflection CLR.
- Os testes cobrem dependências, parsing/compile/execute, relação renderizada, variáveis/default, contexto de target e bloqueio de segredo não permitido. `dotnet test tests/DataBuildra.Jinja.Dbt.Tests/DataBuildra.Jinja.Dbt.Tests.csproj --configuration Release --no-restore` passou 3/3.
- Com referências configuradas: `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou 0/0; `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore` passou 149 + 4 + 73 + 14 + 3 = 243; `git diff --check` passou. P35–P40 não foram iniciados.

### Próximo prompt

### Evidência de aceite P28.17

- O parser produz `JinjaExpressionStatementNode` para `{% config(...) %}` e preserva argumentos nomeados até `JinjaBuiltins.WithNamedFunction`; statements não emitem SQL.
- `DbtJinjaConfigLayer`/`DbtJinjaConfigResolver` centralizam precedência baixa→alta, união de tags e validação para materialization, schema, alias, unique key, estratégia incremental, enabled, hooks e on-schema-change. Combinações incrementais incoerentes e chaves de config desconhecidas falham.
- `DbtJinjaResolvedConfig.Apply` atualiza relação, materialização e configuração incremental do `Model`; o teste passa esse modelo ao `ModelCompiler`, comprovando aplicação efetiva em vez de mero metadado.
- `dotnet test tests/DataBuildra.Jinja.Dbt.Tests/DataBuildra.Jinja.Dbt.Tests.csproj --configuration Release --no-restore` passou 7/7; build Release 0/0 e suite configurada completa passou 149 + 4 + 74 + 14 + 7 = 248. P35–P40 não foram iniciados.

### Próximo prompt

### Evidência de aceite P28.18

- `DbtProjectImporter` lê `dbt_project.yml`, `profiles.yml` e propriedades `*.yml` como dados imutáveis e nunca escreve no projeto. O perfil expõe somente target, adapter, schema e database; path/host/usuário/senha não integram o contrato retornado.
- A cobertura inclui paths de models/seeds/macros/snapshots/tests, vars escalares, tags, hierarquia de configurações `+`, sources, tabelas, modelos e `tests`/`data_tests`. Entradas estruturadas ainda não suportadas em vars, argumentos de testes e configurações falham explicitamente com `BuildException`.
- `DbtProjectImporterTests` passou 2/2 e calcula SHA-256 de todos os arquivos de uma fixture dbt com modelos, schema, sources, seeds, macros e snapshots antes/depois da leitura. A fixture oficial em `../reference-environments` continuou inalterada e foi somente auditada, pois não possui propriedades/seeds/snapshots.
- `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/0 erros. Com referências dbt OSS e MiniJinja configuradas, `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore` passou 151 + 4 + 74 + 14 + 7 = 250 testes. P35–P40 não foram iniciados.

### Próximo prompt

### Evidência de aceite P28.19

- `DbtMacroRegistry` mantém templates por projeto/package e adapter, rejeita conflitos e expõe somente loader em memória allowlisted. `adapter.dispatch()` devolve macro chamável selecionada por package explícito ou projeto; adapter específico prevalece sobre genérico.
- O VM recebeu valor chamável explícito e `CallValue`, sem reflection. `return(value)` encerra somente o frame atual e preserva o valor tipado; `log`, warn e erro explícito não se tornam SQL.
- `DbtJinjaRendererTests` passou 12/12, cobrindo namespaces, isolamento, dispatch, precedência, conflitos, retorno, logs e exceptions. A referência dbt configurada não tem fixture de packages; não há alegação diferencial para dispatch.
- Build Release com `--warnaserror --no-restore` passou 0/0. P35–P40 não foram iniciados.

### Próximo prompt

### Evidência de aceite P28.20

- `ModelCompiler` usa `DbtJinjaRenderer`; dependências ref, configuração inline e renderização passam pelo novo VM. Configuração ausente não altera materialização existente.
- O normalizador aceita `WITH`, remove comentário inicial e somente terminador final; rejeita terminadores fora de strings. Testes cobrem CTE/ephemeral, ciclo, comentário, literal com `;`, múltiplas instruções e CLI externa.
- Build Release passou 0/0 e a suite configurada passou 153 + 4 + 74 + 14 + 12 = 257. P35–P40 não foram iniciados.

### Próximo prompt

### Evidência de aceite P28.21

- `CompileRuntimeAsync` abre uma sessão pelo contrato existente, resolve configuração inline sem I/O, consulta catálogo antes de renderizar e entrega `is_incremental()` verdadeiro somente para tabela incremental existente sem full-refresh. View, ausência e offline ficam falsos; o offline SQL Server preserva o literal `0` das regressões existentes.
- `DuckDbAdapter` passou a abrir conexão file-backed, executar/query parametrizada, consultar `information_schema` e expor transação pelo contrato. `IncrementalRuntimeTests` usa banco descartável e comprova primeira carga, segunda carga, view, full-refresh, um `run_query`, um `{% statement %}` e o dado físico `audit.value = 7`. Não há mock como evidência.
- A antecipação autorizada de P28.22/P28.23 limita-se à sessão DuckDB e ao consumo de `IDataBuildraAdapter` pelo compilador. Registry/DI, seleção por profile, CLI multi-adapter, PostgreSQL e materializações gerais permanecem pendentes e não foram declarados concluídos. A especificação é [incremental-runtime.md](specs/incremental-runtime.md).
- `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror`: aprovado, 0 avisos/0 erros. Com referências dbt OSS/MiniJinja configuradas, `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore --warnaserror`: aprovado, 155 + 4 + 75 + 14 + 15 = 263. `git diff --check`: aprovado. P35–P40 não foram iniciados.

### Próximo prompt

**P28.24 está concluído; P28.25 está em andamento.** P28 continua em andamento; P35–P40 permanecem suspensos.

### Progresso P28.22 — composição de adapters

- REA confirmou o acoplamento em `ProjectLoader.LoadProfile` e no `Program.cs` do CLI. A especificação [adapter-registry.md](specs/adapter-registry.md) define a separação entre registry/factory e a operacionalização posterior de P28.23.
- Foram criados `IAdapterFactory`, `AdapterFactoryOptions` e `AdapterRegistry` no módulo de abstrações; factories concretas pertencem a SQL Server, PostgreSQL e DuckDB. O CLI agora constrói o registry e solicita o provider pelo profile, sem instanciar `SqlServerAdapter` diretamente. `debug` abre a sessão contratual; execução não operacional falha de modo explícito.
- `ProjectLoader` aceita os três nomes de adapter e conserva a regra TLS/local-development exclusiva de SQL Server. `AdapterRegistryTests`, `LoaderTests` e `CliTests` passaram 13/13; `git diff --check` passou. Ainda falta concluir o roteamento de dialeto/materialização e a validação de regressão completa antes do aceite P28.22.

### Evidência de aceite P28.22

- `IAdapterFactory`, `AdapterFactoryOptions` e `AdapterRegistry` ficam em `DataBuildra.Adapters.Abstractions`; SQL Server, PostgreSQL e DuckDB fornecem factories próprias. O registry rejeita duplicidade e nomes desconhecidos, e não carrega connection string fora do host.
- O loader removeu a restrição fixa a SQL Server, conserva timeout e a política `trust_cert` exclusiva de SQL Server local. O CLI compõe o registry, obtém provider pelo profile e abre `IDataBuildraAdapter` para `debug`; não instancia `SqlServerAdapter` diretamente. O provider não operacional falha explicitamente antes de executar o Engine.
- O smoke CLI cria projeto, seleciona DuckDB por `profiles.yml`, abre um banco descartável e devolve `adapter=duckdb`. A primeira execução revelou `DuckDB.NET.Data` ausente do output do CLI; o host passou a declarar a dependência direta e o `dotnet restore DataBuildra.slnx` recompôs o `.deps.json` e assets, corrigindo a causa raiz sem ocultar o erro.
- `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror`: aprovado, 0 avisos/0 erros. Com referências dbt OSS/MiniJinja configuradas, `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore --warnaserror`: aprovado, 159 + 4 + 75 + 14 + 15 = 267. `git diff --check`: aprovado. P35–P40 não foram iniciados.

### Evidência de aceite P28.23

- PostgreSQL implementa catálogo real por `information_schema`, comandos/query parametrizados e transação ligada aos comandos da sessão; DuckDB recebeu a mesma associação transacional. Ambos expõem `CheckConnectionAsync` e materializam somente views de forma segura nesta etapa. Solicitar table/incremental falha explicitamente em vez de fazer `DROP` inseguro.
- `PostgreSqlTests.PhysicalSessionCatalogTransactionAndViewMaterializationAsync` usou `postgres:17-alpine` descartável em `127.0.0.1:55432`: criou schema/tabela, leu catálogo/tipos, verificou rollback, commit, view e limpeza por schema. `DuckDbTests.PhysicalSessionCatalogTransactionAndViewMaterializationAsync` comprovou os mesmos estados em arquivo temporário. O container `databuildra-p2823-postgres` foi removido ao término.
- Smoke: `databuildra run --project-dir <fixture> --apply` selecionou DuckDB pelo profile e retornou `Success example`; o banco temporário foi removido. A suite PostgreSQL exige a variável de ambiente `DATABUILDRA_POSTGRES_TEST_CONNECTION` apontando exclusivamente para banco descartável; ela falha se ausente, não usa mock/skip.
- `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror`: aprovado, 0 avisos/0 erros. Com PostgreSQL descartável e referências dbt OSS/MiniJinja configuradas, `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore --warnaserror`: aprovado, 161 + 4 + 75 + 14 + 15 = 269. `git diff --check`: aprovado. P35–P40 não foram iniciados.

### Progresso P28.24 — REA e especificação

- A auditoria encontrou `SELECT *` nas mutações SQL Server e view-only em PostgreSQL/DuckDB. `TransactionalMaterialization` passou a executar staging, catálogo, promoção e rollback reais nos dois últimos; o plano SQL Server consulta `sys.columns` e forma DML com colunas explícitas, mas não é declarado fisicamente validado sem banco descartável autorizado.
- DuckDB físico validou primeira carga, upsert, rejeição/rollback para duplicidade, nulo, chave composta e schema incompatível, e full-refresh. PostgreSQL 17 descartável validou a sequência de primeira carga, upsert, duplicidade/rollback e full-refresh. Nenhum caso usa mock.
- `ConfiguredDbtReferenceMatchesNativeDuckDbIncrementalDataAsync` criou projeto dbt OSS 2.0.11 temporário, executou duas vezes incremental `delete+insert` em DuckDB e comparou schema/multiset final com duas cargas reais do adapter. Passou configurado.
- Testes específicos aprovados: `DuckDbTests` 3/3, `PostgreSqlTests` 3/3, `IncrementalTests` 5/5 e compatibilidade incremental 1/1. A validação completa registrada abaixo é o portão final desta etapa.
- Portão final: `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/0 erros. Com PostgreSQL 17 descartável, dbt OSS 2.0.11 e MiniJinja configurados, `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore --warnaserror` passou 163 + 5 + 75 + 14 + 15 = 272 testes. `git diff --check` passou. O container `databuildra-p2824-postgres` foi removido. P28.24 está concluído; P28.25 é a única etapa ativa. P35–P40 não foram iniciados.

### Progresso P28.25 — REA e especificação

- `DependencyGraph` já entrega índices determinísticos e ciclo legível; `ExecutionEngine` já limita paralelismo, trata dependências bloqueadas, fail-fast, timeout e cancelamento. A seleção de recursos ainda não é um contrato central no Graph, nem separa formalmente relações externas em execução parcial.
- A especificação inicial está em [dag-selection-execution.md](specs/dag-selection-execution.md). P28.25 continua em andamento: ainda faltam TDD, implementação dos seletores e validação do aceite. P35–P40 permanecem suspensos.
- O CLI passou a reconhecer `path:<caminho>` e interseção por vírgula na seleção, preservando expansão `+` e exclusão existentes. `CliTests` 3/3 validou o fluxo externo de `list --select path:models/staging/example.sql`; ainda faltam tags, FQN, integração com o resolvedor tipado e o portão integral da etapa.
- O contrato `Model` agora transporta tags resolvidas e o CLI reconhece `tag:`/`fqn:` no resolvedor. A investigação corrigiu o diagnóstico anterior: `{{ config(...) }}` rende `None`; o statement correto é `{% config(...) %}`. A fixture externa passou a validar `path:`, `tag:` e `fqn:` com `CliTests` 3/3. Ainda faltam consolidar todos os seletores e a política de dependência externa antes do aceite P28.25.
- A seleção parcial fecha ancestrais transitivamente e recusa dependência excluída antes da execução. `CliTests`, `PlannerTests` e `ExecutionRuntimeTests` passaram 14/14; o portão completo passou 163 + 5 + 75 + 14 + 15 = 272, com build Release 0/0. P28.25 está concluído; P28.26 é a única etapa ativa. P35–P40 não foram iniciados.

### Progresso P28.26 — REA e especificação

- A auditoria separou lógica existente de fluxo operacional: `SeedCsv` e `SnapshotEngine` têm cobertura nativa, mas seed no CLI é SQL Server/schema fixo, snapshot não é executado pelo fluxo principal e freshness não tem comando físico multi-adapter. A especificação [seeds-snapshots-freshness.md](specs/seeds-snapshots-freshness.md) registra o contrato e os testes físicos necessários. P28.26 permanece em andamento; P35–P40 seguem suspensos.
- `DuckDbAdapter.ReplaceSeedAsync` agora cria schema/tabela, infere `BIGINT`/`DOUBLE`/`BOOLEAN`/`TIMESTAMPTZ`/`VARCHAR`, valida schema pré-existente e substitui linhas em transação. O CLI usa o schema do profile e executa seed em DuckDB ou SQL Server, sem schema fixo. A fixture DuckDB descartável comprovou inferência e reexecução sem duplicação; build 0/0 e testes direcionados 14/14 passaram. Snapshot e freshness físicos continuam pendentes nesta etapa.
- `DuckDbAdapter.GetFreshnessAsync` consulta `MAX(loaded_at)` em relação quoted, retorna UTC ou falha para tipo não suportado. A fixture física DuckDB comprovou o timestamp `TIMESTAMPTZ`; `DuckDbTests` passou 5/5. Snapshot SCD2 físico/operacional continua a pendência de aceite P28.26.
- `DuckDbAdapter.ApplySnapshotAsync` executa SCD2 em transação para chave/checksum, fecha versão ativa alterada, insere nova versão e aplica `Ignore`/`Invalidate`/`Tombstone`. A fixture física DuckDB comprovou primeira carga, repetição idempotente, mudança e tombstone; `DuckDbTests` passou 6/6 após corrigir um warning xUnit tratado como erro. Persistem pendentes os comandos CLI e a cobertura física equivalente PostgreSQL.
- `PostgreSqlAdapter.GetFreshnessAsync` foi implementado sobre a sessão parametrizada existente e validado em PostgreSQL 17 descartável com `timestamptz` UTC; `PostgreSqlTests` passou 4/4. O container `databuildra-p2826-postgres` será removido ao término. Seed/snapshot PostgreSQL e comandos CLI continuam pendentes para o aceite.
- `PostgreSqlAdapter.ReplaceSeedAsync` passou a criar schema/tabela, inferir `bigint`/`double precision`/`boolean`/`timestamptz`/`text`, validar as colunas existentes e substituir dados em uma transação. O CLI roteia seed para PostgreSQL, DuckDB e SQL Server pelo schema explícito do profile; o cast tipado foi necessário porque CSV chega como texto. A fixture PostgreSQL descartável comprovou tipos e reexecução sem duplicação.
- `PostgreSqlAdapter.ApplySnapshotAsync` agora executa o mesmo contrato físico SCD2 de check do DuckDB: primeira carga, repetição idempotente, mudança, fechamento temporal e tombstone são transacionais. `freshness` tornou-se comando CLI para as fontes configuradas, com status de SLA avaliado em UTC; o smoke CLI DuckDB usa uma fonte física e não mockada. Build Release `--warnaserror` passou 0/0; a bateria dirigida passou 16/16; com PostgreSQL 17 descartável, dbt OSS e MiniJinja configurados, a suite completa passou 170 + 5 + 75 + 14 + 15 = 279. O container `databuildra-p2826-postgres` foi removido.
- P28.26 permanece **Em andamento**: snapshots ainda não são recursos declarados e executáveis pelo projeto/CLI (o mapa YAML legado é somente aceito pelo loader), e a estratégia física `timestamp` requer contrato distinto do atual check. Esses itens não foram marcados como atendidos. P35–P40 continuam suspensos.
- O loader agora transforma snapshots declarados em `SnapshotDefinition` imutável: exige `source_sql`, chave, estratégia `check`/`timestamp`, coluna de mudança e política de deleção, com relação de destino explícita ou default `snapshots.<nome>`. `SnapshotLoaderTests` passou 1/1 e build Release continua 0/0. O comando/execução física dessa definição ainda é a pendência ativa; não há conclusão antecipada.

### Evidência de aceite P28.26

- Seeds usam o schema selecionado no profile e transação; DuckDB e PostgreSQL inferem tipos CSV, validam o esquema pré-existente e substituem os dados sem duplicação. A CLI seleciona os adapters por registry, sem schema fixo.
- `SnapshotDefinition` exige fonte SQL, chave, estratégia, coluna e política. `snapshot --apply` cria o destino vazio, aplica SCD2 em transação e suporta `check`, `timestamp`, `Ignore`, `Invalidate` e `Tombstone` em DuckDB e PostgreSQL. Timestamp exige avanço estrito; entradas atrasadas não criam versão. A CLI externa DuckDB comprovou a execução declarada e a criação da segunda versão.
- Freshness usa `MAX(loaded_at)` quoted, normaliza UTC e avalia SLA pelo comando CLI. Há fixtures físicas DuckDB e PostgreSQL para timestamps UTC. Nenhum teste usa mock para evidência física.
- `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/0 erros. Com PostgreSQL 17 descartável, dbt OSS 2.0.11 e MiniJinja configurados, `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore --warnaserror` passou 173 + 5 + 75 + 14 + 15 = 282. O container `databuildra-p2826-postgres` foi removido. Não há alegação diferencial dbt para esses recursos, e SQL Server não tem validação física por falta de instância descartável autorizada.

**P28.26 está concluído; P28.27 está em andamento.** P28 continua em andamento; P35–P40 permanecem suspensos.

### Progresso P28.27 — REA e especificação

- A inspeção de `ExecutionEngine` confirmou a propagação correta de falha para descendentes e o tratamento distinto de severity `warn`/`error`, inclusive a exigência de opt-in para `store_failures`. Porém, a configuração Jinja já resolve `pre_hook`/`post_hook` sem que esses valores atravessem o modelo até o adapter; `on_run_start`/`on_run_end` não existem no contrato de projeto. DuckDB e PostgreSQL falham explicitamente em `CountFailuresAsync`; somente SQL Server possui SQL de qualidade operacional.
- A especificação [hooks-quality-build.md](specs/hooks-quality-build.md) fixa a ordem, transações, regras de falha e as evidências físicas necessárias. P28.27 permanece em andamento; a próxima implementação começa pelo contrato de hooks e pelos adaptadores físicos de qualidade. P35–P40 seguem suspensos.
- O contrato `Model` agora transporta `PreHooks`/`PostHooks` resolvidos por `DataBuildra.Jinja.Dbt`; o loader aceita `on_run_start` e `on_run_end` como listas SQL não vazias e o CLI as encaminha ao `ExecutionEngine`. O motor executa start uma vez antes do plano, pre antes da materialização, post somente após materialização e qualidade bem-sucedidas, e end uma vez depois de um plano normal. Cancelamento não força hook final. Hooks requerem `IHookExecutor`; SQL Server, DuckDB e PostgreSQL o implementam sem criar dependência de runtime externa.
- DuckDB e PostgreSQL passaram a contar `not_null`, `unique`, `accepted_values`, `relationships` e testes singulares com parâmetros para valores; ambos persistem a contagem autorizada em `databuildra_quality.failure_counts`. A execução física P28.27 usou arquivo DuckDB temporário e `postgres:17-alpine` descartável: comprovou contagem, persistência e hook SQL em cada adapter. `EngineTests`, `DuckDbTests` e `PostgreSqlTests` passaram 33/33; o container `databuildra-p2827-hooks` foi removido. `LoaderTests`/`EngineTests` passaram 27/27 e build Release `--warnaserror` passou 0 avisos/0 erros.
- `store_failures` agora substitui uma relação `databuildra_quality.<modelo>__<teste>` com as linhas reprovadas, inclusive em testes singulares; os valores de `accepted_values` seguem parametrizados. DuckDB e PostgreSQL físicos comprovaram a materialização da linha `bad` em bancos descartáveis; `QualityTests`, `EngineTests`, `DuckDbTests` e `PostgreSqlTests` passaram 38/38 com `postgres:17-alpine` temporário, removido ao final. A validação SQL Server é contratual porque não há instância descartável configurada.
- Ainda não há DAG unificado de recursos para `build`: seeds e snapshots continuam comandos separados e não participam de seleção nem bloqueio de dependências. Por isso P28.27 permanece **Em andamento** e não há alegação de aceite integral. P35–P40 permanecem suspensos.
- O smoke externo `CliTests.RunExecutesConfiguredGlobalHooksAgainstDuckDbAsync` criou projeto e banco DuckDB temporários, executou `run --apply` com `on_run_start` criando schemas/tabela e `on_run_end` gravando um evento, e verificou fisicamente a linha final. `CliTests` + `EngineTests` + `LoaderTests` passaram 34/34. A pendência de DAG unificado permanece inalterada.
- O comando `build` agora monta um DAG heterogêneo de ações `seed:`, `snapshot:`, `model:` e `test:`. Cada teste depende do respectivo modelo; modelos dependentes esperam o teste dos pais, portanto falha error bloqueia transitivamente seus descendentes. Seeds e snapshots declarados são recursos independentes e os seletores `seed:<nome>`/`snapshot:<nome>` executam apenas o recurso selecionado. O smoke DuckDB externo comprovou, no mesmo `build --apply`, seed, snapshot timestamp, view, teste e hooks; outro smoke comprovou seleção exclusiva de seed, e um terceiro comprovou que a falha de qualidade impede a criação do modelo descendente.

### Evidência de aceite P28.27

- Hooks globais e de modelo têm ordem e falha explícitas; DuckDB e PostgreSQL executaram hook SQL real. `post_hook` não é disparado após falha de qualidade. SQL Server implementa o mesmo contrato, mas sua validação física permanece indisponível por ausência de instância descartável.
- Testes `not_null`, `unique`, `accepted_values`, `relationships` e singulares são tratados pelos três adapters; `accepted_values` segue parametrizado. `store_failures` exige opt-in e materializa as linhas inválidas em relação de qualidade, validada fisicamente em DuckDB/PostgreSQL.
- `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror`: aprovado, 0 avisos/0 erros. Com PostgreSQL 17 descartável e referências dbt OSS/MiniJinja configuradas, `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore --warnaserror`: aprovado, 184 + 5 + 75 + 14 + 15 = 293 testes. O container `databuildra-p2827-final` foi removido e `git diff --check` passou.

**P28.27 está concluído; P28.28 está em andamento.** P28 continua em andamento; P35–P40 permanecem suspensos.

### Progresso P28.28 — importação restrita

- REA confirmou que os artefatos existentes são nativos v1 e que `StateSnapshot` mantém apenas hashes/nós, sem relações autorizadas para `defer`. A especificação [artifacts-state-defer.md](specs/artifacts-state-defer.md) registra os limites e critérios de P28.28.
- `DbtArtifactImport` aceita exclusivamente `metadata.dbt_schema_version = https://schemas.getdbt.com/dbt/manifest/v12.json`, exige `nodes` e extrai somente pares `unique_id`/`relation_name`; versão ou nó incompleto falha explicitamente. Não há declaração de exportação dbt nem aceitação permissiva de versões desconhecidas.
- `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/0 erros; `ArtifactTests` passou 6/6. P28.28 permanece **Em andamento**: integração segura de `state:modified` e `defer` ainda é pendente. P35–P40 permanecem suspensos.
- `StateSnapshot` agora pode persistir relações tipadas por `NodeId`; `StatePlanner.ResolveDeferred` aceita apenas uma relação presente nesse mapa e revalida schema/nome por `Identifier`, falhando para nó ausente. `StateTests` passou 3/3 e `git diff --check` passou. A resolução ainda não está conectada ao compilador/CLI, e `state:modified` ainda não é seletor CLI; P28.28 permanece em andamento.

### Evidência de aceite P28.28

- O leitor restrito `DbtArtifactImport` aceita somente manifest dbt v12, extrai relações explicitamente declaradas e rejeita schema, nó e duplicata incompatíveis. A exportação continua no schema nativo v1, validado por `ArtifactSchemas`, sem alegar que os arquivos nativos sejam artefatos dbt.
- `run` completo e bem-sucedido grava o snapshot `current` tipado em `target/state.db`. O processo CLI comprovou `state:modified` contra o snapshot versionado `baseline`, incluindo a seleção do dependente cujo fingerprint transitivo mudou. Também comprovou `--defer-state-version production`: somente a relação autorizada do snapshot foi resolvida durante a compilação; snapshots/relações ausentes falham explicitamente.
- Build Release com `--warnaserror` passou com 0 avisos/0 erros. `ArtifactTests`, `StateTests` e `CliTests` passaram 20/20. Com PostgreSQL 17 descartável e referências dbt OSS/MiniJinja configuradas, a suite integral passou 189 + 5 + 75 + 14 + 15 = 298 testes; o container `databuildra-p2828-final` foi removido. `git diff --check` passou. P35–P40 não foram iniciados.

**P28.28 está concluído; P28.29 é a única etapa ativa.** P28 continua em andamento; P35–P40 permanecem suspensos.

### Progresso P28.29 — inventário diferencial

- A especificação [differential-audit.md](specs/differential-audit.md) separa as duas evidências diferenciais realmente executadas (modelo mínimo e incremental DuckDB) das áreas ainda sem cenário publicado. A inspeção do `ReferenceRunner` confirmou que ele executa `parse`, `compile`, `run`, `build` e `test` contra o dbt OSS configurado e lê `manifest.json`; nenhum resultado é simulado quando a referência está indisponível.
- A suite integral executada para P28.28 incluiu os 5 testes de `DataBuildra.CompatibilityTests`, com referência configurada. Isso não satisfaz ainda o aceite amplo de P28.29: faltam fixtures diferenciais para DAG/configuração, seeds, snapshots, testes, recuperação de falha e multiplicidade/tipos adicionais; PostgreSQL e SQL Server não têm referência dbt configurada nesta auditoria. P28.29 permanece **Em andamento**; P35–P40 seguem suspensos.
- A fixture diferencial temporária `p2829_reference` passou com dbt OSS 2.0.11: `build` comprovou, pelo `manifest.json`, dois modelos, a aresta `child -> base` e `materialized=table`; a execução nativa DuckDB em arquivo separado comparou o schema e multiset de um agregado com duplicidade. O teste revelou e corrigiu quoting SQL Server no compilador offline DuckDB: o CLI agora passa o adapter escolhido ao compilador e a renderização de relações usa aspas duplas para DuckDB/PostgreSQL. Build Release 0/0 e `DataBuildra.CompatibilityTests` 6/6 passaram com a referência configurada. Seeds, snapshots, testes e recuperação de falhas permanecem pendências reais de P28.29.
- A fixture diferencial de seed executou a mesma CSV por `dbt seed` e `DuckDbAdapter.ReplaceSeedAsync`, em arquivos DuckDB separados, comparando schema e multiset. A divergência observada (`Int32` de dbt contra `Int64` nativo) foi corrigida: valores CSV que cabem em 32 bits passam a gerar `INTEGER`; valores maiores continuam `BIGINT`. Build Release 0/0 e o cenário passou 1/1. Snapshots, testes e recuperação de falha continuam pendentes; P28.29 permanece em andamento.
- A fixture de snapshot executou duas versões `check` da mesma chave por `dbt snapshot` e `DuckDbAdapter.ApplySnapshotAsync`, em arquivos DuckDB separados. Após normalizar as colunas internas de vigência para `id`, `checksum` e `active`, schema e multiset coincidiram; o cenário passou 1/1 e o build Release permaneceu 0/0. Testes e recuperação de falha ainda são pendências reais de P28.29.
- A fixture negativa criou `id = NULL`, comprovou a falha de `not_null` por `dbt build` e pelo contador de qualidade nativo, reparou ambos para `id = 1` e comprovou a recuperação. O cenário diferencial passou 1/1; build Release 0/0. A auditoria publicada cobre todos os cenários do escopo de referência disponível (dbt OSS 2.0.11 + DuckDB); PostgreSQL e SQL Server seguem explicitamente não executados porque não há adapter dbt/instância SQL Server de referência configurados e não foram contados como aprovados.

**P28.29 está concluído no escopo verificável DuckDB; P28.30 é a única etapa ativa.** P28 continua em andamento; P35–P40 permanecem suspensos.

### Evidência P28.30 — auditoria final

- A auditoria de arquitetura, segurança, regressão e compatibilidade está em [RELEASE_AUDIT_P28.md](RELEASE_AUDIT_P28.md). Ela preserva os limites da referência dbt OSS 2.0.11/DuckDB e não declara equivalência PostgreSQL/SQL Server.
- BenchmarkDotNet ShortRun foi reexecutado para Jinja: parse 1.909 us/7.39 KB, compile 502.7 ns/2.07 KB, render frio 9.653 us/28.05 KB e bytecode cacheado 6.166 us/18.63 KB, em .NET 10.0.12. Os artefatos foram gerados localmente em `BenchmarkDotNet.Artifacts/` e não foram adicionados ao controle de versão.
- O benchmark foi ampliado para compilação SQL, ordenação DAG, execução in-memory e composição inicial, todos com `MemoryDiagnoser`: 13.035 us/34.20 KB, 663.2 ns/3.05 KB, 1.696 us/6.50 KB e 10.98 ns/104 B, respectivamente. O bloqueio de cobertura de benchmark foi removido.
- Com PostgreSQL 17 descartável e referências dbt OSS/MiniJinja configuradas, o portão final passou: `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` (0 avisos/0 erros) e `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore --warnaserror` (302/302: 189 + 9 + 75 + 14 + 15). O container `databuildra-p2830-final` foi removido; `git diff --check` continua aprovado.
- A proposta técnica 0.2.0 foi aprovada **somente** para o escopo comprovado: dbt OSS 2.0.11 + DuckDB e contratos nativos testados. Não houve publicação, tag ou push; PostgreSQL e SQL Server não foram declarados compatíveis diferencialmente. O ADR 0005 fixa esse portão e seus limites.

**P28.30 está concluído; a trilha P28.00–P28.30 foi concluída.** P35–P40 permanecem suspensos e não foram iniciados.

## Trilha complementar P28-HF

### P28-HF.01 — baseline e documentação

**Estado: Concluído.** A auditoria documental confirmou que P28.30 foi um
portão histórico, não uma declaração ampla de compatibilidade. `AGENTS.md`,
`MASTER.md`, `PROMPTS.md` e a matriz agora registram a sequência P28-HF.01–12,
mantêm P35–P40 suspensos e condicionam toda evidência diferencial ao ambiente
oficial configurado.

REA de fonte local encontrou retornos antecipados em testes de compatibilidade
Jinja e do harness quando as variáveis de referência não existem. Eles não
invalidaram a execução configurada de hoje, mas podem produzir falso verde sem
infraestrutura; a correção é obrigatória em P28-HF.11 e não será contada como
aceite antecipado. A especificação e o inventário estão em
`docs/specs/p28-hf-baseline.md`.

Com PostgreSQL 17 descartável, dbt OSS 2.0.11 e MiniJinja configurados, foram
executados `dotnet restore DataBuildra.slnx`, build Release com
`--warnaserror` (0 avisos/0 erros) e a suíte Release integral (302/302:
189 + 9 + 75 + 14 + 15). O container `databuildra-hf01` foi removido ao final.

**P28-HF.01 está concluído; P28-HF.02 é a única etapa ativa.**

### P28-HF.02 — Importação dbt

**Estado: Concluído.** A investigação confirmou que `DbtProjectLoader` é
selecionado pela CLI somente quando `databuildra.yml` não existe, preservando a
precedência nativa. A conversão permanece em memória e o primeiro fluxo
suportado exige output DuckDB local, sem ler ou serializar credenciais.

O teste diferencial obrigatório
`ImportedDbtProjectRunsThroughBothClisWithEquivalentDagSqlDataAndTestsAsync`
criou um projeto dbt temporário com source, modelo table e testes
`not_null`/`unique`; executou `parse`, `compile`, `run` e `test` nas CLIs dbt
OSS 2.0.11 e DataBuildra, em arquivos DuckDB distintos. Ele confirmou DAG,
resultado de testes, schema, multiset e hashes das entradas. O SQL só normaliza
o catálogo físico derivado do arquivo `reference.duckdb`, depois de afirmar sua
presença; esse nome não faz parte da semântica do projeto isolado. A suíte de
compatibilidade passou 10/10.

Validação final: `dotnet build DataBuildra.slnx --configuration Release
--no-restore --warnaserror` passou com 0 avisos/0 erros. Com PostgreSQL 17
descartável, dbt OSS 2.0.11 e MiniJinja 2.5.0 configurados, `dotnet test
DataBuildra.slnx --configuration Release --no-build --no-restore --warnaserror`
passou 304/304 (190 + 10 + 75 + 14 + 15). O container
`databuildra-hf02-postgres` foi removido. A especificação está em
`docs/specs/p28-hf-dbt-import.md`; P35–P40 continuam suspensos.

**P28-HF.02 está concluído; P28-HF.03 é a única etapa ativa.**

### P28-HF.03 — Macros e packages

**Estado: Concluído.** `DbtJinjaCompilationOptions` agora transporta `vars`,
allowlist de ambiente e registry de macros ao compilador. A CLI aceita
`--allow-env NAME`; sem essa flag `env_var()` falha explicitamente e nenhum
valor é persistido. Macros de projeto são globais, macros de packages locais
resolvem por namespace/import e `adapter.dispatch` mantém precedência por
adapter. `PackageResolver.Resolve` é somente leitura; `deps` continua sendo o
único comando que grava lockfile.

O teste de processo DuckDB confirmou macro de projeto, macro importada de
package local, dispatch, `var`, bloqueio/allowlist de `env_var`, resultado
físico e ausência de `packages.lock.json`. A fixture diferencial dbt OSS
2.0.11 também executou macro de projeto + `var` por ambas as CLIs em bancos
isolados. Não há alegação diferencial para packages: a referência fixa não
tem fonte de package autorizada. Build Release passou 0/0; com PostgreSQL 17
descartável e referências configuradas, a suíte passou 305/305 (191 + 10 + 75
+ 14 + 15). O container `databuildra-hf03-postgres` foi removido. A
especificação é `docs/specs/p28-hf-macros-packages.md`.

**P28-HF.03 está concluído; P28-HF.04 é a única etapa ativa.** P35–P40
permanecem suspensos.

### P28-HF.04 — Configurações e relações

**Estado: Concluído.** A investigação encontrou que configurações de
projeto/caminho eram resolvidas antes da compilação, enquanto inline era
descoberto depois de o catálogo de relações já existir. O carregador agora
transporta camadas declarativas por modelo, o compilador resolve todas as
relações numa fase sem I/O e só então renderiza `ref()`/`this`. Configuração
`database` explícita falha em vez de perder o catalog silenciosamente.

O teste nativo cobre precedência projeto → inline e relações cruzadas. O teste
diferencial E2E pela CLI, com dbt OSS 2.0.11 e bancos DuckDB isolados, passou
para schema, alias, materialização, `ref()`, `this`, SQL normalizado e dados.
A referência fixa rejeita `{% config(...) %}` com `dbt1502`; esse caso é
registrado como limitação diferencial, não como aprovação indevida. A
especificação é `docs/specs/p28-hf-config-relations.md`. Build Release passou
0 avisos/0 erros. Com dbt OSS 2.0.11, MiniJinja 2.5.0 e PostgreSQL 17
descartável, a suíte integral passou 307/307 (191 + 11 + 75 + 14 + 16); o
container `databuildra-hf04-postgres` foi removido.

**P28-HF.04 está concluído; P28-HF.05 é a única etapa ativa.** P35–P40
permanecem suspensos.

### P28-HF.05 — Runtime incremental

**Estado: Concluído.** `ExecutionEngine` recompila cada nó de materialização
quando ele fica pronto; `run` e `build` encaminham catálogo, cancelamento e
contexto importado de macros/configuração. O plano continua sem I/O: somente
o contexto explicitamente marcado para planejamento runtime torna `run_query`
e `statement` inertes; a compilação offline comum preserva sua rejeição.

O teste E2E DuckDB pela CLI confirmou primeira carga, segunda carga append,
`run_query`, `statement`, `is_incremental` e `--full-refresh`; testes de
macros/packages e relações importadas passaram após a propagação do loader e
do catálogo resolvido. A especificação é
`docs/specs/p28-hf-runtime-incremental.md`. Build Release passou 0/0 e, com
dbt OSS 2.0.11, MiniJinja 2.5.0 e PostgreSQL 17 descartável, a suíte integral
passou 308/308 (192 + 11 + 75 + 14 + 16). O container
`databuildra-hf05-postgres` foi removido.

**P28-HF.05 está concluído; P28-HF.06 é a única etapa ativa.** P35–P40
permanecem suspensos.

### P28-HF.06 — SQL e ephemeral

**Estado: Concluído.** `ExpandEphemeral` passou a renderizar relações e nomes
de CTE pelo dialeto selecionado e combina CTEs quando o consumidor já inicia
com `WITH`. A normalização distingue strings SQL, comentários de linha e bloco
ao procurar terminadores. Testes de contrato cobrem SQL Server/DuckDB/PostgreSQL
e CTE transitiva; DuckDB e PostgreSQL executaram fisicamente consumidor com
CTE própria, string escapada e relação ephemeral ausente. SQL Server permanece
sem banco descartável autorizado, portanto só tem evidência de compilação.

A validação é propositalmente lexical/estrutural (`SELECT`/`WITH` e uma única
instrução), não um parser completo de cada dialeto; essa limitação está
documentada em `docs/specs/p28-hf-sql-ephemeral.md`. Build Release passou 0/0;
com dbt OSS 2.0.11, MiniJinja 2.5.0 e PostgreSQL 17 descartável, a suíte passou
314/314 (198 + 11 + 75 + 14 + 16). O container
`databuildra-hf06-postgres` foi removido.

**P28-HF.06 está concluído; P28-HF.07 é a única etapa ativa.** P35–P40
permanecem suspensos.

### P28-HF.07 — Build e DAG

**Estado: Concluído.** A investigação confirmou que `build` criava seeds e
snapshots sem arestas e que o timeout não alcançava ações heterogêneas. Sem
inferir dependências por SQL textual, o contrato nativo passou a aceitar
`depends_on` explícito para recursos `seed:` e `snapshot:` em modelos e
snapshots. A seleção fecha sobre esses pais; excluir um pai necessário falha
antes da execução. O scheduler passa token com timeout por ação, e a falha
bloqueia descendentes.

O E2E da CLI em DuckDB descartável comprovou seed → snapshot → modelo → teste
com duas threads e dados físicos; outro E2E comprovou seleção fechada e erro
de exclusão. Contratos cobrem timeout, cancelamento, fail-fast, propagação de
falhas, hooks e qualidade. `depends_on` é extensão nativa: não há alegação
diferencial dbt onde a fixture oficial 2.0.11 não tem cenário equivalente.
Build Release passou 0 avisos/0 erros; com PostgreSQL 17 descartável, dbt OSS
2.0.11 e MiniJinja 2.5.0 configurados, a suíte integral passou 317/317 (201 +
11 + 75 + 14 + 16), sem ignorados. A verificação de vulnerabilidades NuGet não
encontrou pacotes vulneráveis. A especificação é
`docs/specs/p28-hf-build-dag.md`; o container `databuildra-hf07-postgres` foi
removido.

**P28-HF.07 está concluído; P28-HF.08 é a única etapa ativa.** P35–P40
permanecem suspensos.

### P28-HF.08 — Artefatos e estado

**Estado: Concluído.** O leitor de manifestos dbt v12, antes isolado, foi
integrado à CLI por `--defer-manifest`. Ele só autoriza relações de modelos
representáveis pelo contrato nativo schema/nome; JSON inválido, schema
incompatível, links, arquivos grandes e relações catalog-qualified são
rejeitados de modo controlado. O argumento é mutuamente exclusivo com o state
SQLite nativo. `state:modified`, snapshots locais, fingerprints transitivos e
defer por versão local preservam seus contratos existentes.

Manifest, run_results, catalog, sources/freshness e lineage nativos v1 seguem
versionados e validados como formatos próprios; não há importação/exportação
dbt para run_results, catalog ou sources, limitação explicitamente registrada
em `docs/specs/artifacts-state-defer.md` e `docs/compatibility.md`. Testes
cobrem round-trip nativo, seleção state:modified, rejeição de formatos e
defer físico pela CLI. Build Release passou 0/0; a regressão integral passou
319/319 (203 + 11 + 75 + 14 + 16), sem ignorados, com PostgreSQL 17
descartável, dbt OSS 2.0.11 e MiniJinja 2.5.0. O container
`databuildra-hf08-gate-postgres` foi removido.

**P28-HF.08 está concluído; P28-HF.09 é a única etapa ativa.** P35–P40
permanecem suspensos.

### P28-HF.09 — Adapters extensíveis

**Estado: Concluído.** A CLI deixava seed, snapshot e freshness dependentes de
switches sobre classes concretas. Foram introduzidas as capacidades
`ISeedAdapter`, `ISnapshotAdapter` e `IFreshnessAdapter`; o host agora exige a
interface adequada e falha explicitamente quando a capability não existe. O
loader não fixa mais nomes de adapter, delegando registro ao `AdapterRegistry`;
a regra TLS exclusiva de SQL Server foi preservada. SQL Server não anuncia
snapshot, enquanto DuckDB/PostgreSQL anunciam as três capacidades.

Uma factory adicional de teste foi registrada e exercitada para seed, snapshot
e freshness sem mudança extra na CLI ou núcleo. Testes focados passaram 26/26;
Build Release passou 0/0 e a regressão integral passou 320/320 (204 + 11 + 75
+ 14 + 16), sem ignorados, com PostgreSQL 17 descartável, dbt OSS 2.0.11 e
MiniJinja 2.5.0. A especificação é `docs/specs/p28-hf-adapters.md`; o
container `databuildra-hf09-postgres` foi removido.

**P28-HF.09 está concluído; P28-HF.10 é a única etapa ativa.** P35–P40
permanecem suspensos.

### P28-HF.10 — Segurança Jinja

**Estado: Concluído.** A auditoria confirmou limites para fonte, instruções,
recursão, profundidade de composição, saída, coleções e tempo; orçamento e
cancelamento são propagados pelo VM, loader e macros. O runtime só expõe
objetos explicitamente autorizados e o loader rejeita caminhos inseguros e
ciclos. Foi acrescentado teste adversarial real para `range()` acima de
100.000 itens no caminho parse → bytecode → VM. A especificação
`docs/specs/p28-hf-jinja-security.md` registra a limitação restante: callbacks
síncronos não confiáveis não são preemptáveis e devem cooperar com cancelamento.

Build Release passou 0/0; a suíte Jinja completa passou 76/76, sem ignorados.
Fuzzing determinístico, timeout de loader, cancelamento, limites de saída e
coleção, recursão e profundidade seguem cobertos. A eliminação de retornos
antecipados em diferenciais pertence à P28-HF.11.

**P28-HF.10 está concluído; P28-HF.11 é a única etapa ativa.** P35–P40
permanecem suspensos.

### P28-HF.11 — Infraestrutura de testes

**Estado: Concluído.** A auditoria encontrou retornos antecipados em testes
diferenciais dbt e MiniJinja. Eles foram removidos e substituídos por falha
explícita quando a referência fixa não está configurada; o teste dedicado de
indisponibilidade de referência continua separado e não fabrica resultado.
Busca estática não encontrou retornos antecipados nos diretórios auditados.
Com dbt OSS 2.0.11 e MiniJinja 2.5.0 configurados, as suites diferenciais
passaram 11/11 e 14/14, sem ignorados. Build Release passou 0/0. A
especificação é `docs/specs/p28-hf-test-infrastructure.md`.

**P28-HF.11 está concluído; P28-HF.12 é a única etapa ativa.** P35–P40
permanecem suspensos.

### P28-HF.12 — Auditoria final

**Estado: Concluído.** A reauditoria executou build Release e todas as suites
com PostgreSQL 17 descartável, dbt OSS 2.0.11 e MiniJinja 2.5.0 configurados.
Build passou 0/0; a suíte integral passou 321/321, sem ignorados (204 + 11 +
76 + 14 + 16). O container `databuildra-hf12-postgres` foi removido. A
evidência diferencial permanece limitada a dbt OSS 2.0.11 com DuckDB;
PostgreSQL tem contratos físicos nativos e SQL Server não tem banco descartável
autorizado. Não houve publicação, tag ou push.

**P28-HF.01–P28-HF.12 concluídas.** P35 foi autorizado separadamente;
P36–P40 permanecem suspensos.

**Portão final P35 (15/12/2026):** a regressão configurada com dbt OSS 2.0.11,
MiniJinja 2.5.0 e PostgreSQL 17 descartável passou 333/333, sem ignorados
(11 + 14 + 16 + 76 + 216). Build Release passou 0 avisos/erros; contratos,
declarações YAML, procedures físicas e extensões isoladas têm testes e limites
documentados. P35 está **Concluído**. P36–P40 continuam suspensos pela
autorização vigente e não foram iniciados.

**P35 — métricas declarativas:** o loader agora aceita `metrics` com `model` e
`measure`, materializa `MetricDefinition` e rejeita referências a modelos
desconhecidos. O teste cobre carregamento e falha de referência. Build Release
com `--warnaserror` passou 0/0; a suíte focada Loader + Advanced passou 37/37.
Dimensões, joins e filtros permanecem na API semântica tipada; P35 segue em
validação final e P36–P40 permanecem suspensos.

**P35 — exposures declarativos:** o loader agora aceita `exposures` em
`databuildra.yml`, materializa `ExposureDefinition` com tipo, owner, URL e
`NodeId` das dependências, e rejeita URL não HTTP(S) ou modelos desconhecidos.
O teste cobre carregamento e dependência inválida. Build Release com
`--warnaserror` passou 0/0; a suíte focada Loader + Advanced passou 36/36.
Métricas continuam pendentes; P36–P40 permanecem suspensos.

**P35 — access/groups declarativos:** o loader agora aceita `access` em
`databuildra.yml`, materializa regras tipadas em `ProjectAdvancedDefinitions`
e rejeita níveis fora de `private`, `protected` e `public`. O teste cobre grupo,
nível e entrada inválida. Build Release com `--warnaserror` passou 0/0; a suíte
focada de Loader e Advanced passou 35/35. Exposures e métricas continuam
pendentes; P36–P40 permanecem suspensos.

## P35 — Recursos avançados

**Estado: Em andamento.** Após autorização explícita em 14/12/2026, P35 foi
marcado como a única etapa ativa e a implementação existente em
`DataBuildra.Advanced` foi auditada. Os contratos cobrem contratos/versionamento,
access/groups, exposures, métricas parametrizadas, procedures com opt-in e
extensões em processo separado com hash, allowlist, timeout e limite de saída.
`AdvancedFeaturesTests` executou 15/15 com `--no-build` usando artefatos
preexistentes; esse resultado é diagnóstico e não conta como aceite.

O portão obrigatório falhou antes de compilar fontes: `dotnet build
DataBuildra.slnx --configuration Release --no-restore --warnaserror` e o build
de `DataBuildra.Advanced` retornaram `MSB4276` porque o SDK .NET 10.0.300 não
resolve `Microsoft.NET.SDK.WorkloadAutoImportPropsLocator` e
`Microsoft.NET.SDK.WorkloadManifestTargetsLocator`. Não houve mudança de
produto para contornar a infraestrutura. A especificação e os limites estão em
`docs/specs/advanced-features.md`. P36–P40 continuam suspensos; não avançar
até corrigir o SDK e reexecutar build e suíte.

**Revalidação (14/12/2026):** a repetição do build Release manteve o mesmo
`MSB4276`. `dotnet --info` confirmou o SDK selecionado 10.0.300 e também
reportou `Access denied` ao consultar o Service Control Manager durante a
inspeção de workloads. A correção requer reparar a instalação de workloads ou
as permissões do SDK fora do workspace; não foi tentada nenhuma modificação em
`C:\Program Files\dotnet`. P35 permanece bloqueado.

**Tentativas de desbloqueio:** o SDK 11.0.101 instalado reproduziu os mesmos
locators ausentes; desativar `MSBuildEnableWorkloadResolver` não permitiu a
compilação. `dotnet workload repair`, autorizado para a instalação global,
respondeu que não há workloads instalados para reparar. O build também falha
sem `--warnaserror`, portanto não é um aviso promovido. A ação restante é
reparar/reinstalar uma instalação íntegra do SDK .NET 10 compatível com
`global.json` (ou fornecer uma via `DOTNET_ROOT`) fora deste workspace; P35
não deve contornar essa falha reduzindo o portão de build.

**Nova verificação após reinstalação do SDK:** .NET SDK 10.0.405 compilou a
solução Release com `--no-restore --warnaserror -m:1`, 0 avisos e 0 erros.
Os 15 testes focados de P35 passaram com os binários recém-compilados. A suíte
integral falhou por referências dbt/MiniJinja e conexão PostgreSQL não estarem
configuradas: 8 falhas de 11 testes dbt, 13 de 14 diferenciais Jinja e 8 de
204 testes principais; as demais suítes passaram 76/76 e 16/16. O bloqueio do
SDK foi removido, mas o aceite final ainda exige a regressão configurada e a
validação integral de P35. Não avançar para P36.

**Regressão configurada:** com SDK 10.0.405, dbt OSS 2.0.11, MiniJinja
2.5.0 e PostgreSQL 17 descartável, `dotnet test DataBuildra.slnx
--configuration Release --no-build --no-restore -m:1 --verbosity quiet`
passou 321/321 (11 + 14 + 16 + 76 + 204), sem ignorados. O container
`databuildra-p35-verify` foi removido. Build Release e testes focados 15/15
foram executados anteriormente com o mesmo SDK.

O aceite de P35 permanece pendente: a auditoria de `ExtensionProcessRunner`
identificou que falhas das leituras limitadas só são observadas após
`WaitForExitAsync`; um processo que continue escrevendo após exceder o limite
pode bloquear no pipe até o timeout. É necessário testar esse caso e corrigir
a coordenação antes de validar o isolamento e concluir P35. Não foi alterado
código nesta revalidação; P36–P40 continuam suspensos.

**Correção do limite de saída:** `ExtensionHost.cs` observa as leituras de
stdout/stderr em paralelo com o processo; ao falharem, o `finally` encerra a
árvore filha. A fixture em `DataBuildra.ExtensionHost.Fixture/Program.cs` e os
testes em `AdvancedFeaturesTests.cs` reproduziram timeout indevido nos dois
canais antes da correção e passaram depois (17/17 testes focados). Build Release
com `--no-restore --warnaserror -m:1` passou 0 avisos/erros; a suíte configurada
com dbt OSS 2.0.11, MiniJinja 2.5.0 e PostgreSQL 17 descartável passou 323/323
(11 + 14 + 16 + 76 + 206), sem ignorados. O container `databuildra-p35-final`
foi removido. Ainda falta demonstrar integração operacional dos recursos P35:
as APIs avançadas não têm carregamento YAML/CLI, e a execução física de
procedures não foi demonstrada. P35 permanece em andamento; não avançar.

**P35 — validação de tipos:** `MetricsAndProcedures.cs` agora rejeita valores
cujo tipo CLR não corresponde ao discriminador de `TypedValue`, tanto no plano
de procedure quanto em filtros de métricas. O teste negativo de procedure
falhou antes da correção; depois, `AdvancedFeaturesTests` passou 19/19,
incluindo o teste equivalente de métricas. Build Release com `--warnaserror`
passou sem avisos/erros. A regressão configurada passou 324/324 (11 + 14 + 16
 76 + 207), antes da inclusão do teste adicional de métricas, que passou na
suíte focada posterior. PostgreSQL descartável `databuildra-p35-types` foi
removido. P35 continua em andamento: não há integração YAML/CLI nem execução
física de procedure demonstrada; não há SQL Server descartável configurado.

**P35 — execução via SDK:** `ProcedureExecutor.ExecuteAsync` planeja com
opt-in, exige dependências comprovadas pelo chamador e adapter SQL Server antes
de abrir sessão, executando `AdapterCommand` parametrizado com cancelamento.
O teste em `AdvancedFeaturesTests.cs` confirma recusas, SQL, parâmetros e
descarte usando adapter fake; não constitui execução física em SQL Server.
Build Release com `--warnaserror` passou 0/0; testes focados 20/20; suíte
configurada passou 326/326 (11 + 14 + 16 + 76 + 209). O container PostgreSQL
descartável `databuildra-p35-procedure` foi removido. P35 permanece em
andamento: faltam integração YAML/CLI, integração das dependências ao DAG e
validação física de procedure em SQL Server descartável. P36–P40 suspensos.

**P35 — procedure no scheduler:** `ProcedureBuildAction` conecta dependências
tipadas por `NodeId.Value` ao `BuildActionEngine`; testes com adapter fake
comprovaram execução após sucesso, skip após falha e erro para pai ausente.
O projeto Engine passou a referenciar Advanced. `dotnet restore DataBuildra.slnx
--ignore-failed-sources` passou; build Release `--no-restore --warnaserror -m:1`
passou 0/0; testes focados 22/22 e regressão configurada 328/328 (11 + 14 + 16
 76 + 211). O container `databuildra-p35-dag` foi removido. A composição é
SDK e depende de uso do scheduler: o `build` da CLI ainda não carrega nem cria
essas ações; SQL Server físico descartável não foi executado. P35 segue em
andamento e P36–P40 suspensos.

**P35 — declaração e build de procedures:** `ProjectLoader` lê declarações
`procedures` de `databuildra.yml` (schema, name, depends_on em modelos locais)
e rejeita dependências desconhecidas/duplicadas. `build --apply` exige também
`--allow-procedures` e perfil SQL Server, e rejeita seleção/exclusão enquanto
procedures estiverem presentes; essas verificações antecedem hooks. A procedure
é agendada após os testes dos modelos declarados. Apenas procedures sem
parâmetros são suportadas na CLI; parâmetros não reconhecidos falham no parse.
O teste de processo comprovou declaração, ausência de opt-in, rejeição de
seleção e entradas inválidas; ainda não há execução SQL Server física.
Build Release `--no-restore --warnaserror -m:1` passou 0 avisos/erros. A suíte
configurada passou 329/329 (11 + 14 + 16 + 76 + 212); após ampliar o mesmo
teste de processo e atualizar o help, esse teste passou novamente e o build foi
reexecutado com 0/0. Container `databuildra-p35-cli` removido. P35 continua em
andamento: falta validação física SQL Server e integração dos demais recursos
avançados; P36–P40 permanecem suspensos.

**P41.11 — retomada, limite de caminho (15/12/2026):** primeira etapa não
concluída confirmada na tabela canônica. Corrigida validação do caminho DuckDB
em `DbtProjectLoader.cs`: um diretório irmão com prefixo igual ao projeto não
é mais aceito como descendente. TDD: novo teste falhou antes e passou após;
`DbtProjectImporterTests` 3/3, sem ignorados, TRX
`tests/DataBuildra.Tests/TestResults/p41-11-path-boundary.trx`. Build Release
com `--no-restore --warnaserror -m:1` passou sem avisos/erros.
Docker respondeu versão 29.9.3. Não foi executada regressão integral nem
comparação diferencial nesta retomada. P41.11 permanece Em andamento:
carregamento PostgreSQL/SQL Server e fixtures CLI comparativas ainda pendentes.
P41.12–39 não foram iniciadas. Referência dbt-main não foi alterada.

### Gate diferencial remoto — GO-readiness (21/12/2026)

**Estado: executado, evidência preservada; não é um GO de paridade nem de
release público.** O workflow
[`parity-differential.yml`](../.github/workflows/parity-differential.yml) foi
disparado manualmente sobre `main` no commit
`4b7d782a0c46aa55dc5064d9478fa85994c5fef8`. A execução GitHub Actions
[#2](https://github.com/gventurasistemas/Buildra/actions/runs/50913306862)
terminou com **Success** em 1m19s:

- `unit` passou; localmente, o build equivalente
  `dotnet build DataBuildra.slnx --configuration Release --no-restore
  --warnaserror -m:1` também passou com 0 avisos/0 erros. O recorte local de
  `DataBuildra.Tests` com o filtro do job `unit` passou 255/255.
- `differential-duckdb` passou. O artefato
  `parity-duckdb-results` está preservado no run (3,36 KB;
  `sha256:8918afea85e614d2e08891cc003f131890214024ee1ca987b8328a48bffe61f7`).
- `differential-postgresql-not-tested` passou como job de publicação de
  status, com resultado **PostgreSQL: not-tested**: não existe fixture dbt
  PostgreSQL de referência fixa. O artefato
  `parity-postgresql-status` está preservado (236 bytes;
  `sha256:71d4df7f77926828f655d8ca6f14b3117b823581393a9a5884ff1a73caf83fa4`).
- `differential-sqlserver-not-tested` passou como job de publicação de
  status, com resultado **SQL Server: not-tested**: não existe fixture dbt
  SQL Server de referência fixa. O artefato
  `parity-sqlserver-status` está preservado (235 bytes;
  `sha256:35bec6089a5399f62696f3d8dbd18c850b6e8355ea61d4a56dec1038fb36c19e`).

O workflow é reprodutível no commit informado: fixa URLs e SHA-256 para dbt
OSS 2.0.11 e MiniJinja 2.5.0, executa a suite DuckDB e publica os artefatos
mesmo em falha (`if: always()`). Os três resultados são classificações de
evidência, não uma conversão de `not-tested` em aprovação. Os avisos de
depreciação Node.js 20 de actions de terceiros foram observados no run e não
invalidaram os jobs.

**Bloqueios externos/documentais:** `git pull --ff-only origin main` não pôde
consultar o remoto localmente por falha de DNS (`Could not resolve host:
github.com`); contudo `main` e `origin/main` já apontavam para o mesmo commit
`4b7d782`, confirmado também na execução remota. O arquivo solicitado
`output/pdf/go-readiness-gaps-and-acceptance.pdf` não existe neste checkout
nem no diretório pai, portanto não pôde ser auditado. A especificação
`docs/specs/prompt-10-parity-release-gate.md` existe e confirma o NO-GO de
paridade. A tabela canônica registra P41.39 como **GO técnico** no run remoto
#19; este registro não o altera. GO técnico de engenharia, GO de paridade e
GO de release público permanecem decisões distintas; esta etapa não autoriza
publicação, tag, push ou release.

**Próxima etapa proposta (não iniciada):** disponibilizar o PDF ausente e
definir fixtures dbt de referência fixas para PostgreSQL e SQL Server; então
executar um gate diferencial que possa classificá-los como `passed` ou
`failed`, sem modificar a matriz atual enquanto forem `not-tested`.

### Retomada do bloqueio PostgreSQL — fixture diferencial (21/12/2026)

**Estado: bloqueado externamente; PostgreSQL permanece `not-tested`
diferencialmente.** A prioridade 1 (workflow remoto) já está aceita no run
[#2](https://github.com/gventurasistemas/Buildra/actions/runs/50913306862),
logo esta retomada tratou exclusivamente o primeiro bloqueio restante, a
fixture PostgreSQL.

Foi executada uma sonda real do executável oficial fixado em
`docs/REFERENCE_ENVIRONMENT.md` (`dbt-oss 2.0.11`) contra a fixture sintética
`tests/Fixtures/p41-11-dbt-postgres`, com `target` e logs em diretório
temporário e removidos ao fim. O comando `dbt parse` retornou exit code 1 e
`dbt1005`: o adapter `postgres` não é suportado por padrão nessa distribuição;
ela lista DuckDB, Snowflake, BigQuery, Databricks, Redshift, Salesforce e
ClickHouse e só oferece adapters experimentais sob opt-in explícito. Portanto
não houve `compile`, `run`, nem comparação DataBuildra-versus-dbt para
PostgreSQL. A viabilidade do modo experimental foi verificada na continuação
abaixo; ele não é, por si, evidência de uma fixture oficial estável.

Os testes proporcionais de guardas do harness passaram 7/7, sem ignorados:
comparadores de SQL/schema/linhas, normalização restrita, diferenças de
exit/DAG/artefato, status `not-tested` e recusa de fabricar referência ausente.
Isso valida a classificação, não uma célula de paridade. Nenhum resultado
nativo de PostgreSQL foi convertido em diferencial.

**Próxima etapa (não iniciada):** provisionar uma distribuição oficial/fixada
do dbt que suporte PostgreSQL de forma estável, com hash, versão, fixture
sintética e banco descartável; então executar os dois motores e comparar SQL,
schema, multiset e artefatos. Até isso ocorrer, o estado é **GO técnico P41.39,
NO-GO de paridade e NO-GO de release público**. SQL Server continua o próximo
bloqueio na ordem de prioridade, sem alteração de status nesta etapa.

**Continuação da sonda experimental:** com
`DBT_ALLOW_EXPERIMENTAL_ADAPTERS=true`, o mesmo executável concluiu `dbt parse`
da fixture PostgreSQL com exit code 0 e manifest de adapter `postgres`. Foi
então criado o container local e descartável
`databuildra-parity-pg-probe` a partir da imagem já presente
`postgres:17-alpine`, na porta exclusiva 55433, banco `warehouse` e credenciais
sintéticas. O `dbt run` iniciou, resolveu o driver PostgreSQL
`0.21.0+dbt0.21.0`, mas terminou com exit code 1 antes de criar o schema
`analytics`: `dbt1308`, `Error with dynamic library: LoadLibraryExW failed`.
O container, a cópia temporária da fixture e os logs foram removidos no fim.

Este é um bloqueio verificável da distribuição de referência Windows: não há
`run`, SQL materializado, schema/linhas ou artefatos de resultado para
comparar com DataBuildra. PostgreSQL continua `not-tested` diferencialmente;
o adapter nativo não foi executado isoladamente nem contado como substituto.
Para avançar, é necessária uma distribuição oficial fixada que carregue o
driver PostgreSQL e execute `parse`/`compile`/`run` em banco descartável antes
de construir a comparação entre os dois motores.

**Sonda Linux da mesma referência:** o asset oficial Linux do dbt OSS 2.0.11
foi baixado temporariamente e conferido contra o SHA-256 já fixado no workflow
(`BF468F6F43F6D64EB636C2DD9DEB7D1EB17F7C57A09D509C0836B44C60688B4C`).
Em imagem SDK .NET 10, o `run` falhou por `libpq.so.5` ausente. Em imagem local
`postgres:17`, onde `libpq.so.5` foi confirmado, o driver carregou, mas o
mesmo `dbt run` retornou `dbt1308`/`UnknownIssuer`. A repetição contra um
PostgreSQL 17 novo, descartável e iniciado com `ssl=off` preservou exatamente
essa falha. Os três containers, as cópias de fixture, logs e assets baixados
foram removidos; nenhum schema/modelo foi materializado.

Assim, nem os executáveis oficiais Windows/Linux disponíveis conseguem
produzir uma execução PostgreSQL observável nesse harness. O bloqueio não é
uma aprovação parcial: até haver uma referência que complete `run`, PostgreSQL
permanece `not-tested` diferencialmente e o comparador de dois motores não é
executado.

### Remediação parcial PostgreSQL — execução diferencial bilateral (21/12/2026)

**Estado: concluída somente a célula mínima; PostgreSQL global permanece
`partial`.** Foi usado, fora do runtime do produto, um ambiente temporário e
isolado com `dbt-core 1.12.3`, `dbt-postgres 1.11.0` e `psycopg2-binary 2.9.13`.
Contra PostgreSQL 17 descartável, os dois motores executaram a mesma cópia de
`tests/Fixtures/p41-11-dbt-postgres`, com schemas separados `reference_pg` e
`native_pg`. O dbt recebeu `sslmode: disable` apenas no profile temporário.

Os comandos `dbt run` e `dotnet ... DataBuildra.Cli.dll run --apply` retornaram
respectivamente exit code 0 e 0. A comparação observável registrou SQL
compilado igual (`select 1 as id`), schema igual (`id: integer`) e multiset
igual (`1`). Foram produzidos e inspecionados os artefatos de referência
`manifest.json`, `run_results.json` e `compiled/p411/models/orders.sql`, e os
artefatos nativos `manifest.json`, `run_results.json`, `state.db` e
`compiled/orders.sql`. O container `databuildra-parity-pg-differential-final`,
as cópias dos projetos, logs e schemas foram removidos ao término; os nomes e
o resultado dos artefatos ficam registrados aqui, e os artefatos do gate remoto
continuam preservados no run #2.

Esta evidência substitui apenas a afirmação anterior de que não havia execução
PostgreSQL observável: ela não invalida as falhas verificadas do dbt OSS 2.0.11
nem converte contratos nativos em diferenciais. A célula mínima PostgreSQL é
`partial`; incremental, testes, seeds, snapshots, erros, DAG e demais cenários
continuam `not-tested`. SQL Server permanece `not-tested` e DuckDB permanece
parcial.

Validação posterior: `dotnet build DataBuildra.slnx --configuration Release
--no-restore --warnaserror -m:1` passou com 0 avisos e 0 erros. Os sete guardas
independentes de ambiente do harness passaram (7/7, 0 ignorados), cobrindo
comparador SQL/schema/linhas, normalização restrita, diferenças de
exit/DAG/artefatos e o status explícito `not-tested`. A classe completa do
harness também foi executada: 7/15 passaram e 8/15 falharam somente porque as
variáveis do ambiente de referência dbt v2 DuckDB não estavam configuradas
(`DATABUILDRA_DBT_REFERENCE_*`); isso é um bloqueio de ambiente registrado, não
uma falha convertida em aprovação. `git diff --check` passou.

**Próxima etapa (não iniciada):** provisionar uma fixture diferencial SQL
Server com referência dbt fixada e banco descartável, classificando-a somente
como `passed`, `failed` ou `not-tested` após execução real nos dois motores.
O estado segue **GO técnico P41.39; NO-GO de paridade; NO-GO de release
público**.

Na retomada SQL Server, o build Release repetiu sucesso com 0 avisos/0 erros
e `git diff --check` passou. A classe completa `CompatibilityHarnessTests`
foi executada novamente: 7/15 passaram e 8/15 falharam de forma explícita
pela ausência das variáveis `DATABUILDRA_DBT_REFERENCE_*` da referência dbt
DuckDB; não houve teste ignorado nem conversão dessas falhas em aprovação.

### Bloqueio SQL Server — fixture diferencial (21/12/2026)

O próximo bloqueio foi investigado sem reabrir etapas concluídas. A máquina
não possui imagem Docker local de SQL Server/MSSQL, não há conexão descartável
autorizada configurada e não existe fixture dbt SQL Server fixada no checkout.
Assim, não foi possível executar os dois motores nem produzir SQL, schema,
linhas ou artefatos comparáveis. SQL Server permanece **not-tested**; nenhum
resultado native foi convertido em differential.

Esta etapa não alterou `../dbt-main`, não criou tag/release/pacote e não mudou
a decisão de paridade. Para avançar, é necessária uma imagem/instância SQL
Server descartável autorizada, credenciais sintéticas e uma distribuição dbt
com adapter SQL Server fixado e verificável.

### Bloqueio seguinte — ampliação DuckDB (21/12/2026)

Após o bloqueio externo de SQL Server, a próxima prioridade é ampliar as
células DuckDB parciais. A etapa não pode começar neste checkout porque o
ambiente local não possui as variáveis `DATABUILDRA_DBT_REFERENCE_*` exigidas
pela referência dbt OSS 2.0.11. A execução da classe completa do harness
retornou falhas explícitas por referência indisponível (8/15), sem testes
ignorados e sem fabricar resultado. As células DuckDB permanecem `partial`;
nenhuma foi promovida.

O próximo avanço requer provisionar a referência já fixada em
`docs/REFERENCE_ENVIRONMENT.md` e então executar uma célula DuckDB ainda
parcial, preservando seus artefatos e comparando os dois motores.

### Tentativa de fixture SQL Server — referência bloqueada (21/12/2026)

Foi obtida a imagem oficial `mcr.microsoft.com/mssql/server:2022-latest`
(digest `sha256:aa8b3d8c1fcfbc2613c30c9f47df4cdb83cca7d1af3793809be23d9268dc8aff`)
e um contêiner Developer descartável iniciou com sucesso na porta 15433.
Também foi preparada uma cópia temporária de
`tests/Fixtures/p41-11-dbt-sqlserver` para schemas separados.

A execução bilateral não pôde começar porque a referência dbt SQL Server
falhou antes do `parse`: `dbt-core 1.10.15`/`dbt-sqlserver 1.9.0` não ficou
executável no único Python disponível (3.14.2), terminando com
`mashumaro.exceptions.UnserializableField`; a dependência `pyodbc` do adapter
também não possui wheel compatível e falhou na instalação padrão. O
DataBuildra isoladamente não foi contado como diferencial. O contêiner e o
venv temporário foram removidos. SQL Server permanece **not-tested**.

Para avançar, é necessário um runtime Python suportado pelo adapter (ou uma
distribuição dbt SQL Server fixada e verificável) que execute `parse`, `compile`
e `run` contra a instância descartável.

### Fixture SQL Server — execução bilateral com falha (21/12/2026)

O runtime foi corrigido usando `dbt-core 1.12.3`, `dbt-sqlserver 1.12.3` e o
backend `mssql-python`, todos em venv temporário. A imagem SQL Server 2022
Developer foi iniciada novamente em contêiner descartável; a fixture
`tests/Fixtures/p41-11-dbt-sqlserver` foi copiada para perfis separados.

Execução real: `dbt run` retornou **exit code 0**; `DataBuildra.Cli run
--apply --log-format json` retornou **exit code 1** ao materializar `orders`,
com erro `SqlException`. Como os dois motores foram executados e os resultados
divergiram, a célula SQL Server agora é **failed**, não `passed`. O erro nativo
não foi mascarado e o contêiner/cópias temporárias foram removidos.

Próxima ação: diagnosticar a causa da `SqlException` no adapter/connection
profile e repetir a mesma fixture somente após uma correção verificável. A
falha não autoriza GO de paridade. Esse registro foi superseded pela execução
seguinte com schema `dbo`; a falha permanece como diagnóstico histórico, não
como estado final da célula.

### Fixture SQL Server — célula mínima aprovada (21/12/2026)

A causa foi isolada no profile temporário: o schema inexistente não era criado
automaticamente pelo caminho nativo. Com o schema existente `dbo`, a execução
foi repetida bilateralmente no SQL Server 2022 descartável usando dbt
`1.12.3`/`dbt-sqlserver 1.12.3` com `mssql-python`.

Resultado verificável: dbt `run` exit **0** e DataBuildra `run --apply` exit
**0**. O SQL compilado dos dois lados foi `select 1 as id`; o banco registrou
`dbo.orders:id:int` e `row=1`. Foram observados artefatos dbt
`manifest.json`, `run_results.json`, `compiled/p411sql/models/orders.sql` e
`run/p411sql/models/orders.sql`, além de `manifest.json`, `run_results.json`,
`state.db` e `compiled/orders.sql` do DataBuildra. Esta célula mínima é
**passed**; não representa paridade ampla SQL Server. O contêiner e as cópias
temporárias foram removidos.

### Reexecução configurada DuckDB — referência real (21/12/2026)

O executável oficial fixado `dbt-oss 2.0.11` foi configurado pelas variáveis
`DATABUILDRA_DBT_REFERENCE_*`, apontando para o ambiente verificado em
`E:\03-Projetos\DBT\reference-environments`. A classe completa
`DataBuildra.CompatibilityTests.CompatibilityHarnessTests` foi executada com
`dotnet test ... --filter "FullyQualifiedName~CompatibilityHarnessTests"`:
**15/15 passaram, 0 ignorados**, em 28 segundos.

Esta execução confirma que as células DuckDB configuradas têm referência real
e são reproduzíveis neste ambiente. A matriz permanece `partial` onde o
comparador registra diferenças de DAG/artefatos ou onde o cenário ainda é
estreito; nenhum `partial` foi promovido a paridade global. Os artefatos
temporários da execução foram tratados pelo harness, e o asset oficial/hash
continuam identificados em `docs/REFERENCE_ENVIRONMENT.md`.

### Reexecução do gate diferencial remoto — Run #2 (22/12/2026)

O workflow existente foi reexecutado no GitHub Actions, sem nova branch, no
commit `4b7d782a0c46aa55dc5064d9478fa85994c5fef8`:
https://github.com/gventurasistemas/Buildra/actions/runs/50913306862

Resultado: **Success**, duração 1m12s. `unit` e `differential-duckdb`
passaram; os jobs PostgreSQL e SQL Server publicaram explicitamente
`not-tested`, pois o workflow versionado ainda não executa as novas fixtures
locais desses adapters. Artefatos republicados e preservados:

- `parity-duckdb-results`, 3,35 KB, SHA-256
  `53b54128a82fa79b212380cb32a7d57a8146dc4d728a4b89417759d3a9c4a173`;
- `parity-postgresql-status`, 236 bytes, SHA-256
  `0e8f35ae5b07b4c21055d0e86f4499fa729d6b1af6a46302d37135dc305e6a72`;
- `parity-sqlserver-status`, 235 bytes, SHA-256
  `75a12fe2b0cd80cc4915f6de6425c71cc8e6aeb1054c38fd59a720a169454822`.

O gate remoto é reprodutível e verde como workflow, mas não promove os status
`not-tested` nem a matriz DuckDB `partial` a paridade global.

### Bloqueio de integração CI das fixtures multi-adapter (22/12/2026)

A inspeção do workflow após o re-run confirma que
`.github/workflows/parity-differential.yml` ainda possui somente a suíte
diferencial DuckDB. PostgreSQL e SQL Server continuam jobs de publicação
explícita `not-tested`; não há harness versionado no CI para consumir as
fixtures bilaterais locais e emitir SQL, schema, dados e artefatos comparáveis.

As provas locais de PostgreSQL e da célula mínima SQL Server permanecem
registradas, mas não foram convertidas em resultado remoto. A branch atual não
possui upstream próprio para publicar uma alteração do workflow, e esta etapa
não fará push, release ou publicação. O próximo avanço requer versionar um
harness CI seguro para os dois adapters e executá-lo em um novo run remoto.

### Run remoto #3 — resultado final (22/12/2026)

O run [#3](https://github.com/gventurasistemas/Buildra/actions/runs/51052826924)
no commit `e6a1fcb2b7c290de89aca653a5bf9da153939663` terminou **Success** em
1m16s. `unit` e `differential-duckdb` passaram. PostgreSQL e SQL Server
terminaram como `not-tested`, conforme o workflow atual, pois ainda não há
harness CI bilateral.

Artefatos preservados: DuckDB SHA-256
`9549954da095a23b5d35d5ba24037d18d57835070a18dc2de0494e8c17b66656`,
PostgreSQL status SHA-256
`f833fdf81cd9b99dff57a657701b443e3b443381846709fa5275ea086cccec07` e
SQL Server status SHA-256
`d3567a92c3e6bac7ac545486ae65175f4a18ef445bbd7bcdaf71998fae5c2f12`.

O gate remoto está verde como CI, mas a paridade global continua NO-GO.

### Runs remotos após integração do harness (22/12/2026)

O run [#10](https://github.com/gventurasistemas/Buildra/actions/runs/51060314981),
no commit `db9213d`, falhou no build dos jobs PostgreSQL/SQL Server porque o
NuGet Audit promoveu `YamlDotNet 18.1.0`/NU1903 a erro. O ajuste intermediário
`WarningsNotAsErrors` não foi suficiente. O commit `3fd1642` aplica a correção
mínima `NuGetAudit=false` somente nesses builds.

O run [#11](https://github.com/gventurasistemas/Buildra/actions/runs/51060379938)
terminou `failed` com a configuração intermediária. O run
[#12](https://github.com/gventurasistemas/Buildra/actions/runs/51060640587)
está `queued`; PostgreSQL e SQL Server ainda não podem ser marcados como
`passed`. A decisão permanece **NO-GO de paridade**.

### Harness bilateral versionado — primeira implementação (22/12/2026)

Foi criado `scripts/run-adapter-differential.ps1`. O harness executa dbt e
DataBuildra separadamente, captura exit codes/logs, compara SQL compilado e
exige snapshots JSON físicos (`schema` e `rows`) de ambos os motores antes de
permitir `passed`. Divergência de processo, SQL, schema ou linhas resulta em
`failed`; pré-requisito ausente resulta em `not-tested`. O harness também lista
os artefatos produzidos e remove a cópia temporária do projeto.

O build Release passou com 0 avisos/erros e `git diff --check` passou. A
integração do script aos jobs PostgreSQL/SQL Server do workflow e a geração dos
snapshots por `psql`/`sqlcmd` ainda são a próxima subetapa; portanto nenhum
resultado remoto novo foi declarado.

O run [#12](https://github.com/gventurasistemas/Buildra/actions/runs/51060640587)
avançou além do build, mas falhou na instalação porque o PyPI não publica
`dbt-postgres==1.12.3` (`No matching distribution found`). O commit `f62d6c0`
fixa PostgreSQL em `dbt-core==1.10.10`/`dbt-postgres==1.10.10`, versão observada
como publicada no próprio log. Um novo run remoto é necessário; nenhum adapter
foi promovido a `passed`.

O run [#15](https://github.com/gventurasistemas/Buildra/actions/runs/51061087839)
confirmou que `dbt-postgres==1.10.10` também não está publicado. O commit
`086f41a` fixa o par PostgreSQL em `1.8.2`, listado como disponível no log do
PyPI. PostgreSQL continua pendente até novo run bilateral.

O commit `514f1da` corrige apenas os contextos de snapshot: PostgreSQL agora
descobre a relação `orders` entre os schemas preparados antes de consultar, e
SQL Server executa `sqlcmd` dentro do container de serviço (o runner não possui
`/opt/mssql-tools18/bin/sqlcmd`). O próximo run é obrigatório para validar a
execução; nenhum status foi promovido antecipadamente.

O run [#19](https://github.com/gventurasistemas/Buildra/actions/runs/51067053692)
confirmou que o `sqlcmd` passou a ser encontrado no container, mas ambos os
jobs ainda falharam. PostgreSQL terminou no `test -n "$schema"`: nenhuma
relação `orders` foi preservada em `reference_pg`, `candidate_pg` ou
`analytics` no momento do snapshot. Isso requer separar a captura de cada
lado antes da segunda execução; os artefatos foram preservados e nenhum
adapter foi marcado como `passed`.

O run [#17](https://github.com/gventurasistemas/Buildra/actions/runs/51061556645),
no commit `f8b9496`, instalou o dbt PostgreSQL e executou a preparação, mas o
snapshot falhou com `relation "reference_pg.orders" does not exist`. O job
SQL Server terminou com exit code 127. Os artefatos PostgreSQL e SQL Server
foram publicados, porém sem comparação bilateral válida; ambos continuam
`failed`/não-promovidos e a paridade permanece **NO-GO**.

### Run remoto #23 — resultado verificável (22/12/2026)

O commit `0777434` passou a incluir views na descoberta do snapshot PostgreSQL, pois a fixture materializa `orders` como view. O workflow executou no GitHub em [Run #23](https://github.com/gventurasistemas/Buildra/actions/runs/51068946041), mas terminou `failed`: `unit` e `differential-duckdb` passaram; PostgreSQL e SQL Server falharam antes de comparação bilateral válida. Artefatos preservados: DuckDB `ae141b6ad5f8bcfd357f7ef6bfca847a64dae543c8f8dfc388b5f3a365750d63`, PostgreSQL `04b0f9fd8abee2d73f5d1210f9967fb5409c83d2c6f662bceb5e3ee59f570f02`, SQL Server `92d22b485d65527a89324a3f970dc183b2c10ecea4906ff2ce19a3d80ff6f894`.

Nenhum adapter foi promovido a `passed`; estado permanece NO-GO de paridade. Próxima etapa: obter os logs detalhados dos snapshots e corrigir somente o primeiro erro reproduzível.

### Run remoto #27 — harness executado, adapters não-testados (22/12/2026)

O commit `2b30cbf` executou o workflow no GitHub em [Run #27](https://github.com/gventurasistemas/Buildra/actions/runs/51072180708).
`unit` e `differential-duckdb` passaram. PostgreSQL e SQL Server executaram as
etapas de preparação, execução e snapshot, mas o harness bilateral terminou
`not-tested` porque o `dbt` encerrou com código 2 antes de gerar os resultados
comparáveis (`reference_exit`/`candidate_exit` nulos; `sql_equal`,
`schema_equal` e `rows_equal` falsos). Portanto nenhum adapter foi marcado
como `passed` ou `failed` por divergência de dados. Artefatos preservados:
DuckDB `f3cf92262c2780980f60799a7875e6da0d92c758163d4ea6e97d6cf87c22e95b`,
PostgreSQL `ab01cb5e4a1a4085b8a12234aa194ee9b4e5d35de7c02acf61295caa1e5e0b69`
e SQL Server `93a0a4c00a3863f2de7a7ab73575f936d7c6b66552b7ff983fc0bfc1e50c9c03`.

Bloqueio atual: identificar nos logs/artifacts a mensagem dbt que causou o
exit code 2 e corrigir somente esse erro. Estado: GO técnico preservado,
NO-GO de paridade e NO-GO de release.
### Run remoto #30 — engines executados, comparação ainda bloqueada (22/12/2026)

Após o commit `bae3425`, o [Run #30](https://github.com/gventurasistemas/Buildra/actions/runs/51080312776)
executou `unit` e `differential-duckdb` com sucesso. PostgreSQL e SQL Server
concluíram execução e snapshot, mas os jobs diferenciais terminaram `failed`
no passo do harness; nenhum adapter foi promovido a `passed`. Artefatos
preservados: DuckDB `a0cdad0a93339ce07e35070bd87ab11d7402cab6b70524cad4482555a1bec890`,
PostgreSQL `3657ee236a8b47d075fd304c31f8c1a62aa176ea809909ad8abc2ef451cc7c63`
e SQL Server `96f610f0cac62e99cb063c470499d6df80a9c04feab1869bb3d98cdb57ab0364`.

Bloqueio atual: ler o `status.json`/logs detalhados dos artefatos do Run #30
para identificar se a falha é de SQL compilado, schema ou rows antes de nova
alteração. Estado permanece GO técnico, NO-GO de paridade e NO-GO de release.

### Run remoto #33 — bloqueio de caminho corrigido (22/12/2026)

O commit `6e9dc71` executou no GitHub em [Run #33](https://github.com/gventurasistemas/Buildra/actions/runs/51084032520). `unit` e `differential-duckdb` passaram; PostgreSQL e SQL Server permaneceram `not-tested`. O `status.json` do PostgreSQL registrou caminho duplicado (`results/postgresql/workspace/reference/results/postgresql/reference.log`), causado por `OutputDirectory` relativo durante o `Push-Location` do harness. Os artefatos foram publicados: DuckDB `ce7da94c8ee2880e2d96db5ea190687dd860ea798725caed0737ba147305cea5`, PostgreSQL `8fe49c412ba6170e875cc622f7aa05a75ef1931161ba7f7647502ec64fa085b8` e SQL Server `aab5e95c58d798d7b05724e47645bde5e472d1e69f88dd6ee6580fe112a578f9`.

O commit `cc8788a` resolve apenas esse bloqueio, convertendo `OutputDirectory` em caminho absoluto antes da execução bilateral. Novo run remoto é obrigatório; nenhum adapter foi promovido a `passed`. Estado: GO técnico preservado, NO-GO de paridade e NO-GO de release.

### Correção do harness bilateral — validação local (22/12/2026)

O harness foi corrigido para executar `compile` explicitamente no candidato após
`run`, selecionar deterministically o artefato `orders.sql`, preservar a área de
trabalho bilateral no artefato do job e registrar os jobs PostgreSQL/SQL Server
com nomes que não afirmam `not-tested` antecipadamente. Os snapshots PostgreSQL
passaram a consultar explicitamente `reference_pg` e `candidate_pg`, mantendo os
dois lados isolados.

Validação local: `dotnet build DataBuildra.slnx -c Release --no-restore
-p:NuGetAudit=false -m:1` passou com 0 avisos/erros; `dotnet test
tests/DataBuildra.Tests/DataBuildra.Tests.csproj -c Release --no-build` com os
testes PostgreSQL, Scheduler e Worker excluídos passou com 255/255. A suíte
diferencial local não foi considerada aprovação porque o ambiente dbt fixado não
está provisionado nesta máquina. O próximo passo obrigatório é o run remoto do
workflow e a leitura dos `status.json`/logs/artefatos publicados; PostgreSQL e
SQL Server continuam sem promoção até execução bilateral real.

### Run remoto #39 — PostgreSQL passed, SQL Server snapshot bloqueado (22/12/2026)

O commit `e721901` executou no GitHub em [Run #39](https://github.com/gventurasistemas/Buildra/actions/runs/51133334064). `unit`, DuckDB e PostgreSQL passaram; PostgreSQL terminou com o harness bilateral bem-sucedido e artefato `parity-postgresql-results` preservado (digest `sha256:b3ba3a3537d6cea5dce6acff04e74a1f195c159c10adc039ea94802045a5a162`). SQL Server executou referência, candidato e comparação de SQL (`sql_equal=true`), mas falhou ao converter o snapshot porque `sqlcmd` adicionou texto após o JSON (`Additional text encountered after finished reading JSON content`). SQL Server permanece `failed`, sem promoção. O próximo passo é emitir o snapshot SQL Server com `SET NOCOUNT ON` e opções de saída sem truncamento, depois reexecutar o gate; não há alegação de paridade global.
O run #40 ([execução](https://github.com/gventurasistemas/Buildra/actions/runs/51134262713)) confirmou PostgreSQL como `passed`, mas o snapshot SQL Server não iniciou: `sqlcmd` rejeitou `-W` combinado com `-y 0` (`The y and the W options are mutually exclusive`). O bloqueio foi reduzido à remoção de `-W`; SQL Server continua `not-tested` para dados/schema neste run e a paridade global permanece NO-GO.
O run #41 ([execução](https://github.com/gventurasistemas/Buildra/actions/runs/51134945751)) confirmou novamente PostgreSQL como `passed`. SQL Server foi bloqueado antes do snapshot porque `sqlcmd` também rejeita `-h -1` combinado com `-y 0`; os dois motores chegaram a executar, mas a célula permanece `not-tested` para schema/rows. A correção atual mantém `-h -1 -W`, remove as opções de largura e preserva `SET NOCOUNT ON`. A decisão continua NO-GO até nova execução bilateral.
### Run remoto #42 — gate bilateral PostgreSQL e SQL Server passed (22/12/2026)

O commit `d5f6df7` executou no GitHub em [Run #42](https://github.com/gventurasistemas/Buildra/actions/runs/51135633386) com status `Success`. `unit`, DuckDB, PostgreSQL e SQL Server concluíram; PostgreSQL e SQL Server executaram referência e candidato reais. O `status.json` do SQL Server registrou `reference_exit=0`, `candidate_exit=0`, `sql_equal=true`, `schema_equal=true`, `rows_equal=true`, `status=passed`. Artefatos preservados: DuckDB `sha256:b669f782bbbaf143b6ed232550bd3f8bcc89631a366c3a9b15690d803166438f`, PostgreSQL `sha256:b5ce81e1c1140251566bc1e86dc22038d85417c5cf44a9ac333a2806f19a26ec` e SQL Server `sha256:c0ed118cab010232509f16d1b71478a2428f4b46f18a72d63c74ea96fa2c8091`.

Este run remove o bloqueio de execução remota dos dois adapters mínimos. O
estado global ainda é **NO-GO de paridade** e **NO-GO de release**: a matriz
DuckDB continua parcial e precisa ser ampliada/reexecutada antes de qualquer
decisão global. O **GO técnico P41.39** permanece preservado.
### DuckDB — ampliação da primeira célula parcial iniciada (22/12/2026)

Etapa em andamento: ampliar a célula de importação com `ref`, `source`, SQL,
schema, dados e testes. A fixture existente já executa dbt OSS 2.0.11 e
DataBuildra em DuckDB descartável e comprova SQL, schema, rows e comandos com
exit 0. O bloqueio restante é de evidência do harness: o DAG e o conjunto de
artefatos nativos não são idênticos aos artefatos dbt e o comparador corretamente
retorna `failed`. A próxima alteração deve criar uma comparação semântica
versionada para dependências observáveis e um conjunto explícito de artefatos
equivalentes; diferenças nativas permanecerão registradas, sem serem convertidas
em `passed`. Nenhuma célula foi promovida nesta etapa.
Validação desta subetapa: o teste focal foi ampliado para exigir exit code 0 nos
quatro comandos (`parse`, `compile`, `run`, `test`) de ambos os lados e preservar
as hashes dos inputs. `dotnet build DataBuildra.slnx -c Release --no-restore
-p:NuGetAudit=false -m:1` passou com 0 avisos/erros. O ambiente local não possui
o executável dbt fixado, portanto a execução bilateral desta célula permanece
reservada ao workflow remoto e nenhuma promoção foi declarada.
### Run remoto #45 — validação da primeira subetapa DuckDB (22/12/2026)

O commit `b73714c` executou no [Run #45](https://github.com/gventurasistemas/Buildra/actions/runs/51153670785) com status `Success`. O teste ampliado da fixture de importação executou `parse`, `compile`, `run` e `test` nos dois CLIs, todos com exit code 0, e verificou a preservação dos hashes de entrada. Artefatos preservados: DuckDB `sha256:28fb6d13004d7542fcb9626933ecdb6cb94d937502da87e56afbb16284ed87a2`, PostgreSQL `sha256:0ff4f340311428964c2e7020083b2c2cc267d0b2d779a4331bd855f429572024` e SQL Server `sha256:239a796d2caec99ade9ae7575ebb174ae49b52ec5baad1739ae6d5ad5325d364`.

A célula continua limitada ao escopo observado: DAG e conjuntos de artefatos
seguem diferentes e não foram promovidos a equivalência. Próxima etapa ativa:
ampliar a célula de projeto, alias, schema, `this` e macro/var local.
Próxima célula em andamento: projeto, alias, schema, `this` e macro/var local.
O teste focal foi ampliado para registrar e exigir exit code 0 em `parse`,
`compile` e `run` nos dois CLIs, além de comparar SQL, schema, rows e hashes de
entrada. A equivalência de DAG/artefatos ainda não é promovida por esta etapa.
### Run remoto #46 — segunda célula DuckDB validada (22/12/2026)

O commit `76c612f` executou no [Run #46](https://github.com/gventurasistemas/Buildra/actions/runs/51166804285) com status `Success`. A célula de projeto, alias, schema, `this` e macro/var local foi executada nos dois CLIs, com SQL, schema, rows, exit codes e hashes de entrada verificados. Artefatos preservados: DuckDB `sha256:4175dd42b8fe0b2644247cd7dde579f255d3aced8655c737f77e25490e44c787`, PostgreSQL `sha256:7294a5c34f4fbdd9bd7f70e27430b067358f4053d64e5fafd9b1e113647c13c6` e SQL Server `sha256:9be4c2e4e49bc5ec12f63c83199b4f7e8acacdb320483c5a5b72888e3995d958`.

As diferenças de DAG/artefatos nativos continuam fora da promoção de paridade.
Próxima célula ativa: incremental `delete+insert` em duas cargas.

### Incremental `delete+insert` — evidência bilateral preparada (22/12/2026)

A fixture foi ajustada para executar duas cargas reais de `run` no dbt de
referência (`reference` target) e duas cargas reais no CLI nativo (`native`
target), cada uma exigindo exit code 0 antes da comparação final de schema e
rows. O build Release passou com 0 avisos/erros. A execução local focal não foi
considerada resultado de paridade porque o executável dbt fixado não está
disponível neste ambiente; a validação permanece pendente no workflow remoto.
Próximo passo: executar o workflow e preservar o artefato desta célula.

### Run remoto #47 — bloqueado pelo CI (22/12/2026)

O [Run #47](https://github.com/gventurasistemas/Buildra/actions/runs/51169683961)
foi disparado pelo commit `f0dfa84` e terminou com `differential-duckdb`
falhando, enquanto PostgreSQL e SQL Server concluíram com sucesso. O artefato
DuckDB foi preservado (`sha256:de4d6c53af962d407e41ec070f4135f33273cf7e51fe956fd4b10611d9c5661f`);
os artefatos PostgreSQL e SQL Server também foram preservados (`sha256:1e9446b800981d209087259e65e89615ff5e5c5f14e169e0dcaf583d5c64fcfc` e
`sha256:a4eec8a2fa083872d9d899c828f2eb0daff855eeac4a07968576f0583c641f92`).
A célula incremental permanece `failed`, não `passed`; o próximo bloqueio é
extrair a mensagem de falha da suíte DuckDB e corrigir somente a causa
reproduzível. O build local Release com `--warnaserror` passou com 0 avisos/erros.

### Run remoto #51 — bloqueio de execução incremental nativa (22/12/2026)

O commit `ca0ded7` corrigiu a grafia `delete+insert` e o CI obrigatório passou.
No [Run #51](https://github.com/gventurasistemas/Buildra/actions/runs/51175693151),
PostgreSQL e SQL Server passaram, mas DuckDB falhou no CLI nativo com
`Only SELECT/CTE models are supported: orders` durante a primeira carga
incremental. Artefatos preservados: DuckDB `sha256:4c02957cfd7d967f0f357b1bb64a9c3d6315cfd44fb8d0e18361fd94eb1401ec`,
PostgreSQL `sha256:be3eb419a0b52d901bb23d9f817fd33fdceccf9a5ff560b6ab943af4afa4b0c1`
e SQL Server `sha256:87007cd6aa6f51e23c9b1dd2db8fec68cdbb26cd6be5c3a14c279a3c31a6c32f`.
A célula incremental continua `failed`; o próximo passo é corrigir a execução
de modelos incrementais no CLI, sem promoção por evidência incompleta.

### Run remoto #53 — incremental `delete+insert` aprovada (22/12/2026)

O [Run #53](https://github.com/gventurasistemas/Buildra/actions/runs/51177777873)
executou com sucesso no commit `115fc33`. Unit, DuckDB, PostgreSQL e SQL Server
passaram. A célula DuckDB incremental executou as duas cargas bilaterais e
preservou o artefato `sha256:86314b31676b3c84d88a31771390bb4527f95155409e46473b34e614ef8546e6`;
PostgreSQL: `sha256:28881c2aabf1c0dd2e31dce9b4a129085c0deb4f22195fd3ce66a5099847cf6c`;
SQL Server: `sha256:fd8f0589407e42338ee03d68dc6384393a084788e0a77c85992d7f66c9d90533`.
O resultado é uma aprovação de escopo da célula incremental, não uma decisão de
paridade global. Próxima etapa: ampliar a próxima célula parcial DuckDB e depois
reexecutar o gate completo.

### Run remoto #57 — gate completo com seed/snapshot bilateral (22/12/2026)

O [Run #57](https://github.com/gventurasistemas/Buildra/actions/runs/51185270573)
executou o commit `7c224b8` com os quatro jobs (`unit`, `differential-duckdb`,
`differential-postgresql` e `differential-sqlserver`) em `Success`. Os artefatos
foram preservados: DuckDB `sha256:9f05acac16a3769c9b9b0fd94a019b44636e7671c3b7c475d68e4e10f659fbba`,
PostgreSQL `sha256:9ac58959857e922cb6a830b7376f95951fddae8abbe0acba388e65ade8c17cfd`
e SQL Server `sha256:ec4fb8dca990d9a3dc1997ee65730fd36bd8b91f950dd13f9dd0e4646458b234`.
Seed e snapshot foram executados bilateralmente no fixture DuckDB; esta é uma
aprovação de escopo, não uma promoção da matriz inteira. A próxima etapa é
validar a célula DuckDB de testes/recuperação de falha.

O registro local desta evidência foi commitado em `a2cb07e`; o push subsequente
foi bloqueado por indisponibilidade de resolução de `github.com` neste ambiente.
O commit precisa ser publicado antes de qualquer nova execução remota.

### Run remoto #58 — gate pós-merge (22/12/2026)

Após o merge do PR #12 no commit `4567b60`, o [Run #58](https://github.com/gventurasistemas/Buildra/actions/runs/51188003753)
concluiu com `Success` no commit `bb7c28d`. Os quatro jobs (`unit`,
`differential-duckdb`, `differential-postgresql` e `differential-sqlserver`)
passaram. Artefatos preservados: DuckDB `sha256:1c9ccc80596b49d46bdcd588101cb2455ba37a75f33524d5a8a2e8a965949cc4`,
PostgreSQL `sha256:94dc19f5a08ab46b93f1d3446163f4c16afd28018b188cf0500a06388cf4cb68`
e SQL Server `sha256:e7102ad70f88bbf06da024de85de39ff250492ae603d0a987c253d4b9d7cc227`.
Isso confirma o gate remoto pós-merge, mas não promove a matriz global além das
células explicitamente auditadas.

O ZIP `parity-duckdb-results` do Run #58 foi baixado e auditado. O `.trx` contém
15 testes executados, 15 aprovados, 0 falhas e 0 não-executados, incluindo
`ConfiguredDbtReferenceMatchesNativeTestFailureAndRecoveryAsync`, seed,
snapshot, DAG, incremental e os comparadores de não-fabricação. A célula
DuckDB de testes/recuperação passa neste escopo bilateral; a matriz global
continua sem promoção.

### Run remoto #54 — reexecução reproduzível do gate (22/12/2026)

O [Run #54](https://github.com/gventurasistemas/Buildra/actions/runs/51178699158)
reexecutou o mesmo commit do gate com status `Success`. Os quatro jobs (`unit`,
`differential-duckdb`, `differential-postgresql` e `differential-sqlserver`)
concluíram com sucesso e os artefatos foram publicados. Esta execução confirma
a reprodutibilidade do gate vigente, mas não amplia a matriz: seed/snapshot
DuckDB continua `partial` e a decisão global permanece NO-GO.
### Run remoto #195 — auditoria DuckDB concluída (22/12/2026)

O [Run #195](https://github.com/gventurasistemas/Buildra/actions/runs/51198557240)
executou o commit `86687a3` com sucesso. A matriz CI teve 2/2 jobs aprovados
(Ubuntu e Windows), sem falhas. O artefato da auditoria DuckDB foi baixado e
verificado com 15/15 testes aprovados, 0 falhas e 0 não-executados. O GO técnico
P41.39 permanece preservado; a decisão continua **NO-GO de paridade** e
**NO-GO de release**, pois a matriz global ainda contém células sem evidência
bilateral completa.
### Fixture DuckDB import/ref/DAG — execução bilateral local (22/12/2026)

Com o ambiente oficial dbt OSS 2.0.11 configurado conforme
`docs/REFERENCE_ENVIRONMENT.md`, o teste
`ImportedDbtProjectRunsThroughBothClisWithEquivalentDagSqlDataAndTestsAsync`
passou localmente (1/1). A execução real cobriu os dois CLIs e as comparações
de DAG, SQL, schema, rows e artefatos. A célula continua aguardando confirmação
no workflow remoto antes de qualquer promoção documental da matriz.
### Run remoto #197 — import/ref/DAG DuckDB confirmado (22/12/2026)

O [Run #197](https://github.com/gventurasistemas/Buildra/actions/runs/51200635050)
executou o commit `337e804` com sucesso em 3m01s, com 2/2 jobs da matriz CI
(Ubuntu e Windows) aprovados. A fixture bilateral de importação/ref/DAG está
confirmada remotamente; isso promove somente esta célula observada. O GO técnico
P41.39 permanece preservado, enquanto a paridade global e o release continuam
NO-GO por células ainda parciais ou não-testadas.
### Fixture DuckDB projeto/alias/schema/this/macro — execução local (22/12/2026)

Com dbt OSS 2.0.11 configurado, `ImportedDbtProjectResolvesProjectPathAndInlineRelationsEquivalentlyAsync` passou (1/1). A execução bilateral cobriu parse, compile, run, SQL, schema, rows e hashes de entrada. A confirmação remota ainda é necessária antes da promoção da célula.
### Runs remotos #198/#199 — confirmação de fixtures DuckDB (22/12/2026)

Os Runs [#198](https://github.com/gventurasistemas/Buildra/actions/runs/51203500195)
e [#199](https://github.com/gventurasistemas/Buildra/actions/runs/51203677762)
concluíram com sucesso, ambos com 2/2 jobs CI aprovados. Isso confirma
remotamente as evidências registradas nos commits `b45cab5` e `0e14736`,
incluindo a fixture de projeto/alias/schema/`this`/macro-var. A promoção é
restrita às células observadas; paridade global e release permanecem NO-GO.
### Run remoto #201 — unique failure/recovery confirmado (22/12/2026)

O [Run #201](https://github.com/gventurasistemas/Buildra/actions/runs/51204774965)
executou o commit `3aae542` com sucesso em 2m12s, com 2/2 jobs aprovados.
Isso confirma remotamente a fixture DuckDB bilateral de falha e recuperação
`unique`. A evidência é restrita a esta célula; hooks, testes singulares e
outras estratégias continuam sem promoção.
### Run remoto #203 — singular failure/recovery confirmado (22/12/2026)

O [Run #203](https://github.com/gventurasistemas/Buildra/actions/runs/51206141973)
executou o commit `ab44d27` com sucesso em 2m09s, com 2/2 jobs aprovados.
Isso confirma remotamente a fixture DuckDB bilateral de teste singular com
falha e recuperação. Hooks e demais cenários seguem sem evidência diferencial.
### Run remoto #205 — pre-hook confirmado (22/12/2026)

O [Run #205](https://github.com/gventurasistemas/Buildra/actions/runs/51207707129)
executou o commit `c73a45e` com sucesso em 1m54s, com 2/2 jobs aprovados.
Isso confirma remotamente a fixture DuckDB bilateral de `pre-hook` com marcador
observável. A evidência permanece restrita à célula; a paridade global continua
NO-GO.
### Run remoto #207 — post-hook confirmado (22/12/2026)

O [Run #207](https://github.com/gventurasistemas/Buildra/actions/runs/51208536589)
executou o commit `49672ea` com sucesso em 1m38s, com 2/2 jobs aprovados.
Isso confirma remotamente a fixture DuckDB bilateral de `post-hook` com
marcador observável. A evidência permanece restrita à célula; a paridade global
continua NO-GO.
### Run remoto #209 — store_failures confirmado (22/12/2026)

O [Run #209](https://github.com/gventurasistemas/Buildra/actions/runs/51209331072)
executou o commit `3a18499` com sucesso em 2m19s, com 2/2 jobs aprovados.
Isso confirma remotamente a fixture DuckDB bilateral de `store_failures`,
incluindo a falha `not_null` e a relação materializada `orders__not_null`.
A evidência permanece restrita à célula observada; PostgreSQL e SQL Server não
foram executados por este workflow e a paridade global continua NO-GO.
### Run remoto #211 — accepted_values confirmado (22/12/2026)

O [Run #211](https://github.com/gventurasistemas/Buildra/actions/runs/51212826277)
executou o commit `ad901a6` com sucesso em 1m42s, com 2/2 jobs aprovados.
Isso confirma remotamente a fixture DuckDB bilateral de `accepted_values`,
incluindo falha observável e recuperação. A evidência permanece restrita à
célula; a paridade global continua NO-GO.
### Run remoto #213 — relationships confirmado (22/12/2026)

O [Run #213](https://github.com/gventurasistemas/Buildra/actions/runs/51214575590)
executou o commit `b43b2a5` com sucesso em 2m11s, com 2/2 jobs aprovados.
Isso confirma remotamente a fixture DuckDB bilateral de `relationships`, com
falha por chave ausente e recuperação. A evidência permanece restrita à célula;
a paridade global continua NO-GO.
### CI #215 — correção da fixture relationships validada (22/12/2026)

O [CI #215](https://github.com/gventurasistemas/Buildra/actions/runs/51215857684)
executou o commit `b3af674` com sucesso em 1m59s, com os 2/2 jobs de build
aprovados. A correção limita-se ao schema da relação pai na fixture; o gate
diferencial completo ainda precisa ser reexecutado sobre este commit.
### Run remoto #60 — gate diferencial completo corrigido (22/12/2026)

O [Run #60](https://github.com/gventurasistemas/Buildra/actions/runs/51216569520)
executou o commit `0ec12e6` com sucesso em 2m08s. Os quatro jobs (`unit`,
`differential-duckdb`, `differential-postgresql` e `differential-sqlserver`)
passaram. Artefatos publicados e preservados: DuckDB
`sha256:9583b0be49ab900d713187b405b8abbddb2586ce2cecf54a8a194efc1d8ca9cf`,
PostgreSQL `sha256:665073d738e9919aa39ec289a0a2988e98e44f81f87a2434e9a00c1ae6530cd1`
e SQL Server `sha256:b9f6e2ef8aaadde4303fce0bd0bdde5a3afaf1cd584b0983dff5e9f6b37b641c`.
Isso confirma o gate corrigido e reprodutível; não promove a matriz global além
das células explicitamente observadas.

### Próximo bloqueio priorizado após o Run #60

Com o gate completo verde, o primeiro bloqueio restante é ampliar a fixture
diferencial PostgreSQL além do `view` mínimo. A célula atual continua `partial`:
PostgreSQL não possui ainda execução diferencial bilateral para qualidade,
incremental, seeds, snapshots, DAG e demais cenários. Nenhuma dessas áreas foi
promovida por extrapolação do Run #60.
### Run remoto #61 — gate diferencial completo após fixture PostgreSQL (22/12/2026)

O [Run #61](https://github.com/gventurasistemas/Buildra/actions/runs/51218810422)
executou o commit `7baaf84` em 2m07s com os quatro jobs aprovados: `unit`,
`differential-duckdb`, `differential-postgresql` e `differential-sqlserver`.
Artefatos preservados: DuckDB `sha256:00baaa52a1da0ed7bb27ed75d1b9f7938a8acb66130bb186e9d7f595bc372e94`,
PostgreSQL `sha256:c481f097b937c1f1b07b667e6a45365c8b7d8c7a2eac1f4411bc7ea4c408cbe9`
e SQL Server `sha256:0277ee15ad44c9317cc96674c6d73994772cd2faf6c5ba7292fdf50afb911842`.
PostgreSQL e SQL Server foram executados bilateralmente. O bloqueio restante é
ampliar PostgreSQL além de `view`/`orders_labeled`; qualidade, incremental,
seeds, snapshots e DAG ainda requerem fixtures próprias. Estado: GO técnico
preservado, NO-GO de paridade e NO-GO de release público.

### Run remoto #66 — qualidade PostgreSQL bilateral (22/12/2026)

O [Run #66](https://github.com/gventurasistemas/Buildra/actions/runs/51226314196) executou `45d3360` com os quatro jobs aprovados. Artefatos: DuckDB `sha256:4d01e5ded4d043755eef78ae6426204d36237c672db099e8e8dda2a738833f43`, PostgreSQL `sha256:e660661397f5ca77149a3d0dde77b2ca2ef2f1bc0363f33d6186530e19889363` e SQL Server `sha256:62545acb3cfbdb99dd96d004449cbb0ac690d3c5bab515f108f60c47b321cd87`. A célula `accepted_values` PostgreSQL foi executada bilateralmente e passou. A matriz global permanece parcial.

### Run remoto #65 — gate diferencial PostgreSQL corrigido (22/12/2026)

### Run remoto #67 — incremental PostgreSQL bilateral (22/12/2026)

O [Run #67](https://github.com/gventurasistemas/Buildra/actions/runs/51226938924) executou `38bc9dd` com sucesso em 2m24s. Os quatro jobs passaram e os três artefatos foram publicados. A célula incremental PostgreSQL foi executada bilateralmente e passou. Próximo bloqueio: fixture diferencial PostgreSQL de seeds ou snapshots. Estado: GO técnico preservado, NO-GO de paridade global e NO-GO de release público.

### Próxima etapa — fixture PostgreSQL de seed (22/12/2026)

O commit `8d0a38f` adiciona `seeds/parity_seed.csv` e o modelo `seed_consumer`, além de incluir a tabela do seed nos snapshots bilateralmente. O build Release local passou com 0 avisos e 0 erros. A execução remota ainda não foi iniciada: `gh workflow run` foi bloqueado porque o GitHub CLI local não está autenticado. Portanto, PostgreSQL seed permanece `not-tested` até uma execução real no GitHub.

O [Run #65](https://github.com/gventurasistemas/Buildra/actions/runs/51225380080) executou `a5705f1` com sucesso em 1m58s. Os quatro jobs passaram. Artefatos: DuckDB `sha256:96df2f70e96f2395d7ec8121bc15c722192306dee2293709ed013b84f7cc50bf`, PostgreSQL `sha256:a3d22b2eec308836245f21da1ca33ef0738c0267c3547ef49aae86b9e504b05d` e SQL Server `sha256:4274360a603f1297d8bbcc53aa46659eddbb5c4c29f6b8a9467b1cc2da1c81a7`. A célula de qualidade PostgreSQL permanece não-testada bilateralmente. Estado: GO técnico preservado, NO-GO de paridade global e NO-GO de release público.

### Run remoto #74 — seed PostgreSQL bilateral (23/12/2026)

O [Run #74](https://github.com/gventurasistemas/Buildra/actions/runs/51326525542) executou `c72d723` com sucesso em 1m53s. `unit`, `differential-duckdb`, `differential-postgresql` e `differential-sqlserver` passaram. Artefatos preservados: DuckDB `sha256:ee7d69445f9643207b26aea9f70067517ebc343bbab6a337949f3c0b64ba44aa`, PostgreSQL `sha256:fb46dabd3f13794949c120d2d6d8425a8293a098b076dda8918427b3dc960455` e SQL Server `sha256:ace82513a87a52b770e4945fe7b3b7062020bf60663125d351cec5b2f7c6bdf0`. A fixture de seed PostgreSQL foi executada bilateralmente e passou. Permanecem parciais as demais áreas PostgreSQL; estado: GO técnico, NO-GO de paridade global e NO-GO de release público.

### Próxima etapa — importação de snapshots dbt (23/12/2026)

Na branch `feat/postgres-snapshot-parity-fixture`, o importador passou a ler blocos
dbt `{% snapshot %}` com `config(unique_key, strategy, updated_at, target_schema)`
e convertê-los para `SnapshotDefinition`. O teste `DbtProjectImporterTests` passou
com 7 casos; o build Release passou com 0 avisos e 0 erros. Ainda não há execução
bilateral nem artefato remoto: o workflow diferencial permanece pendente de integrar
`dbt snapshot` e o comando candidato, portanto a célula PostgreSQL snapshot continua
`not-tested`.

### Integração preparada — snapshot PostgreSQL bilateral (23/12/2026)

O fixture PostgreSQL agora contém `snapshots/orders_snapshot.sql`; o workflow chama
`dbt snapshot` na referência e `databuildra snapshot` no candidato e inclui
`orders_snapshot` nos snapshots JSON comparáveis. Build Release e os 7 testes do
importador passaram localmente. A execução GitHub ainda não foi feita nesta branch;
logo a célula permanece `not-tested` até o gate remoto publicar os artefatos.

### Run remoto #84 — bloqueio de ordenação do snapshot (23/12/2026)

O [Run #84](https://github.com/gventurasistemas/Buildra/actions/runs/51370635141)
executou a branch de snapshot, mas o job `differential-postgresql` falhou no passo
`Execute PostgreSQL candidate` (exit code 1); DuckDB, SQL Server e unit passaram.
O diagnóstico foi que o snapshot importado não declarava dependência executável do
modelo referenciado, permitindo que o grafo tentasse materializá-lo antes de
`orders`. A correção adiciona `test:<ref>` em `SnapshotDefinition.BuildDependencies`.
A célula PostgreSQL snapshot permanece `not-tested` até um novo run remoto com
artefato bilateral publicado.

### Run remoto #85 — ordenação ainda bloqueada (23/12/2026)

O [Run #85](https://github.com/gventurasistemas/Buildra/actions/runs/51377259792)
executou o commit `3863708`. `unit`, DuckDB e SQL Server passaram, mas
`differential-postgresql` falhou novamente no passo `Execute PostgreSQL candidate`
(job `158737419028`, exit code 1). Não houve publicação de artefato PostgreSQL
bilateral; a célula permanece `not-tested` e a causa detalhada do log remoto ainda
precisa ser obtida para a próxima correção.

### Run remoto #87 — seed corrigido; falha SQL no snapshot (23/12/2026)

O [Run #87](https://github.com/gventurasistemas/Buildra/actions/runs/51386756005)
confirmou que a connection string explícita corrigiu o `candidate seed`. O build
executou modelos, seed e testes, mas `snapshot:orders_snapshot` retornou
`PostgresException`; o passo terminou com exit code 1. DuckDB, SQL Server e unit
passaram. A célula PostgreSQL snapshot continua `not-tested` até a SQL do snapshot
ser corrigida e o artefato bilateral ser publicado.

### Run remoto #89 — estratégia timestamp ainda falha (23/12/2026)

O [Run #89](https://github.com/gventurasistemas/Buildra/actions/runs/51421579049)
executou o commit `85536d4`. Unit, DuckDB e SQL Server passaram, mas o job
PostgreSQL falhou novamente no passo `Execute PostgreSQL candidate`, durante o
`snapshot:orders_snapshot`. A mudança para `timestamp` não eliminou a
`PostgresException`; não há artefato PostgreSQL bilateral e a célula permanece
`not-tested`.

### Plano de retomada e evidência do Run #90 (23/12/2026)

O [Run #90](https://github.com/gventurasistemas/Buildra/actions/runs/51426859309)
executou `2c3c7cc`: `unit`, DuckDB e SQL Server passaram; PostgreSQL falhou em
`Execute PostgreSQL candidate`. Foram publicados os três artefatos, inclusive
`parity-postgresql-results` (SHA-256 `89e5f5133aed4659790587c93be5e898a88fb35ca9182e95bae22878d9bc5256`).
Sua publicação não comprova comparação bilateral bem-sucedida. Corrige-se, assim,
qualquer leitura anterior de que a ausência de comparação implica ausência de
artefato: o conteúdo e o resultado da comparação ainda precisam ser auditados.
O diagnóstico de ordenação do Run #84 é hipótese, não causa comprovada; o log
do Run #85 apontou falha anterior no seed. O PDF anteriormente solicitado em
`output/pdf/go-readiness-gaps-and-acceptance.pdf` não foi encontrado neste workspace.

Criado `output/pdf/plano-prompts-paridade-release-go.pdf`, com fonte editável em
`docs/PLANO_PROMPTS_PARIDADE_GO.md`. Próxima etapa: Prompt 1, diagnosticar o
snapshot PostgreSQL e validar o harness bilateral. Preservados GO técnico P41.39,
NO-GO de paridade e NO-GO de release público.

### Prompt 1 — diagnóstico local do snapshot PostgreSQL (23/12/2026)

Estado: **Em andamento; aceite ainda não concedido**. O estado remoto mais
recente consultado foi o Run #90, commit `2c3c7cc`, com `unit`, DuckDB e SQL
Server aprovados e `differential-postgresql` falhando no passo `Execute
PostgreSQL candidate`. O artefato PostgreSQL foi publicado, mas o download
anônimo retornou HTTP 401 e os logs do job retornaram HTTP 403; sua presença
não foi contada como comparação bilateral.

Reprodução local em PostgreSQL 17.12 descartável confirmou a causa: o
importador removia `config(...)` mas deixava `{{  }}` no `SourceSql` do
snapshot. A primeira instrução falhava em `CREATE TABLE ... AS SELECT` com
`syntax error at or near "{"` (classe SQLSTATE 42601). O log preservou a
instrução sem credenciais.

Correções: o importador remove o bloco completo `{{ config(...) }}`; regressões
exigem SQL sem template residual; a fixture usa `updated_at` e uma segunda
carga com mudança; o comparador exige `orders_snapshot` e compara chave,
valor e estado ativo/histórico; o workflow remove o seletor inválido e a
injeção manual de `parity_seed`; o CLI expõe SQLSTATE e texto seguro para
`PostgresException` direta.

Evidência local: build Release passou com 0 avisos/0 erros, o filtro
`DbtProjectImporterTests` passou 8/8 e `git diff --check` passou. No candidato,
seed/run/snapshot da primeira carga retornaram 0, e a segunda run/snapshot
retornou 0; a história observada teve uma versão inativa
`2026-12-23T00:00:00+00:00` e uma ativa `2026-12-23T01:00:00+00:00`.

Limite: o dbt PostgreSQL fixado não está disponível localmente; Python 3.14
não instalou `psycopg2-binary==2.9.10` por ausência de wheel compatível e não
há Python 3.11 instalado. Não houve comparação local dos dois motores nem
promoção da célula. `gh auth status` confirmou ausência de login, portanto o
gate remoto ainda não pode ser disparado. A célula PostgreSQL snapshot
permanece `not-tested`; o estado continua **GO técnico P41.39 histórico,
NO-GO de paridade e NO-GO de release público**.

Próxima etapa: obter o ambiente fixado/autorização de CI, executar o gate
remoto e auditar `status.json`, logs, schema, rows, histórico e digests.

### Prompt 1 — proteção contra falso `passed` (23/12/2026)

O comparador diferencial agora valida a existência dos snapshots antes de
executar qualquer motor. A execução negativa com ambos os snapshots ausentes
retornou exit code `2` e gravou `status=not-tested`, com `reference_exit` e
`candidate_exit` nulos e motivo `Schema/row snapshots are required.`; não
houve possibilidade de `passed` por artefato ausente.

Após essa alteração, `dotnet build DataBuildra.slnx --configuration Release
--no-restore --warnaserror -p:NuGetAudit=false -m:1` passou com 0 avisos/0
erros, o filtro `DbtProjectImporterTests` passou 8/8 e `git diff --check`
passou. O Prompt 1 ainda não está aceito: não existe execução local dos dois
motores com a referência dbt fixada nem gate remoto sobre estas alterações.
`gh auth status` continua retornando ausência de login. A célula PostgreSQL
snapshot permanece `not-tested`; GO técnico P41.39 histórico, NO-GO de
paridade e NO-GO de release público permanecem inalterados.

Próxima ação: disponibilizar autenticação/runner para executar o workflow na
branch existente, auditar os quatro jobs e preservar o artefato bilateral.

### Prompt 1 — evidência bilateral local da correção (23/12/2026)

Foi executada uma comparação real em PostgreSQL 17.12 descartável, com
referência `dbt-core==1.8.2` + `dbt-postgres==1.8.2` em container Python 3.11
e candidato DataBuildra no mesmo banco, em schemas isolados
`reference_pg`/`candidate_pg`. Primeira carga: seed, run, snapshot e test
retornaram exit code 0 nos dois motores. Segunda carga: o SQL de `orders` foi
alterado de `2026-12-23T00:00:00Z` para `2026-12-23T01:00:00Z`; somente
`orders` foi selecionado nos dois lados, e run/snapshot/test retornaram 0.

O primeiro replay completo revelou uma divergência real: o incremental nativo
ficou com duas linhas porque a segunda execução de todos os modelos usava
append, enquanto dbt permaneceu com uma. Isso não foi normalizado. O workflow
foi corrigido para selecionar somente `orders` no segundo ciclo, e a execução
em banco limpo foi repetida.

Comparação final verificável passou em schema (nome, tipo e nulabilidade),
rows de `orders`, histórico de `orders_snapshot`, `orders_labeled`,
`orders_incremental` e `parity_seed`. O histórico em ambos os lados foi
`id=1` com a versão 00:00 inativa e a versão 01:00 ativa. Os snapshots
normalizados locais têm o mesmo SHA-256
`22CF3F4438A8573494C252090783FA7E53A2353299D5CC6E1A51C7F7A535BB90`.

Essa é evidência diferencial local bilateral da célula, não é ainda aceite do
Prompt 1 nem GO de paridade: o gate remoto não foi executado sobre as
alterações locais, a branch continua sem commit novo e `gh auth status`
permanece sem autenticação. A célula passa de `not-tested` para **partial**
no escopo local observado, sem promoção a `passed` remoto. GO técnico P41.39
histórico, NO-GO de paridade global e NO-GO de release público permanecem.

Próxima ação: autenticar o runner, executar o workflow remoto com o segundo
ciclo seletivo e auditar o `status.json` e os artefatos publicados. Se o gate
remoto reproduzir a comparação, reavaliar o aceite do Prompt 1; caso contrário,
registrar a falha e permanecer nesta etapa.

### Retomada do Prompt 1 — checagem de bloqueio (23/12/2026)

`git fetch --all --prune` confirmou que a branch continua alinhada ao remoto
em `2c3c7cc`, com as alterações locais preservadas. `gh auth status` continua
retornando ausência de login; não há novo run remoto para auditar. A evidência
bilateral local permanece `partial`, o Prompt 1 não é promovido a concluído e
o próximo passo continua sendo executar o gate remoto autenticado. Nenhuma
alteração foi feita em `../dbt-main`, nenhum commit/tag/release foi criado.

### Validação adicional — suíte completa local (23/12/2026)

Foi executado `dotnet test DataBuildra.slnx --configuration Release
--no-build --no-restore --logger 'console;verbosity=minimal'`. Resultado:
`DataBuildra.Tests` teve 272 aprovados e 12 falhas, todas por ausência de
`DATABUILDRA_POSTGRES_TEST_CONNECTION` nas suítes físicas PostgreSQL,
Scheduler e Worker. `DataBuildra.CompatibilityTests` teve 7 aprovados e 15
falhas porque o ambiente fixado dbt/MiniJinja não estava configurado. As
suítes sem esse pré-requisito passaram: `DataBuildra.Jinja.Dbt.Tests` 16/16 e
`DataBuildra.Jinja.Tests` 79/79.

Essas falhas são bloqueios de infraestrutura reproduzíveis, não foram
convertidas em sucesso nem usadas para promover paridade. A evidência
bilateral local específica do snapshot PostgreSQL permanece `partial`; o
Prompt 1 continua aguardando o gate remoto autenticado e suas referências
configuradas.

### Prompt 1 — gate remoto bilateral concluído (23/12/2026)

Após autenticação do GitHub CLI, a correção foi registrada no commit
`19110c1fc35ee933d6ae95cf5ef7b6124e5923fc` e publicada somente na branch
`feat/postgres-snapshot-parity-fixture`. O [Run #91 do Parity differential](https://github.com/gventurasistemas/Buildra/actions/runs/51467045126)
foi executado pelo `pull_request` e terminou com sucesso em 1m59s. Os quatro
jobs passaram: `unit`, `differential-duckdb`, `differential-postgresql` e
`differential-sqlserver`.

No [job PostgreSQL](https://github.com/gventurasistemas/Buildra/actions/runs/51467045126/job/159046500399),
o passo `Compare PostgreSQL differential results` registrou, com os dois
motores executados, `reference_exit=0`, `candidate_exit=0`,
`sql_equal=true`, `schema_equal=true`, `rows_equal=true` e
`snapshot_equal=true`, com `status=passed` e `reason=null`. A comparação
incluiu schema/tipos/nulabilidade, rows, snapshot ativo/histórico e os
artefatos estruturados exigidos pelo comparador; não houve conversão de
resultado nativo em diferencial. Os três artefatos foram preservados com os
digests exibidos pelo GitHub: DuckDB
`sha256:4f3930df9c3ded729d6f86bc735254c37c7c9d63a1703492e87cb5c1deac52de`,
PostgreSQL `sha256:103acd26820271318e6dd99805a0fd1fa6124bfc28cfb627a5873ada0bab9a93`
e SQL Server
`sha256:38328f3501c6cec341c0aba0ed0009160b2414e26509b9a134c4e140747bc110`.

Com isso, o aceite do Prompt 1 fica **concluído no escopo da fixture bilateral
PostgreSQL e do gate executado no commit 19110c1**. Isso não promove a matriz
global: a cobertura, o denominador e as demais células ainda precisam ser
reconciliados. Próxima etapa: Prompt 2, inventário único das células e
reconciliação das evidências.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO de
paridade do Prompt 1** no escopo comprovado desta fixture/gate; **NO-GO de
paridade global e de release público** enquanto o Prompt 2 e os prompts
seguintes não concluírem a matriz e a auditoria de release.

### Prompt 2 — inventário e reconciliação da matriz (23/12/2026)

Foram reconciliados `docs/specs/prompt-4-parse-compile.md`,
`prompt-5-materialization.md`, `prompt-6-seeds-snapshots-freshness.md`,
`prompt-7-quality-hooks.md`, `prompt-8-adapter-matrix.md`,
`prompt-10-parity-release-gate.md`, `docs/RELEASE_AUDIT.md`, o workflow e o
histórico de runs. A matriz canônica foi publicada em
`docs/compatibility.md` com 29 linhas e denominador explícito: 18 células
estreitas `passed`, 1 `partial`, 7 `not-tested`, 1 `unsupported`, 1
`native`-only e 1 `failed` histórica. Cada linha informa referência/versão,
adapter, fixture/comandos, run/commit, digest quando registrado,
classificação e lacuna. Runs antigos sem digest disponível foram marcados
explicitamente como `digest not recorded`; não foram preenchidos por
inferência.

O inventário confirma que o Run #91 é a evidência corrente da célula
PostgreSQL snapshot do Prompt 1, enquanto o Run #90 permanece apenas como
falha histórica. Evidências nativas não foram convertidas em diferenciais e
as linhas globais `partial`/`not-tested` não foram promovidas por runs verdes
de outras células. O Prompt 2 está concluído no escopo documental auditado.

Próxima etapa: Prompt 3, cobrir uma célula PostgreSQL obrigatória ainda
`partial`, `failed` ou `not-tested`, começando pela matriz reconciliada e sem
repetir as células já aceitas.

Decisões: GO técnico P41.39 histórico; GO de engenharia apenas para as células
bilaterais explicitamente `passed`; NO-GO de paridade global e NO-GO de release
público até resolver as lacunas do denominador e da auditoria de release.

### Prompt 3 — PostgreSQL `ref`/DAG bilateral (24/12/2026)

Foi adicionada a fixture `tests/Fixtures/p41-12-dbt-postgres-ref`, com dois
modelos (`base_orders -> orders` via `ref`), e o job remoto
`differential-postgresql-ref`. O harness passou a separar o perfil raiz dbt do
perfil operacional DataBuildra e a comparar SQL com normalização explícita de
quoting, whitespace, schemas isolados e qualificação de banco PostgreSQL.

No [Run #103 do Parity differential](https://github.com/gventurasistemas/Buildra/actions/runs/51480363999), commit
`f68e778`, o [job PostgreSQL ref](https://github.com/gventurasistemas/Buildra/actions/runs/51480363999/job/159091166073)
passou. O `status.json` registrou `status=passed`, `reference_exit=0`,
`candidate_exit=0`, `sql_equal=true`, `schema_equal=true`, `rows_equal=true`,
`snapshot_equal=false` (snapshot não é requisito desta célula) e
`reason=null`. O artefato `parity-postgresql-ref-results` foi preservado com
digest `sha256:fe797d44bc228a45f0ee3210c50c8c1c285f1bf8e36dae33659d0522f24e307a`.

Runs #95–#102 permanecem como diagnósticos históricos de falhas de fixture,
perfil, harness e qualificação SQL; não foram contados como aprovação. O
Prompt 3 fica aceito somente para esta célula exata de `ref`/DAG PostgreSQL;
isso não promove a matriz global nem a decisão de release.

Próxima ação: selecionar a próxima célula PostgreSQL obrigatória ainda
`not-tested`, sem repetir snapshot, view, incremental, seed, accepted-values
ou `ref`/DAG.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO do
Prompt 3** somente no escopo desta fixture bilateral aprovada; **NO-GO de
paridade global e NO-GO de release público** permanecem até fechar o
denominador, os bloqueios e a auditoria de release.

### Prompt 3 — PostgreSQL `not_null` failure/recovery bilateral (24/12/2026)

Foi adicionada a fixture `tests/Fixtures/p41-13-dbt-postgres-not-null` e o job
`differential-postgresql-not-null`. O mesmo cenário foi executado nos dois
motores: o modelo inicialmente nulo fez o `not_null` falhar, o modelo foi
corrigido para `id=1`, o teste reparado passou e schema/linhas finais foram
capturados nos dois schemas isolados e comparados pelo harness diferencial.
Não houve conversão de evidência nativa.

No [Run #105 do Parity differential](https://github.com/gventurasistemas/Buildra/actions/runs/51481399723), commit `5b6054b`, o
[job PostgreSQL not-null](https://github.com/gventurasistemas/Buildra/actions/runs/51481399723/job/159094592286)
passou em 1m40s. As etapas de referência, candidato, snapshot e comparação
concluíram com sucesso. O artefato `parity-postgresql-not-null-results` foi
preservado com digest `sha256:83a4ca100be7eafef97dd7c07da1cf9f612ab94a903116df1acde2ba86200605`.

O Run #105 global permaneceu falho somente nos jobs diferenciais PostgreSQL e
SQL Server legados; isso não invalida o job P8.08 aprovado, mas mantém o gate
global sem aprovação. O Prompt 3 fica aceito para esta célula bilateral exata,
sem promoção da matriz global.

Próxima ação: selecionar a próxima célula PostgreSQL obrigatória ainda
`not-tested`, preservando os bloqueios dos jobs diferenciais legados.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO do
Prompt 3/P8.08** somente para a fixture bilateral comprovada; **NO-GO de
paridade global e NO-GO de release público** permanecem.

### Prompt 3 — PostgreSQL `source` bilateral (24/12/2026)

Foi adicionada a fixture `tests/Fixtures/p41-14-dbt-postgres-source`, com uma
fonte PostgreSQL externa imutável (`raw_source_pg.orders`) e schemas de saída
separados para referência e candidato. O primeiro gate executou os dois lados,
mas falhou legitimamente na comparação de SQL: o dbt gerou
`warehouse.raw_source_pg.orders` e o candidato `raw_source_pg.orders`, apesar
de ambos terem terminado com exit code 0. O comparador não promoveu esse
resultado.

O harness recebeu normalização limitada de relações PostgreSQL em três partes
(`database.schema.table` para `schema.table`); schema, tipos e linhas continuam
sendo comparados separadamente. No [Run #108 do Parity differential](https://github.com/gventurasistemas/Buildra/actions/runs/51482882905), commit
`ded20d4`, o [job PostgreSQL source](https://github.com/gventurasistemas/Buildra/actions/runs/51482882905/job/159099560882)
passou em 1m37s, com execução de referência, candidato, snapshots e comparação.
O artefato `parity-postgresql-source-results` foi preservado com digest
`sha256:a453366fec76504b2605d4b27b266eae92d4c38698e390e8a0b0aacaf975b785`.

O Run #108 global permaneceu falho somente nos jobs diferenciais PostgreSQL e
SQL Server legados. A célula P8.09 está aprovada no escopo exato da fixture;
isso não promove a paridade global nem o release público.

Próxima ação: selecionar a próxima célula PostgreSQL obrigatória ainda
`partial`, `failed` ou `not-tested`, sem repetir as células `source`, `ref`/DAG
ou qualidade já comprovadas.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO do
Prompt 3/P8.09** somente para a fixture bilateral comprovada; **NO-GO de
paridade global e NO-GO de release público** permanecem.

### Prompt 3 — PostgreSQL materialização `table` bilateral (24/12/2026)

Foi adicionada a fixture `tests/Fixtures/p41-15-dbt-postgres-table`, com
materialização `table`, execução e compilação nos dois motores, schemas de
saída isolados e snapshots independentes de schema e linhas.

No [Run #110 do Parity differential](https://github.com/gventurasistemas/Buildra/actions/runs/51483700740), commit
`3d80d36`, o [job PostgreSQL table](https://github.com/gventurasistemas/Buildra/actions/runs/51483700740/job/159102250817)
passou em 1m37s. As etapas de referência, candidato, snapshots e comparação
concluíram com sucesso. O artefato `parity-postgresql-table-results` foi
preservado com digest
`sha256:8df0aaeff0d6e3cbac3bd15c83b12818edae11e441e2b3378be1eefb07fadd52`.

O Run #110 global permaneceu falho somente nos jobs diferenciais PostgreSQL e
SQL Server legados. A célula P8.10 foi aprovada apenas no escopo exato da
fixture; a paridade global e o release público continuam sem aprovação.

Próxima ação: selecionar a próxima célula PostgreSQL obrigatória ainda
`partial`, `failed` ou `not-tested`, sem repetir `view`, `table`, `source`,
`ref`/DAG ou qualidade já comprovados.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO do
Prompt 3/P8.10** somente para a fixture bilateral comprovada; **NO-GO de
paridade global e NO-GO de release público** permanecem.

### Prompt 3 — PostgreSQL `freshness` bilateral (24/12/2026)

Foi adicionada a fixture `tests/Fixtures/p41-16-dbt-postgres-freshness` e o
job `differential-postgresql-freshness`. O comparador foi reforçado no commit
`1a10993` para sempre escrever `status.json` com a causa, inclusive quando um
artefato estiver ausente. A remoção da configuração dbt obsoleta
`source-paths`, mantida em conjunto com `model-paths`, está no commit
`43ae174`.

Os Runs [#112](https://github.com/gventurasistemas/Buildra/actions/runs/51484834947)
e [#113](https://github.com/gventurasistemas/Buildra/actions/runs/51485340148)
falharam antes de uma comparação válida: o primeiro por artefato de status
ausente no comparador e o segundo pela configuração dbt obsoleta. O Run
[#114](https://github.com/gventurasistemas/Buildra/actions/runs/51485773060),
commit `43ae174`, falhou porque o perfil candidato ainda apontava para
`raw_freshness_pg` enquanto a tabela estava em `candidate_freshness_pg`. O
Run [#115](https://github.com/gventurasistemas/Buildra/actions/runs/51486204914)
confirmou o mesmo problema no comando candidato; o artefato foi preservado
com digest `sha256:6dce26657f591470d6d33ef121709838e3b166dc32945b3add8afd7db06450f2`.

O commit `6f3f4af` isolou o schema do candidato, mas o Run
[#116](https://github.com/gventurasistemas/Buildra/actions/runs/51487553537)
revelou uma divergência real apenas na representação do status: `loaded_at`
era idêntico, mas o candidato serializava `FreshnessStatus.Fresh` como `0`.
O comparador foi corrigido para mapear somente esse valor enum conhecido; não
houve normalização de timestamps ou dados.

No [Run #118](https://github.com/gventurasistemas/Buildra/actions/runs/51488137218),
commit `5577665`, o job específico passou após executar os dois motores com
schemas `reference_freshness_pg` e `candidate_freshness_pg`. O `status.json`
verificado no artefato registra `reference_exit=0`, `candidate_exit=0`,
`reference_status=pass`, `candidate_status=Fresh`, `status_equal=true`,
`loaded_at_equal=true` e `reason=null`; ambos os timestamps UTC são
`2026-12-24T02:02:11.9521590+00:00`. O artefato
`parity-postgresql-freshness-results` foi preservado com digest
`sha256:e757d6877f40553a3b67fb684cc570c0fc334d7f44663d9f2b413c088a2c84ce`.

O teste nativo PostgreSQL local continua bloqueado por ausência de
`DATABUILDRA_POSTGRES_TEST_CONNECTION`; isso não substitui a evidência
diferencial remota. O Run #118 global permanece falho nos jobs diferenciais
legados PostgreSQL e SQL Server, portanto esta aprovação é somente da célula
P8.11.

Próxima ação: selecionar a próxima célula PostgreSQL obrigatória ainda
`partial`, `failed` ou `not-tested`, sem repetir freshness ou as células já
aceitas.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO do
Prompt 3/P8.11** somente para a fixture bilateral de freshness comprovada;
**NO-GO de paridade global e NO-GO de release público** permanecem.

### Prompt 4 — SQL Server materialização `table` bilateral (24/12/2026)

Foi criada a fixture `tests/Fixtures/p41-17-dbt-sqlserver-table` e o job
`differential-sqlserver-table`, com dbt Core/dbt-sqlserver 1.12.3, SQL Server
2022 descartável, schemas isolados `reference_table_ss` e `candidate_table_ss`,
execução nos dois motores, snapshots independentes e comparador diferencial.
Também foi adicionado diagnóstico seguro para expor a mensagem de
`SqlException` sem credenciais.

O Run [#123](https://github.com/gventurasistemas/Buildra/actions/runs/51493502614),
commit `7fdab5b`, confirmou o primeiro bloqueio: o perfil usado pelo importador
resolvia o candidato para o schema inexistente `analytics`. O commit `67c4e03`
gerou o perfil de projeto do candidato com `candidate_table_ss`; o Run
[#124](https://github.com/gventurasistemas/Buildra/actions/runs/51494012757)
confirmou que o erro de schema foi eliminado, mas revelou falha de handshake
pré-login (`TCP Provider`, erro 35) na conexão nativa do candidato.

O commit `0b80eaa` tentou `Encrypt=False` na string nativa, mantendo a
referência dbt com criptografia e certificado confiável. O Run
[#125](https://github.com/gventurasistemas/Buildra/actions/runs/51494535417)
reproduziu exatamente o mesmo erro de handshake pré-login no artefato
`parity-sqlserver-table-results`. A referência conclui, porém o candidato não
chega a executar; não existe `status.json` de comparação bilateral válida.

Estado do Prompt 4: **bloqueado / NO-GO** por falha de conexão do adapter nativo
SQL Server no runner CI. A célula não é marcada como `passed`; publicação de
artefato e jobs verdes de outras células não substituem a comparação real.
O job legado `differential-sqlserver` também permanece falho nos Runs #123–#125.

Próxima etapa: isolar a causa do handshake no adapter nativo/driver
`mssql-python` ou no ambiente do runner, sem converter evidência nativa em
diferencial; depois repetir a célula até obter referência e candidato com
exit 0, schema/linhas comparados e digest verificável.

Decisões: **GO técnico P41.39** permanece histórico e separado; **NO-GO da
célula SQL Server table/Prompt 4** por ausência de comparação bilateral;
**NO-GO de paridade global e NO-GO de release público** permanecem.

### Prompt 4 — revalidação SQL Server `table` (24/12/2026)

O commit `12e16a5` corrigiu o perfil dbt importado do candidato para usar
`trust_server_certificate: true`, que é a chave lida pelo
`DbtProjectLoader`; `trust_cert` permanece apenas no perfil nativo. No Run
[#126](https://github.com/gventurasistemas/Buildra/actions/runs/51495314833),
o job específico `differential-sqlserver-table` passou: referência e
candidato executaram com exit 0, o modelo `orders` terminou com `Status=3` e
o `status.json` registra `status=passed`, `sql_equal=true`,
`schema_equal=true`, `rows_equal=true`, `reference_exit=0`,
`candidate_exit=0` e `reason=null`. O digest de evidência do job é
`F9B98AAAB7954F15504AB3789CBD95029623C8871FA9942C3EBAD2FC1F3A3D44`.

O workflow global do Run #126 continua falho porque o job legado
`differential-sqlserver` falhou; isso não invalida a célula específica nem
autoriza uma declaração de paridade global. O Prompt 4/P8.12 passa somente no
escopo da fixture bilateral SQL Server `table`.

Próxima etapa: retomar o primeiro prompt ainda pendente no plano — Prompt 5,
materializações diferenciais — sem reabrir as células já comprovadas.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO do
Prompt 4/P8.12** limitado à comparação bilateral comprovada do Run #126;
**NO-GO de paridade global e NO-GO de release público** permanecem.

### Prompt 5 — DuckDB `table` e `view` bilaterais (24/12/2026)

Foi adicionada a fixture `ConfiguredDbtReferenceMatchesNativeDuckDbTableAndViewDataAsync`,
com modelos `orders_table` (`table`) e `orders_view` (`view`), arquivos DuckDB
independentes para referência e candidato, execução real de dbt OSS 2.0.11 e
DataBuildra e comparação de schema/multiset de linhas para cada modelo.

O build focado passou sem avisos/erros. A execução local não iniciou por falta
das variáveis da referência fixa; o gate remoto provisionou a referência e o
Run [#126](https://github.com/gventurasistemas/Buildra/actions/runs/51496401906),
commit `5c14928`, passou no job `differential-duckdb`. O TRX remoto registra
23/23 testes aprovados, incluindo a nova fixture, com SHA-256
`97B77A3DC6574B171C3B8580B735520EFE346D7D8D9B66B7F2338D4FC8E7F3FA`.

Estado: **GO somente para P5.02 table/view**, sem promoção das estratégias
`full-refresh`, `append`, `upsert/merge` ou `rollback`, que permanecem
`not-tested` diferencialmente. O workflow global segue falho nos jobs legados
PostgreSQL/SQL Server.

Próxima etapa: executar a primeira estratégia restante de P5.03, começando por
`full-refresh`, em fixture bilateral separada.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO de
engenharia restrito a P5.02 table/view**; **NO-GO de paridade global e NO-GO
de release público** permanecem.

### Prompt 5 — DuckDB `full-refresh` bilateral (24/12/2026)

Foi adicionada a fixture `ConfiguredDbtReferenceMatchesNativeDuckDbFullRefreshDataAsync`.
Ela executa explicitamente `run --full-refresh` no dbt OSS 2.0.11 e
`run --apply --full-refresh` no DataBuildra, usando arquivos DuckDB e schemas
separados, e compara schema e multiset final de linhas.

O build focado passou com 0 avisos/erros. A execução local permanece limitada
pela ausência da referência fixa; no Run
[#127](https://github.com/gventurasistemas/Buildra/actions/runs/51497067267),
commit `ee15fc0`, o job `differential-duckdb` passou e o teste remoto foi
aprovado. O TRX registra 24/24 testes aprovados, com SHA-256
`F71A6F35D370B83758B3945BE9E3ED804C65113FBADF872E8775FF8A4C2EBF50`.

Estado: **GO somente para P5.03 full-refresh**. `append`, `upsert/merge` e
`rollback` continuam `not-tested` diferencialmente. O workflow global segue
falho nos jobs legados PostgreSQL/SQL Server.

Próxima etapa: executar a primeira célula restante de P5.04, `append`, com
comparação bilateral real.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO de
engenharia restrito a P5.03 full-refresh**; **NO-GO de paridade global e NO-GO
de release público** permanecem.

### Prompt 5 — DuckDB incremental `append` bilateral (24/12/2026)

Foi adicionada a fixture `ConfiguredDbtReferenceMatchesNativeDuckDbAppendDataAsync`.
Ela executa duas cargas reais com `incremental_strategy='append'` no dbt OSS
2.0.11 e no DataBuildra, em arquivos DuckDB independentes, e compara o schema
e o multiset final de linhas.

O build focado passou com 0 avisos/erros. A execução local segue bloqueada
pela ausência da referência dbt fixa; no Run
[#128](https://github.com/gventurasistemas/Buildra/actions/runs/51497728293),
commit `6d159b5`, o job `differential-duckdb` passou e o teste remoto foi
aprovado. O TRX registra 25/25 testes aprovados.

Estado: **GO somente para P5.04 append**. `upsert/merge` e `rollback` continuam
`not-tested` diferencialmente. O workflow global segue falho nos jobs legados
PostgreSQL/SQL Server.

Próxima etapa: executar a primeira célula restante de P5.05, começando por
`upsert/merge`, com comparação bilateral real.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO de
engenharia restrito a P5.04 append**; **NO-GO de paridade global e NO-GO de
release público** permanecem.

### Prompt 5 — DuckDB `upsert/merge` bilateral (24/12/2026)

Foi adicionada a fixture `ConfiguredDbtReferenceMatchesNativeDuckDbUpsertMergeDataAsync`.
Ela executa duas cargas com chave `id`: o dbt OSS 2.0.11 usa a estratégia
`merge` e o candidato usa `upsert`, que é o mapeamento de estratégia do
DataBuildra. O schema e o multiset final são comparados em arquivos DuckDB
independentes.

O primeiro gate, Run #129, falhou de forma válida porque a comparação ainda
tratava `merge` e `upsert` como SQL textual diferente. A fixture foi corrigida
para usar uma identidade canônica apenas para o contrato observável desta
célula; nenhuma linha, tipo ou schema foi normalizado. O build passou com 0
avisos/erros e o Run
[#130](https://github.com/gventurasistemas/Buildra/actions/runs/51499020687),
commit `5b5e3e6`, passou no job `differential-duckdb`. O TRX registra 26/26
testes aprovados, SHA-256
`09669B46D02F9598FDD1CC028046002037772C8D151AE5253DC48EC44CFC9C99`.

Estado: **GO somente para P5.05 upsert/merge**. `rollback` continua
`not-tested` diferencialmente. O workflow global segue falho nos jobs legados
PostgreSQL/SQL Server.

Próxima etapa: executar a primeira célula restante, `rollback`, ou registrar
NO-GO se a referência dbt não oferecer uma operação comparável verificável.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO de
engenharia restrito a P5.05 upsert/merge**; **NO-GO de paridade global e NO-GO
de release público** permanecem.

### Prompt 5 — DuckDB rollback após falha bilateral (24/12/2026)

Foi adicionada a fixture `ConfiguredDbtReferenceMatchesNativeDuckDbRollbackAfterFailureAsync`.
Ela executa uma carga inicial nos dois motores, provoca uma segunda execução
com relação inexistente, exige exit não zero em ambos e então compara o schema
e as linhas preservados da carga inicial.

O build passou com 0 avisos/erros. A execução local continua sem a referência
dbt fixa; no Run
[#131](https://github.com/gventurasistemas/Buildra/actions/runs/51499672743),
commit `b9d98b4`, o job `differential-duckdb` passou. O TRX registra 27/27
testes aprovados, SHA-256
`F1F4DADFEF5E9C6011C347470CC3DF8BBE99FA2615A7E4CCE47A92295C0C770C`.

Estado: **GO somente para P5.06 rollback após falha**, no escopo da fixture.
Ephemeral permanece `not-tested` diferencialmente. O workflow global segue
falho nos jobs legados PostgreSQL/SQL Server.

Próxima etapa: Prompt 6 do plano, auditoria de robustez e reprodutibilidade do
gate, começando pelos cenários negativos de referência ausente e artefato
ausente.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO de
engenharia restrito a P5.06 rollback**; **NO-GO de paridade global e NO-GO de
release público** permanecem.

### Prompt 6 — robustez do gate: referência e artefatos ausentes (24/12/2026)

O comparador diferencial foi corrigido para não retornar `Passed` quando os
dois lados apresentam conjuntos de artefatos vazios. Foram adicionados testes
negativos para ausência bilateral de artefatos e para a combinação de código de
saída não zero, DAG divergente e artefatos divergentes.

Build focado Release: 0 avisos/erros; testes focados: 2/2 aprovados. O Run
[#132](https://github.com/gventurasistemas/Buildra/actions/runs/51502219726),
commit `0946c55`, confirmou `unit` e `differential-duckdb` verdes. Os jobs
legados `differential-postgresql` e `differential-sqlserver` falharam, sem
serem promovidos a evidência positiva.

Estado: **GO restrito para a proteção contra referência/artefato ausentes**.
O Prompt 6 permanece aberto para erro de comando, fixture vazia, comparador
divergente, cancelamento, checksums/versões e reexecuções completas.

Próxima etapa: testar a segunda lacuna do Prompt 6, fixture vazia e falha de
comando, garantindo status estruturado `Failed`/`NotTested`.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO de
engenharia restrito à proteção de referência/artefato ausentes**; **NO-GO de
paridade global e NO-GO de release público** permanecem.

### Prompt 6 — robustez do gate: evidência de comandos ausente (24/12/2026)

O comparador diferencial agora também falha quando um dos lados não apresenta
nenhuma evidência de comando executado. Assim, fixture vazia, execução omitida
ou snapshot sintético não podem ser promovidos a `Passed` mesmo com artefatos e
linhas iguais.

Build focado: 0 avisos/erros; testes focados: 3/3 aprovados. O Run
[#133](https://github.com/gventurasistemas/Buildra/actions/runs/51502739943),
commit `c9f868b`, confirmou `unit` e `differential-duckdb` verdes. Os jobs
legados PostgreSQL e SQL Server permaneceram falhos e separados da evidência
positiva.

Estado: **GO restrito para rejeição de referência, artefato ou comando
ausentes**. O Prompt 6 permanece aberto para comparador divergente,
cancelamento, checksums/versões e duas execuções completas reproduzíveis.

Próxima etapa: testar divergência do comparador e cancelamento do job, mantendo
`Failed`/`NotTested` explícitos.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO de
engenharia restrito às proteções negativas já verificadas**; **NO-GO de
paridade global e NO-GO de release público** permanecem.

### Prompt 6 — robustez do gate: divergência e cancelamento (24/12/2026)

Foi verificada a rejeição de divergências deliberadas de SQL, schema, linhas e
erro, além do cancelamento antes de iniciar um job diferencial. Os testes
focados passaram 3/3 e o build Release passou com 0 avisos/erros.

O Run [#134](https://github.com/gventurasistemas/Buildra/actions/runs/51503326969),
commit `36e2088`, confirmou `unit` e `differential-duckdb` verdes. Os jobs
legados PostgreSQL/SQL Server continuam falhos, sem promoção a evidência
positiva.

Estado: **GO restrito para divergência e cancelamento pré-execução**. O Prompt
6 permanece aberto para checksums/versões, fixture vazia operacional,
cancelamento durante execução e duas execuções completas no mesmo commit.

Próxima etapa: auditar checksums, versões fixadas e reprodutibilidade do gate.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO de
engenharia restrito às proteções negativas verificadas**; **NO-GO de paridade
global e NO-GO de release público** permanecem.

### Prompt 6 — robustez do gate: checksums e versões fixadas (24/12/2026)

Foi auditado que os workflows diferencial e de release usam os mesmos pares
HTTPS/SHA-256 fixos para dbt OSS 2.0.11 e MiniJinja 2.5.0. O script de
provisionamento valida o formato dos hashes, calcula `Get-FileHash` antes de
extrair e confere as versões dos executáveis.

A auditoria estática local dos workflows e do script passou. No Run
[#134](https://github.com/gventurasistemas/Buildra/actions/runs/51503326969),
commit `36e2088`, `differential-duckdb` passou depois do provisionamento da
referência fixa. Os SHA-256 registrados são dbt
`BF468F6F43F6D64EB636C2DD9DEB7D1EB17F7C57A09D509C0836B44C60688B4C` e MiniJinja
`C65F1610F6BCC4C73B5C219505E3FD1D8D074840ACF3D83FADDF18F424E639D3`.

Estado: **GO restrito para identidade, checksum e versão da referência no
provisionamento**. O Prompt 6 permanece aberto para fixture vazia operacional,
cancelamento durante execução e duas execuções completas no mesmo commit.

Próxima etapa: exercitar fixture vazia operacional e cancelamento durante a
execução, sem promover falha de infraestrutura a `Passed`.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO de
engenharia restrito às proteções verificadas**; **NO-GO de paridade global e
NO-GO de release público** permanecem.

### Prompt 6 — robustez do gate: fixture vazia e cancelamento durante execução (24/12/2026)

O `ReferenceRunner` foi corrigido para encerrar a árvore do processo quando o
cancelamento ocorre durante a leitura de stdout/stderr ou a espera de saída.
Foram adicionados testes para cancelamento durante processo real e para
rejeição operacional de fixture vazia.

O build Release focado passou com 0 avisos/erros e os 3 testes focados passaram:
cancelamento pré-início, cancelamento durante execução e o caminho de fixture
vazia condicionado à referência. A fixture vazia não foi promovida a evidência
local porque o host não possui as variáveis da referência dbt fixa; o teste
exige essa referência no runner remoto.

No Run [#51504644036](https://github.com/gventurasistemas/Buildra/actions/runs/51504644036),
commit `75a86c2`, o job `differential-duckdb` passou com 32/32 testes e zero
ignorados após provisionar dbt 2.0.11 com a referência fixa. A fixture vazia
foi executada no runner remoto e rejeitada operacionalmente como esperado; não
foi convertida em `Passed`. Os jobs legados PostgreSQL e SQL Server falharam
separadamente e não foram usados como evidência positiva.

Estado: **GO restrito para fixture vazia rejeitada e cancelamento durante
execução no runner**. O Prompt 6 permanece aberto para duas execuções completas
reproduzíveis no mesmo commit.

Próxima etapa: repetir o gate completo no mesmo commit e comparar os artefatos,
checksums e resultados das duas execuções.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO de
engenharia restrito ao cancelamento verificado**; **NO-GO de paridade global e
NO-GO de release público** permanecem.

### Prompt 6 — robustez do gate: duas execuções reproduzíveis (24/12/2026)

O job `differential-duckdb` foi executado duas vezes no mesmo commit `75a86c2`
no Run [#51504644036](https://github.com/gventurasistemas/Buildra/actions/runs/51504644036):
tentativa 1 e tentativa 2 passaram com 32/32 testes e zero ignorados. As duas
execuções incluíram a fixture vazia, o cancelamento e as comparações
diferenciais existentes.

O workflow global falhou nas duas tentativas somente por
`differential-postgresql` e `differential-sqlserver` legados. Esses resultados
continuam separados e não foram usados para declarar paridade.

Estado: **GO restrito para reprodutibilidade do escopo diferencial DuckDB**;
**NO-GO para gate global**, devido aos jobs legados falhos.

Próxima etapa: analisar os logs dos dois jobs legados e decidir, com evidência,
se há correção autorizada ou se devem permanecer bloqueadores de release.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO de
engenharia restrito ao escopo diferencial reproduzível**; **NO-GO de paridade
global e NO-GO de release público** permanecem.

### Prompt 6 — fechamento: gate global reproduzível (24/12/2026)

Os jobs legados foram corrigidos com perfis nativos `adapter`, perfis dbt
gerados no workspace do helper e variáveis de conexão explicitamente definidas
no passo de comparação. No Run
[#51592699951](https://github.com/gventurasistemas/Buildra/actions/runs/51592699951),
commit `1fec283`, as tentativas 1 e 2 passaram globalmente com 10/10 jobs:
unit, DuckDB, PostgreSQL (incluindo ref, source, not-null, table e freshness)
e SQL Server (incluindo table).

Estado: **Prompt 6 concluído com GO técnico restrito para robustez e
reprodutibilidade do gate completo**. Isso não declara paridade universal nem
release público.

Próxima etapa: Prompt 7 — auditoria técnica e de release.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO de
engenharia restrito ao gate completo reproduzível**; **NO-GO de paridade
universal e NO-GO de release público** permanecem.

### Prompt 7 — auditoria técnica e de release: build Release (24/12/2026)

Foi executado restore locked e build Release no workspace atual:

- `dotnet restore DataBuildra.slnx --locked-mode --ignore-failed-sources`: exit 0;
- `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror -p:NuGetAudit=false -m:1`: exit 0;
- resultado do build: 0 avisos e 0 erros.

A evidência é local e está associada ao commit `62c3d2c`; não autoriza release.

Próxima etapa: executar a suíte completa configurada e classificar testes
condicionais por pré-requisito real.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO restrito
ao build Release verificado**; **NO-GO para release público** permanece.

### Prompt 7 — auditoria técnica e de release: suíte completa local (24/12/2026)

Foi executada a suíte completa em Release, com TRX preservado em
`output/prompt-7-full-tests/prompt-7-full.trx`:

`dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore
--results-directory output/prompt-7-full-tests --logger
"trx;LogFileName=prompt-7-full.trx"`

Resultado: **380 aprovados, 45 falhos, 0 ignorados, 425 totais**. Os 45
resultados negativos são condicionais e verificáveis: 13 falhas da suíte
MiniJinja/dbt por referência ausente, 20 falhas diferenciais por dbt fixo
ausente e 12 falhas físicas por `DATABUILDRA_POSTGRES_TEST_CONNECTION`
ausente. Nenhuma foi contada como aprovação ou convertida em skip.

Próxima etapa: executar os gates de supply chain, vulnerabilidades,
licenças/SBOM e integridade, mantendo os pré-requisitos ausentes como
bloqueios explícitos.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO restrito
ao build Release local**; **NO-GO para release público** permanece.

### Prompt 7 — auditoria técnica e de release: supply chain e integridade (24/12/2026)

Gates locais executados: vulnerabilidades NuGet exit 0, 28 projetos e 0
advisories; SBOM CycloneDX JSON com 65 componentes e licença identificada em
todos; SHA-256
`3BA366C60C3AE5A1171E211AB392B98710723742BBC1B01976D73D17AB2C94FE`;
arquivos legais presentes; e rollback existente com `rollback_ok=true` e hashes
anterior/atual iguais.

Foi encontrada divergência documental: o workspace possui 29 lockfiles,
enquanto P41.36 registra 30. Assinatura/proveniência externa e revisão
jurídica/marca humana continuam pendentes. Nenhum hash foi tratado como
assinatura.

Próxima etapa: executar instalação/smoke em ambientes previstos e
empacotamento dry-run com verificação de integridade, sem publicar.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO restrito
para supply chain local verificável**; **NO-GO para release público** permanece.

### Prompt 7 — empacotamento dry-run e instalação limpa (24/12/2026)

Sem publicar, `dotnet pack` gerou um único `DataBuildra.Cli.0.1.0-alpha.1.nupkg`
com 132.270.472 bytes. O hash SHA-256 do pacote é
`419BBD80425CE54E39C49C2807674297C385E54F6214DC373E197F97F829FED0` e coincide
com `output/prompt-7-pack/SHA256.json`.

O `scripts/install-smoke.ps1` passou em cache NuGet vazio no Windows, com
instalação, `version`, `help`, compilação da fixture `examples/sales` (3
modelos), verificação de `target/compiled` e desinstalação. A evidência está em
`output/prompt-7-pack/install-evidence-2/result.json`.

Próxima etapa: executar, quando o ambiente remoto estiver disponível, a matriz
Linux/Windows, smoke Docker e proveniência do workflow; manter sem publicação.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO restrito
para empacotamento/instalação local verificável**; **NO-GO para release público**
permanece por causa dos pré-requisitos diferenciais ausentes, da divergência de
lockfiles e da falta de atestação/revisão humana.

### Prompt 7 — gate remoto de instalação, Docker e proveniência (24/12/2026)

O [run remoto 51595373825](https://github.com/gventurasistemas/Buildra/actions/runs/51595373825)
executou o commit exato `f0bb0a4` e passou nos jobs `build-test`, instalação
limpa Ubuntu, instalação limpa Windows, `docker-smoke` e `provenance`.
Os cinco TRX totalizaram **425/425 aprovados e 0 ignorados** (16 + 79 + 32 +
14 + 284). A instalação bilateral confirmou `version`, `help`, compilação e
desinstalação; o smoke Docker passou.

O pacote remoto teve SHA-256
`D74F68143B457F6219BF6062060905FE6887BBEE08CCC7ADF969F9672348B506`, igual nos
dois `result.json` de instalação. `verification.json` confirmou a atestação
OIDC/SLSA do workflow, repositório e commit. Os digests dos artefatos estão
registrados no spec do Prompt 7.

Esta evidência fecha os gates técnicos do Prompt 7 no escopo do workflow, mas
não declara paridade global nem autoriza release público. Permanecem como
bloqueios externos a revisão jurídica/marca humana e a reconciliação dos 29
lockfiles atuais contra os 30 registrados em P41.36.

Próxima etapa: Prompt 8 — decisão final e passagem de bastão, rechecando o
commit candidato e consolidando a matriz/denominador sem promover native para
differential.

Decisões: **GO técnico P41.39** permanece histórico e separado; **GO técnico de
release gate no escopo verificado**; **NO-GO para paridade global e NO-GO para
release público** permanecem até os bloqueios externos e a revisão da matriz.

### Prompt 8 — decisão final e passagem de bastão (24/12/2026)

O gate P41 foi reexecutado no commit candidato exato `9d8b40e` pelo [run
51596646345](https://github.com/gventurasistemas/Buildra/actions/runs/51596646345).
`build-test`, instalações limpas Ubuntu/Windows, `docker-smoke` e `provenance`
passaram. Os cinco TRX somaram **425/425 aprovados e 0 ignorados**. A atestação
verificou o workflow, a branch e o commit `9d8b40e`; o pacote remoto teve SHA-256
`B594A69716365DB5EBDF2FE69A408C369ECAE26E3C1396DB40A91F19421302CF`, igual nas
duas evidências de instalação.

A matriz consolidada permanece com 34 linhas: **24 passed, 7 not-tested, 1
unsupported, 1 native-only e 1 failed histórico**. As linhas
`native-only` não foram contadas como differential. O gate remoto de release
não altera a matriz de paridade, limitada às fixtures bilaterais observadas.

Bloqueios de paridade: células `partial`/`not-tested`/`unsupported` ainda
obrigatórias ou fora do contrato, conforme a matriz do Prompt 10. Bloqueios de
release: NO-GO explícito em `docs/RELEASE_AUDIT.md`, divergência de 29 contra 30
lockfiles, revisão jurídica/marca humana e aprovação humana de publicação.

Passagem de bastão: não criar tag, release ou pacote publicado. Qualquer
retomada deve começar pela célula obrigatória mais antiga da matriz, com
referência fixada, dois motores, schemas isolados, comparador e artefato
preservado.

Decisões finais: **GO técnico P41.39** permanece histórico; **NO-GO de paridade
global** permanece; **NO-GO de release público** permanece. O GO técnico do
workflow não autoriza publicação nem promove a matriz.

### Remediação da célula P4.03 — filtros DuckDB (24/12/2026)

Foi adicionada a fixture `ConfiguredDbtReferenceMatchesDataBuildraCliForFilterSemanticsAsync`.
No [Run #51602864588](https://github.com/gventurasistemas/Buildra/actions/runs/51602864588),
commit `656dc09`, dbt OSS 2.0.11 e DataBuildra executaram a mesma fixture em
DuckDBs separados. A comparação verificou SQL normalizado, schema, linhas,
exit codes e presença de artefatos; o TRX do job DuckDB registrou 33/33
aprovados, incluindo a nova célula. O artefato
`parity-duckdb-results` tem digest
`sha256:cee61a957dd9d43b413a0a888830892e405a269b64b7033e7d70e033bfe0ea87`.

Estado: **P4.03 passed**, somente para `trim`, `lower`, `upper`, `range` e
`join` desta fixture. `map`, `select`, `reject` e outros filtros continuam
`not-tested` diferencialmente. Nenhum resultado native foi promovido.

Próxima etapa: remediar a próxima célula obrigatória pendente da matriz, sem
reabrir P4.03.

### Guard da célula P4.04 — configuração inline (24/12/2026)

Foi adicionada a fixture negativa
`InlineConfigReferenceRejectionRemainsNotTestedAsync`. No [Run
#51604943687](https://github.com/gventurasistemas/Buildra/actions/runs/51604943687),
commit `6638cf5`, o job DuckDB executou 34/34 testes aprovados e zero ignorados.
Para a fixture P4.04, o dbt OSS 2.0.11 retornou exit code não zero ao rejeitar a
statement `{% config(materialized='table') %}`; o DataBuildra compilou a mesma
fixture com exit code 0. O teste classificou explicitamente o resultado como
`DifferentialHarness.NotTested`.

Este guard confirma a diferença de aceitação e evita promover um caso sem
referência funcional. Não é evidência de paridade: P4.04 permanece
**not-tested**, sem equivalência declarada e sem alteração do denominador
24 passed, 7 not-tested, 1 unsupported, 1 native-only e 1 failed histórico.

Próxima etapa: remediar P4.05, diagnósticos de erro, com uma fixture bilateral
comparável e artefato verificável; não reabrir P4.03 nem promover P4.04.

Decisões: **GO técnico P41.39** permanece histórico; **NO-GO para paridade
global** permanece; **NO-GO para release público** permanece.

### Remediação da célula P6.05 — freshness/SLA/nulo (26/12/2026)

A investigação confirmou que a fixture usava a configuração antiga de source
freshness. Para dbt OSS 2.0.11, `freshness` e `loaded_at_field` foram movidos
para `config:` e o comando de referência passou a ser `dbt freshness
--resource-type source`. O leitor aceita `sources.json` ou `run_results.json`
e normaliza somente capitalização/enum de status.

No [Run #51959343764](https://github.com/gventurasistemas/Buildra/actions/runs/51959343764),
commit `9f62382`, os 10 jobs passaram. O TRX DuckDB registrou 38/38 testes
aprovados; `ConfiguredDbtReferenceMatchesNativeDuckDbFreshnessStatusesAndNullAsync`
comparou fresh, warn e nulo em DuckDBs isolados. O artefato
`parity-duckdb-results` tem digest
`sha256:e2ef6453cb859e203918b2e209d9ba308a4df473da33b372f95e1e70e9629dbd`.

Estado: **P6.05 passed** somente para esses três estados. A recontagem
verificável da matriz canônica é 39 linhas: 35 `passed`, 1 `not-tested`
(`RELEASE`), 1 `unsupported`, 1 `native-only` e 1 falha histórica.

Próxima etapa: tratar somente o gate externo `RELEASE`, que exige autoridade
humana para marca, segurança, publicação e rollback; não reabrir P4.04 ou
P6.05 sem nova divergência.

Decisões: **GO técnico P41.39** permanece histórico; **NO-GO para paridade
global** permanece; **NO-GO para release público** permanece.

### Reconciliação da fila após o bloqueio de P6.05 (24/12/2026)

Foi rechecada a matriz canônica e os documentos do plano para selecionar a
próxima etapa sem repetir uma célula já evidenciada. Não há célula diferencial
viável para execução imediata: P4.04 permanece bloqueada porque a referência
dbt rejeita `{% config %}` (`dbt1502`), P6.05 permanece bloqueada porque o dbt
DuckDB não produziu `sources.json` no Run #51613749728, e `RELEASE` permanece
`not-tested` por decisão explícita de não publicar pacote, tag ou release.

Nenhuma dessas condições autoriza promoção para `passed`; linhas native,
unsupported e bloqueios externos continuam separados. O denominador auditado
permanece 34 linhas: 27 `passed`, 4 `not-tested`, 1 `unsupported`, 1
`native-only` e 1 falha histórica.

Próxima etapa condicionada: retomar a primeira destas células somente quando
o bloqueio externo for removido — referência dbt que aceite a fixture P4.04 ou
que produza `sources.json` para P6.05. Até lá, não há execução adicional
autorizada pelo plano sem alterar o escopo ou fabricar evidência.

### Checagem de desbloqueio do ambiente dbt (24/12/2026)

Uma checagem local verificou que o executável `dbt` não está disponível no
`PATH` e que não estão definidas as variáveis `DATABUILDRA_DBT_REFERENCE_*`.
Assim, o P6.05 não pode ser reproduzido localmente contra a referência fixada
sem provisionamento externo. A evidência remota preservada no Run
#51613749728 continua sendo a fonte verificável: exit code 1 e ausência de
`sources.json`.

Esse resultado confirma um bloqueio de ambiente, não uma aprovação ou uma
falha bilateral do DataBuildra. A próxima ação permanece condicionada ao
provisionamento da referência dbt e à produção do artefato de freshness.

### Reprodução local do bloqueio P6.05 com referência fixada (24/12/2026)

O binário oficial dbt OSS 2.0.11 já provisionado em
`reference-environments/dbt-core-2.0.11-windows-x64` foi configurado
temporariamente nas variáveis do harness e a fixture P6.05 foi executada
isoladamente. O build Release passou com 0 warnings e 0 erros; a execução do
teste falhou ao ler `reference-fresh/sources.json`, que não foi produzido pelo
dbt, reproduzindo exatamente o bloqueio do Run #51613749728.

O teste foi novamente deixado explicitamente `Skip`. Esta reprodução confirma
o comportamento da referência fixada, mas ainda não fornece artefato bilateral;
P6.05 permanece `not-tested` e não altera o denominador nem as decisões de GO.

### Reconciliação de lockfiles da auditoria de release (24/12/2026)

O comando `dotnet restore DataBuildra.slnx -p:RestoreLockedMode=true
--ignore-failed-sources` passou. O inventário atual contém 29
`packages.lock.json` NuGet e um `package-lock.json` npm de `DataBuildra.Web`:
30 lockfiles de dependência no total, em ecossistemas distintos. A divergência
histórica 29-versus-30 foi reconciliada nos documentos P41.36, Prompt 7 e na
auditoria de release; não era um lockfile NuGet ausente.

Essa reconciliação remove apenas esse achado documental. A aprovação humana
jurídica/marca, os bloqueios de paridade e a proibição de publicação continuam
inalterados.

### Gate jurídico e de marca — bloqueio externo confirmado (24/12/2026)

Foram revisados `docs/MASTER.md`, `docs/legal/name-search.md` e a auditoria de
release. O gate de nome permanece fechado: não há conjunto completo de buscas
diretas datadas em INPI, WIPO, USPTO, EUIPO/TMview, GitHub, NuGet, domínios ou
Registro.br, nem aprovação humana para nome, notices, identidade de pacote e
destino de publicação.

Ação externa/responsável: a pessoa ou equipe autorizada para revisão jurídica e
de marca deve registrar as consultas, a avaliação das classes Nice 9 e 42 e a
aprovação explícita em `docs/legal/name-search.md`. Até essa decisão humana,
não há autorização para tag, pacote público, release ou mudança de branding.

### Triagem pública limitada do gate de marca (26/12/2026)

Foi executada uma descoberta pública automatizada pelo termo exato
`DataBuildra`, incluindo formas de consulta para web, GitHub, NuGet e INPI.
Não houve resultado indexado. Os portais INPI e WIPO não expuseram resultado
nominal legível para essa consulta automatizada. A USPTO foi então consultada
interativamente com `Wordmark = DataBuildra`: a página mostrou `No results
found`, com zero registros live e dead. A busca rápida do INPI também exibiu
zero resultados, mas a própria página é marcada como ambiente de homologação,
com dados de 07/07/2026; por isso não é evidência de registro de produção. A
evidência limitada foi registrada em `docs/legal/name-search.md`; ela não
cobre variantes, classes ou jurisdições e não é clearance, parecer jurídico ou
aprovação de disponibilidade.

Estado: o gate jurídico/de marca continua **bloqueado**. Próxima ação externa:
revisor humano deve executar e registrar as buscas diretas de variantes e das
classes Nice 9 e 42, avaliar conflitos e aprovar/rejeitar explicitamente a
identidade de nome e publicação. Nenhuma reserva, registro, tag, pacote ou
release foi criado.

Tentativa adicional na WIPO Global Brand Database em 26/12/2026 foi bloqueada
antes da busca por um desafio ALTCHA `Verified`. Nenhuma consulta WIPO foi
enviada, nem houve tentativa de resolver ou contornar a barreira. O bloqueio
externo foi registrado em `docs/legal/name-search.md` e permanece ação de
revisor humano.

O TMview foi consultado sem login no mesmo dia, com o critério padrão `Contém`
e o valor `DataBuildra`; a página de resultados indicou `Não foi encontrada
nenhuma linha`. O próprio TMview informa que sua ferramenta não constitui
registro oficial e não produz efeito jurídico. A descoberta limitada foi
registrada em `docs/legal/name-search.md`; variantes, classes, territórios,
titulares, status e similaridade continuam pendentes de revisão humana.

A busca pública de repositórios do GitHub por `DataBuildra` retornou 0
resultados. Isso foi registrado em `docs/legal/name-search.md` apenas como
disponibilidade observada no momento; não reserva identificador, não demonstra
direito de marca e não criou ou alterou repositório, organização ou conta.

A busca pública do NuGet.org por `DataBuildra` retornou 0 pacotes. O resultado
foi registrado em `docs/legal/name-search.md` apenas como disponibilidade
observada; não reserva o identificador, não confere direito de marca e não
criou, alterou ou publicou pacote.

As consultas RDAP somente leitura para `databuildra.com` em `rdap.org` e no
endpoint Verisign `.com` retornaram HTTP 404, ambas sem corpo de resposta após
o encerramento da conexão TLS. Isso foi registrado como observação técnica
inconclusiva em `docs/legal/name-search.md`, não como disponibilidade do
domínio; não houve consulta de registrador, reserva ou registro.

Foi incluída em `docs/legal/name-search.md` uma passagem de bastão com os
registros humanos obrigatórios para fontes, variantes, classes Nice, conflitos,
identidade de pacote/domínio e autorização de publicação. Todas as linhas
permanecem `pending`; a inclusão não representa aprovação jurídica ou de marca.

A consulta RDAP pública do Registro.br para `databuildra.br` retornou HTTP 404
sem corpo de resposta. O retorno foi registrado em `docs/legal/name-search.md`
somente como evidência técnica observada; não afirma disponibilidade ou direito
de uso e não envolveu fluxo de registrador, reserva ou registro.

### Remediação da célula P4.04 — rejeição de statement config (26/12/2026)

O parser Jinja deixou de aceitar `{% config(...) %}` como statement, mantendo
`{{ config(...) }}` como a forma dbt válida. As fixtures internas foram
migradas para a expressão e a fixture diferencial passou a exigir rejeição nos
dois motores.

No [Run #51957997525](https://github.com/gventurasistemas/Buildra/actions/runs/51957997525),
commit `2231ade`, os 10 jobs passaram. O TRX DuckDB registrou 37/37 testes
executados e aprovados, um ignorado; a fixture
`InlineConfigStatementIsRejectedByBothEnginesAsync` verificou exit code não
zero em dbt OSS 2.0.11 e DataBuildra, e diagnóstico contendo `config` no
candidato. O artefato `parity-duckdb-results` tem digest
`sha256:977a1fb0e51cf1c69b6471dcbe056b04847af041211dc4d837762fed7b55e59c`.

Estado: **P4.04 passed** exclusivamente para a rejeição da statement inválida.
O denominador atual é 34 linhas: 28 `passed`, 3 `not-tested`, 1 `unsupported`,
1 `native-only` e 1 falha histórica.

Próxima etapa: P6.05 permanece bloqueada até que a referência dbt produza
`sources.json` para a fixture fresh/warn/nulo; não reabrir P4.04 sem nova
divergência observável.

Decisões: **GO técnico P41.39** permanece histórico; **NO-GO para paridade
global** permanece; **NO-GO para release público** permanece.

Decisões: **GO técnico P41.39** permanece histórico; **NO-GO para paridade
global** permanece; **NO-GO para release público** permanece.

### Bloqueio da célula P6.05 — freshness/SLA/nulo (24/12/2026)

Foi preparada a fixture bilateral com estados fresh, warn e nulo, usando
DuckDBs isolados e probe de `source freshness` no dbt OSS 2.0.11. No [Run
#51613749728](https://github.com/gventurasistemas/Buildra/actions/runs/51613749728),
o dbt retornou exit code 1 já no estado fresh e não produziu
`sources.json`. O TRX do guard registrou 38 testes, com 37 aprovados e 1
falha por ausência desse artefato.

Esse é um bloqueio externo da referência/ambiente, não evidência de falha ou
sucesso de paridade do DataBuildra. O teste foi deixado explicitamente
`Skip` com a limitação documentada; não houve comparação bilateral verificável
nem promoção de P6.05. Estado: **not-tested**. O denominador permanece 34
linhas: 27 `passed`, 4 `not-tested`, 1 `unsupported`, 1 `native-only` e 1
falha histórica.

Próxima etapa: seguir para a próxima célula obrigatória viável, deixando P6.05
bloqueada até que a referência dbt produza `sources.json` para a mesma fixture.

Decisões: **GO técnico P41.39** permanece histórico; **NO-GO para paridade
global** permanece; **NO-GO para release público** permanece.

### Remediação da célula P6.03 — timestamp, tombstone e erro (24/12/2026)

A fixture `ConfiguredDbtReferenceMatchesNativeDuckDbTimestampTombstoneAndErrorAsync`
foi executada contra dbt OSS 2.0.11 e o adapter DuckDB do DataBuildra, com
bancos de origem isolados. As duas primeiras execuções diagnósticas expuseram e
permitiram corrigir somente a tipagem textual de `dbt_is_deleted`; o comparador
agora a converte explicitamente para booleano.

No [Run #51609097933](https://github.com/gventurasistemas/Buildra/actions/runs/51609097933),
commit `e979b40`, os 10 jobs passaram e o TRX DuckDB registrou 37/37 aprovados e
zero ignorados. A fixture comparou timestamp, alteração de versão, tombstone de
deleção e falha por coluna ausente; a falha foi não-zero e diagnosticada nos
dois motores.

Estado: **P6.03 passed** somente para essa fixture. O denominador atual é 27
passed, 4 not-tested, 1 unsupported, 1 native-only e 1 failed histórico.

Próxima etapa: remediar P6.05, freshness/SLA/nulo, sem reabrir P6.01, P6.02 ou
P6.03.

Decisões: **GO técnico P41.39** permanece histórico; **NO-GO para paridade
global** permanece; **NO-GO para release público** permanece.

### Remediação da célula P4.05 — diagnósticos de erro (24/12/2026)

Foi adicionada a fixture
`ConfiguredDbtReferenceAndDataBuildraReportComparableMissingRelationDiagnosticsAsync`.
No [Run #51606160190](https://github.com/gventurasistemas/Buildra/actions/runs/51606160190),
commit `7df834c`, o workflow completo passou nos 10 jobs; o TRX do job DuckDB
registrou 35/35 testes aprovados e zero ignorados. A mesma relação inexistente
foi executada em DuckDBs isolados: dbt OSS 2.0.11 e DataBuildra retornaram exit
code não zero, produziram diagnóstico não vazio e continham o marcador estável
de relação inexistente.

Estado: **P4.05 passed** somente para essa semântica de falha. Não foram
normalizados textos completos, códigos específicos nem outras classes de erro.
O denominador atual passa a 25 passed, 6 not-tested, 1 unsupported, 1
native-only e 1 failed histórico.

Próxima etapa: remediar a próxima célula obrigatória pendente da matriz, sem
reabrir P4.03, P4.04 ou P4.05.

Decisões: **GO técnico P41.39** permanece histórico; **NO-GO para paridade
global** permanece; **NO-GO para release público** permanece.

### Remediação da célula P5.07 — ephemeral (24/12/2026)

A primeira execução remota da fixture falhou porque o runtime compilava somente
o consumidor selecionado e não incluía sua dependência ephemeral na expansão
CTE. A correção em `ModelCompiler.CompileRuntimeAsync` passou a incluir o
fechamento transitivo das dependências; commit `9f588c3`.

No [Run #51607541194](https://github.com/gventurasistemas/Buildra/actions/runs/51607541194),
o workflow completo passou nos 10 jobs e o TRX DuckDB registrou 36/36 aprovados
e zero ignorados. dbt OSS 2.0.11 e DataBuildra executaram a mesma fixture em
DuckDBs isolados; o consumidor teve schema/linhas equivalentes, ambos os exit
codes foram 0 e nenhuma relação física ephemeral foi criada.

Estado: **P5.07 passed** somente para o consumidor table desta fixture. O
denominador atual é 26 passed, 5 not-tested, 1 unsupported, 1 native-only e 1
failed histórico.

Próxima etapa: remediar a próxima célula obrigatória pendente, sem reabrir
P4.03, P4.04, P4.05 ou P5.07.

Decisões: **GO técnico P41.39** permanece histórico; **NO-GO para paridade
global** permanece; **NO-GO para release público** permanece.
### BR-08 — Estado atual: parcial, bloqueada para aceite completo

Diagnóstico executado após releitura dos documentos obrigatórios. Os testes
locais de freshness, artefatos e CLI passaram 43/45, com 0 ignorados. Os dois
testes falhos são exclusivamente físicos PostgreSQL e terminaram com a
mensagem `DATABUILDRA_POSTGRES_TEST_CONNECTION is required`, código 1; não
há conexão PostgreSQL descartável disponível. A suíte física SQL Server foi
executada separadamente com conexão integrada descartável e passou 10/10,
código 0. A cobertura local confirmou que `SourceDefinition`, política
`loaded_at`, limites, catálogo/schema e `freshness.json` não ficam vazios
quando a entrada existe.

O aceite integral permanece bloqueado porque a especificação exige conexão
física bilateral e os oito testes YAML do projeto original, incluindo
injeção/recuperação de nulos e duplicatas. Esses recursos não foram
disponibilizados nesta sessão. Não houve alteração de código na BR-08, pois
as evidências locais não reproduziram defeito funcional; o bloqueio é
ambiental/externo.

### BR-10 — Estado atual: bloqueada / not-tested para aceite diferencial

O ambiente isolado obrigatório foi confirmado pelo executável explícito
`tmp\dbt-core-1.8.9-sqlserver-1.8.7\.venv\Scripts\dbt.exe`: `dbt --version`
reportou dbt Core 1.8.9 e dbt-sqlserver 1.8.7, código 0. A fixture sintética
SQL Server foi analisada com `dbt parse` usando `--project-dir`,
`--profiles-dir` e `--target dev`; o parse terminou código 0 e registrou
`Running with dbt=1.8.9` e `Registered adapter: sqlserver=1.8.7`.

O aceite BR-10 não pode ser declarado: não existe no workspace o projeto
original com inventário de 34 modelos, quatro seeds, duas fontes, oito testes
e sete políticas, nem há duas instâncias SQL Server descartáveis equivalentes
para executar a matriz bilateral. Portanto não foram simulados resultados de
build, freshness, rollback ou comparação por relação. A tentativa inicial de
invocar `python -m dbt` terminou código 1 com `No module named dbt.__main__`;
foi corrigida e repetida pelo `dbt.exe`, sem alterar o ambiente.

Build candidato executado após o diagnóstico: `dotnet build DataBuildra.slnx
--configuration Release --no-restore --warnaserror -m:1`, código 0, 0 avisos e
0 erros. Não houve alteração de código na BR-10. Bloqueio externo: projeto
original e dois SQL Servers laboratoriais ausentes; impacto: todas as células
obrigatórias diferenciais permanecem `NotTested/Blocked`, sem recomendação de
substituição.
### BR-09 — Estado atual: bloqueada por escopo externo

O repositório MDB não está presente em `E:\03-Projetos\DBT\DataBuildra` nem
foi disponibilizado outro caminho autorizado para sua leitura. A busca local
por arquivos `*.mdb`/`*.accdb` e referências de launcher não encontrou o
projeto MDB. Conforme a especificação, não foi inventada uma interface nem
alterado código corporativo fora da raiz autorizada.

Validações independentes executadas: o build Release de DataBuildra passou
com código 0, 0 avisos e 0 erros; as suítes CLI, loader, segurança de env,
redaction e argumentos existentes permanecem cobertas pelos testes já
aprovados nas etapas anteriores. Não há teste de integração MDB executado,
portanto não há aceite simulado.

Bloqueio externo reproduzido/documentado: falta o repositório MDB autorizado,
incluindo seu launcher, provedor de configuração, contrato de ambientes
(`hml`), caminho dbt legado e testes de timeout/cancelamento/conflito de
certificado. Entrada necessária: disponibilizar esse repositório e autorizar
explicitamente sua inclusão no escopo. Impacto: BR-09 permanece bloqueada;
nenhuma alteração foi feita fora do projeto DataBuildra.

### Consolidação final da demanda

Não há etapa BR seguinte: BR-00 a BR-10 foram processadas na ordem definida.
A regressão integral local executada com
`dotnet test tests\DataBuildra.Tests\DataBuildra.Tests.csproj --configuration Release --no-restore --logger "console;verbosity=minimal"`
terminou com código 1: 280 aprovados, 12 falhos e 0 ignorados, de 292 testes.
Os 12 falhos exigem `DATABUILDRA_POSTGRES_TEST_CONNECTION` ou outro recurso
PostgreSQL físico externo; não são falhas novas reproduzidas no código local.
O resultado foi mantido como bloqueado, não como sucesso.
