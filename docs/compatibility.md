# Compatibility matrix — pre-alpha

P41 v2 foi autorizada em 15/12/2026. Esta autorização não amplia a
compatibilidade declarada: a matriz continua exigindo evidência por versão,
adapter e cenário, e o escopo diferencial comprovado permanece dbt OSS 2.0.11
com DuckDB conforme as limitações abaixo.

Last updated: 21/12/2026. No broad dbt compatibility is claimed. P28.01 audit is recorded in `docs/COMPATIBILITY_AUDIT.md` and its roadmap in `docs/COMPATIBILITY_ROADMAP.md`. `../dbt-main` is a read-only workspace declaring 2.0.11 but without Git metadata and divergent from the official tree. For P28.02 only, an isolated official dbt OSS 2.0.11 executable is configured for differential tests; identity, hashes and limits are in `docs/REFERENCE_ENVIRONMENT.md`. A temporary, isolated dbt Core 1.12.3 plus dbt-postgres 1.11.0 reference was used only for the PostgreSQL differential scenario recorded below; it is not a product runtime dependency or broad v1 claim. P28-HF.01 found compatibility tests that silently return when reference configuration is absent; until P28-HF.11 removes those false-positive paths, only runs with the required environment configured count as evidence. Status definitions: `supported`, `partial`, `unsupported`, `not-tested`.

| Reference | Adapter | Feature/scenario | DataBuildra state | Compatibility status | Evidence / gap |
|---|---|---|---|---|---|
| Native | SQL Server | Literal `ref`/`source`, offline compile | Starter source + offline smoke | not-tested | Native behavior only; no differential fixture. |
| Native | SQL Server | Model DAG and stable order | Starter source + unit test | not-tested | No reference comparison. |
| dbt Core 1.12.3 + dbt-sqlserver 1.12.3 | SQL Server | View mínima `select 1 as id` | Fixture `tests/Fixtures/p41-11-dbt-sqlserver` em SQL Server 2022 descartável, schema existente `dbo` | partial | Execução bilateral passou: dbt e DataBuildra exit 0; SQL `select 1 as id`, schema `dbo.orders:id:int` e linha `1` coincidiram; artefatos de ambos observados. Escopo é uma única célula, não paridade ampla. |
| Native | SQL Server | Source metadata and freshness SLA | Source + unit tests | not-tested | Native UTC evaluator and generated `MAX(loaded_at)` query; no differential fixture or database execution. |
| Native | Any | Local packages, lockfile and plugin SDK | Source + unit/CLI smoke | not-tested | Native local-only contract; no remote registry, Git source or dbt comparison. |
| dbt Core 1.12.3 + dbt-postgres 1.11.0 | PostgreSQL | View mínima `select 1 as id` | Execução diferencial descartável em PostgreSQL 17, schemas `reference_pg` e `native_pg` | partial | Ambos os `run` retornaram 0; SQL compilado, schema (`id: integer`) e multiset (`1`) coincidiram. Foram observados `manifest.json`, `run_results.json` e SQL compilado em ambos os lados. P28.24 também validou contratos nativos mais amplos. O dbt OSS 2.0.11 continua inadequado para este adapter neste ambiente (`dbt1005`/`dbt1308`); este único cenário v1 não constitui paridade PostgreSQL integral. |
| dbt v2 observable 2.0.11 | DuckDB | Incremental `delete+insert` com chave | Execução diferencial descartável | partial | Duas cargas reais do dbt OSS foram comparadas a duas cargas do adapter nativo por schema e multiset final. |
| Native | DuckDB | View/table/incremental | Fonte + fixture física descartável | partial | P28.24 valida append, upsert, delete+insert, schema estrito, chaves nulas/duplicadas/compostas, rollback e full-refresh. |
| dbt v2 observable 2.0.11 | Any | Parse/compile/run/build | Reference inventory/architecture only | not-tested | P28 read-only audit: missing pinned commit, installed CLI/runtime and differential fixture execution. |
| dbt v1 | PostgreSQL | Demais cenários | Referência isolada somente para o view mínimo | not-tested | Apenas o cenário explícito acima foi executado; incremental, testes, seeds, snapshots, erros, DAG e demais artefatos não foram comparados. |

Planned import/export, Jinja subset, artifacts, state selection and adapters remain `not-tested` until P28 publishes fixtures and normalized results. Native artifacts must not be renamed to imply dbt compatibility.

P28.02 supplies a local harness with tested comparators (`docs/COMPATIBILITY_HARNESS.md`) and one real dbt OSS 2.0.11 differential fixture: a materialized model has matching normalized SQL, two-column schema and one data row in a disposable DuckDB database. This is evidence only for that fixture; the remaining matrix stays `not-tested` until each capability has a published, repeatable differential suite.

On 21/12/2026 the configured `DataBuildra.CompatibilityTests.CompatibilityHarnessTests` suite was re-run against the fixed official dbt OSS 2.0.11 executable with all 15 tests passing and none ignored. This confirms the configured DuckDB reference is available and executable; it does not promote the matrix's narrow or DAG/artifact-divergent cells from `partial` to global parity.

Prompt 3 restricts comparison normalization to SQL line endings/trailing whitespace, an explicitly named isolated DuckDB catalog, order-insensitive row multisets/DAG edges, and UTC instants. Type, value, multiplicity, dependency and artifact-set differences remain failures. This policy does not expand any supported cell.

Prompt 4 publishes the parse/compile matrix in `docs/specs/prompt-4-parse-compile.md`: only the executed DuckDB fixtures for `ref`, `source`, scalar `var`, local macro, alias, schema and `this` are supported. Inline configuration and error diagnostics remain `not-tested`.

Prompt 5 records `delete+insert` as the only executed materialization differential cell; the remaining materializations are `not-tested` differentially. See `docs/specs/prompt-5-materialization.md`.

Prompt 6 records executed DuckDB differential cells for CSV seed and check snapshot only. Freshness and the remaining snapshot variants stay `not-tested`; see `docs/specs/prompt-6-seeds-snapshots-freshness.md`.

Prompt 7 records only the executed DuckDB `not_null` failure-and-repair cell; remaining quality, hook and cancellation cases stay `not-tested` differentially. See `docs/specs/prompt-7-quality-hooks.md`.

Prompt 8 separates DuckDB differential evidence from PostgreSQL and SQL Server native-only evidence in `docs/specs/prompt-8-adapter-matrix.md`; neither non-DuckDB adapter is counted as dbt equivalent.

P28.05 adds a configured dbt OSS 2.0.11 compile comparison for lexical comment/whitespace removal only. The fixture `select 1 {# ignored lexical comment #} as id` produces matching visible SQL after tokenization and normalization. Token stream shape, spans, strings and operators are native unit-test evidence; dbt CLI does not expose MiniJinja tokens, so they are not claimed as a direct runtime comparison.

P28.11 adds a configured dbt OSS 2.0.11 compile comparison for `trim`, `lower`, `upper`, `range` and `join`. The published `filter_semantics.sql` fixture has matching normalized SQL from the native parser, bytecode compiler and VM. Collection filters (`map`, `select`, `reject`) are native tested only; they remain outside the differential claim until a matching reference fixture is added.

P28.12 adds configured dbt OSS 2.0.11 compile comparisons for macro arguments/defaults, local scope, finite recursion and `call`/`caller`. The four published macro fixtures have matching normalized SQL. Unknown named arguments are observed as accepted with an undefined missing parameter; recursion limit and duplicate/excessive arguments are native negative coverage only.

P28.13 has native composition coverage for allowlisted loaders, includes, block inheritance, direct and nested imports, per-module alias isolation, cycles and traversal rejection. A real dbt OSS 2.0.11 probe on 13/12/2026 rejected both `macros/...` and `models/...` as importable SQL templates, so this CLI cannot provide a valid differential import/extends fixture. This capability is explicitly `not-tested` differentially rather than claimed compatible; the experimental fixture was removed.

P28.15 adds a configured differential harness against upstream MiniJinja CLI 2.5.0 for supported generic output, numeric values, loop scope, macros/defaults, filters and strict undefined failures. The exact matrix, reference hash, command and benchmark environment are in `docs/JINJA_COMPATIBILITY.md`. Boolean display differs between the upstream CLI (`true`) and the separately validated dbt OSS fixture (`True`); DataBuildra retains the dbt-observed presentation and does not claim upstream display equivalence for that case.

P28.18 adds a read-only declarative dbt-project importer. It imports selected profile target metadata without credentials, project paths, scalar vars, tags, hierarchical resource configuration, schema/property sources, models and generic test declarations. A synthetic project fixture proves the source tree SHA-256 remains unchanged. This is import metadata support, not yet execution compatibility: packages, macro execution, seed/snapshot runtime and compiler integration remain pending in P28.19–P28.26.

P28.19 adds native dbt-layer macro namespaces, adapter-specific dispatch, typed macro returns and explicit log/error callbacks. These are native contracts; package dispatch has no dbt CLI differential claim because the configured fixture has no package fixture. Compiler/CLI routing remains P28.20.

P28.21 adds a native physical DuckDB fixture for runtime `is_incremental()`: first load, existing table, existing view, full-refresh and offline compilation are distinct cases. The fixture also executes a real `run_query` and `{% statement %}` against the disposable file database. This is native runtime evidence only, not a dbt differential claim and not completion of P28.22/P28.23.

P28.23 adds physical session evidence for PostgreSQL 17 and DuckDB: parameterized commands, catalog, transaction commit/rollback, disposal and view materialization. The test database is disposable and the PostgreSQL suite requires an explicitly configured disposable connection; it is not a production profile. Table promotion and incremental strategies are deliberately deferred to P28.24.

P28.24 adds transactional staging/promotion for PostgreSQL and DuckDB, explicit catalog column mapping, strict schema changes and physical incremental strategies. A configured dbt OSS 2.0.11 DuckDB project ran a real `delete+insert` incremental model twice; its resulting schema and multiset equal the native adapter result. This is a narrow DuckDB scenario, not broad adapter parity.

P28.25 adds native deterministic model selection and execution scheduling. It is covered by graph, planner, runtime and external CLI tests; it has no dbt differential claim because the configured reference fixture does not expose equivalent selector/executor artifacts.

P28.26 adds native physical seed inference/replacement, check and timestamp SCD2 histories and UTC freshness reads for DuckDB and PostgreSQL. The CLI loads seeds using the selected profile schema, executes declared snapshots and evaluates configured source freshness. These are native, disposable-database contracts, not a dbt differential parity claim; SQL Server lacks a disposable physical validation in this stage.

P28.27 adds native hooks, quality execution and a heterogeneous build DAG. The CLI build plan has deterministic seed, snapshot, model and test action nodes; model tests block dependent models on error, while warning semantics remain non-blocking. DuckDB and PostgreSQL physically validate parametrized failure-row materialization in `databuildra_quality`; build coverage is native only and does not claim dbt parity.

P28.28 adds a deliberately narrow dbt manifest v12 reader and native SQLite state/defer flow. Unsupported artifact schemas are rejected; native v1 artifacts remain distinct from dbt artifacts. `state:modified` and `--defer-state-version` are covered by external CLI fixtures, but this is native state compatibility only, not a claim of full dbt artifact import/export parity.

P28.29 adds a dbt OSS 2.0.11 DuckDB differential fixture with two `table` models linked by `ref`. It compares the manifest DAG/configuration and the isolated materialized aggregate schema/multiset. This revealed and fixed adapter-aware relation quoting in offline compilation. Seeds, snapshots, generic/singular tests and failure recovery remain untested differentially and are not claimed equivalent.

The P28.29 seed fixture runs the same CSV through `dbt seed` and the native DuckDB loader, comparing schema and row multiset. It found and corrected 32-bit integer inference. Run #57 executed the seed and snapshot fixtures bilaterally and preserved artifact `parity-duckdb-results` (sha256:9f05acac16a3769c9b9b0fd94a019b44636e7671c3b7c475d68e4e10f659fbba); this is scoped evidence only. dbt tests and recovery behavior remain untested differentially.

The P28.29 snapshot fixture compares two check-strategy versions of one key in isolated DuckDB databases. It normalizes the distinct internal validity-column names and verifies the observable key, checksum and active-version multiset. Run #57 re-executed this bilateral fixture successfully. Generic/singular dbt tests and recovery behavior remain untested differentially.

Run #58 is the post-merge differential gate (`bb7c28d`): all four jobs passed and the DuckDB, PostgreSQL and SQL Server result artifacts were preserved. This confirms reproducibility after integration; it does not convert the remaining partial cells into global parity.

The downloaded DuckDB artifact from Run #58 contains a completed `.trx` with 15/15 compatibility tests passed, including the bilateral test-failure/recovery fixture. This closes that scoped DuckDB cell only; it does not claim broad adapter parity.

The P28.29 negative-quality fixture compares a `not_null` failure and subsequent repair in dbt DuckDB and the native DuckDB quality adapter. The audited differential scope is dbt OSS 2.0.11 with DuckDB only; PostgreSQL and SQL Server are explicitly not executed and are not counted as equivalent.

P28.30 re-ran the complete Release gate after the final compatibility and
benchmark changes: 302 tests passed (189 engine, 9 differential, 75 Jinja, 14
Jinja compatibility and 15 dbt-layer). Benchmark baselines cover Jinja parse,
bytecode compile/render/cache plus SQL compilation, DAG ordering, in-memory
execution and composition, with managed allocations recorded in
`docs/RELEASE_AUDIT_P28.md`. This validates the stated scope only; it does not
expand differential equivalence beyond dbt OSS 2.0.11 with DuckDB.

P28-HF.02 adds a real CLI-to-CLI import scenario for dbt OSS 2.0.11 with
DuckDB. An isolated dbt project containing a source, table model and
`not_null`/`unique` tests executed `parse`, `compile`, `run` and `test` through
both CLIs against separate database files. Its source inputs were hash-checked
before and after. DAG, tests, schema and row multiset matched. The only SQL
normalization removes the reference DuckDB file catalog (for example,
`"reference".`), which is an isolated-environment qualifier; the test asserts
that qualifier before comparing the remaining SQL. This is one supported
import scenario, not broad dbt-project parity.

P28-HF.03 carries imported scalar `vars`, allowlisted environment variables
and local project macros into `ModelCompiler`. A project macro plus `var()` was
executed differentially by both CLIs in the isolated DuckDB fixture. Local
packages remain a DataBuildra-only safety contract: they are allowlisted,
path-validated, read without creating a lockfile, importable by namespace and
callable through adapter dispatch. No dbt package parity is claimed because
the fixed official fixture has no authorized package source.

P28-HF.04 adds an isolated dbt OSS 2.0.11 DuckDB CLI-to-CLI fixture for
project/path materialization, schema, alias, cross-model `ref()` and `this`.
The fixture runs `parse`, `compile` and `run` on both CLIs, compares normalized
compiled SQL and materialized schema/rows, and preserves input hashes. Inline
configuration precedence is covered by native compiler tests only: the fixed
official 2.0.11 executable rejects `{% config(...) %}` as `dbt1502 unknown
statement config`, so no differential claim is made for that syntax. Explicit
model `database` configuration is unsupported and rejected because the native
relation contract has no catalog component.

P28-HF.07 adds native declarative `depends_on` edges from models and snapshots
to seeds/snapshots. They are validated by physical DuckDB CLI builds,
dependency-closed selection, failure propagation and timeout cancellation.
This is a native contract, not dbt OSS compatibility: the fixed official
2.0.11 fixture has no equivalent declared-resource dependency scenario, so no
differential parity is claimed.

P28-HF.08 integrates the fixed dbt OSS v12 manifest reader into CLI defer.
Only model relations that fit the native two-part schema/name contract are
accepted; catalog-qualified relations and all other dbt artifact families are
rejected or explicitly unsupported. Native v1 manifest, run-results, catalog,
sources/freshness and lineage artifacts remain versioned native formats, not
dbt exports. This is safe interoperability delimitation, not broad artifact
compatibility.

P28-HF.09 makes seed, snapshot and freshness host routing capability-based.
DuckDB and PostgreSQL implement all three contracts; SQL Server implements seed
and freshness but explicitly does not advertise snapshot execution. Factories
outside the built-in set can be registered without CLI type branches. This is
native extension compatibility, not dbt adapter parity.

P28-HF.10 bounds the native Jinja sandbox for source, instructions, recursion,
template composition, output, collection materialization and wall-clock time.
The dbt-compatible subset remains limited to documented behavior; host callbacks
are trusted extension points and must cooperatively honor cancellation.

P28-HF.11 removes silent-success paths from configured differential tests.
dbt OSS and MiniJinja reference configuration is now mandatory for those
suites; a missing reference is an infrastructure failure and cannot be counted
as compatibility evidence.

P28-HF.12 re-ran the configured final gate: 321 tests executed with no ignored
tests. This confirms the documented narrow scope only—dbt OSS 2.0.11 with
DuckDB for differential evidence, native physical contracts for PostgreSQL,
and no declared dbt equivalence for SQL Server.

Prompt 10 consolidates the current gate in
`docs/specs/prompt-10-parity-release-gate.md`: the decision is **NO-GO** for
global parity and release. A passed result belongs only to its observable
matrix cell. DuckDB evidence remains partial, PostgreSQL and SQL Server remain
`not-tested` differentially, and the new CI workflow has not yet produced a
remote run artifact.

Run remoto #39 (commit `e721901`) atualizou somente as células observadas:
PostgreSQL passou bilateralmente no fixture mínimo e teve artefato preservado;
SQL Server executou ambos os motores e teve SQL compilado igual, mas a leitura
do snapshot falhou por texto adicional emitido pelo `sqlcmd`. Portanto SQL
Server permanece `failed` e a decisão global continua **NO-GO**. A correção
seguinte limita a saída do `sqlcmd` com `SET NOCOUNT ON`; nenhuma célula é
promovida antes de uma nova execução real.
Run #40 confirmou PostgreSQL como `passed`; SQL Server permaneceu `not-tested`
porque o `sqlcmd` rejeitou a combinação de opções `-W` e `-y 0` antes da captura
do snapshot. A próxima execução remove `-W` e preserva `SET NOCOUNT ON`; a
decisão global continua **NO-GO** até schema e rows serem comparados.
Run remoto #42 (commit `d5f6df7`) concluiu o workflow diferencial com status
`Success`. PostgreSQL e SQL Server passaram em execução bilateral real do
fixture mínimo: ambos os processos retornaram exit 0, o SQL compilado foi
igual, e os snapshots de schema e rows foram iguais. Os artefatos publicados
foram preservados com os digests registrados em `docs/status.md`. Isso promove
somente essas células observáveis; DuckDB continua parcial e a decisão global
permanece **NO-GO** para paridade e release.

Run remoto #53 (commit `115fc33`) passou em unit, DuckDB, PostgreSQL e SQL
Server. A célula DuckDB incremental `delete+insert` foi executada bilateralmente
em duas cargas, com exit code 0 e comparação final de schema/rows; artefatos e
digests estão registrados em `docs/status.md`. Esta é uma aprovação de escopo,
não paridade global: ainda existem células DuckDB parciais/not-tested e a
decisão global permanece **NO-GO** para paridade e release.
### Evidência remota — Run #195

O [Run #195](https://github.com/gventurasistemas/Buildra/actions/runs/51198557240)
do commit `86687a3` concluiu com sucesso em 2/2 jobs (Ubuntu e Windows).
O artefato DuckDB auditado contém 15/15 testes aprovados. Isso valida apenas o
escopo executado; não altera células que ainda não possuem execução bilateral.
### Fixture DuckDB import/ref/DAG — execução bilateral local

Com dbt OSS 2.0.11 configurado, `ImportedDbtProjectRunsThroughBothClisWithEquivalentDagSqlDataAndTestsAsync` passou (1/1). A fixture executou referência e candidato reais e comparou DAG, SQL, schema, rows e hashes de artefatos. A evidência é restrita a esta célula e aguarda validação do workflow remoto; não constitui paridade global.
### Run remoto #197 — confirmação da fixture import/ref/DAG

O [Run #197](https://github.com/gventurasistemas/Buildra/actions/runs/51200635050)
do commit `337e804` terminou com sucesso em 2/2 jobs (Ubuntu e Windows),
confirmando remotamente a fixture bilateral DuckDB de importação/ref/DAG. A
evidência permanece restrita à célula observada e não constitui paridade global.
### Fixture DuckDB projeto/alias/schema/this/macro — evidência local

O teste `ImportedDbtProjectResolvesProjectPathAndInlineRelationsEquivalentlyAsync` passou (1/1) com referência dbt OSS 2.0.11 e candidato DataBuildra reais. A evidência é restrita à célula e aguarda confirmação no CI remoto.
### Runs remotos #198/#199

Os Runs #198 e #199 terminaram com sucesso em 2/2 jobs cada, confirmando
remotamente as fixtures DuckDB de import/ref/DAG e de projeto/alias/schema/
`this`/macro-var. A evidência continua restrita a essas células.
### Run remoto #201 — unique failure/recovery

O Run #201 terminou com sucesso em 2/2 jobs e confirmou a execução bilateral
da fixture `unique` com falha e recuperação. Esta célula permanece uma
evidência estreita; não há paridade global declarada.
### Run remoto #203 — singular failure/recovery

O Run #203 terminou com sucesso em 2/2 jobs, confirmando remotamente a fixture
bilateral de teste singular com falha e recuperação. Esta é uma célula estreita;
não há promoção de paridade global.
### Run remoto #205 — pre-hook

O Run #205 terminou com sucesso em 2/2 jobs e confirmou remotamente a fixture
bilateral de `pre-hook` com marcador observável. Não há promoção de paridade
global a partir dessa célula isolada.
### Run remoto #207 — post-hook

O Run #207 terminou com sucesso em 2/2 jobs e confirmou remotamente a fixture
bilateral de `post-hook` com marcador observável. Não há promoção de paridade
global a partir dessa célula isolada.
### Run remoto #209 — store_failures

O [Run #209](https://github.com/gventurasistemas/Buildra/actions/runs/51209331072)
terminou com sucesso em 2/2 jobs, confirmando remotamente a fixture bilateral
DuckDB de `store_failures` com materialização observável em
`databuildra_quality.orders__not_null`. Esta evidência é restrita à célula;
PostgreSQL e SQL Server permanecem sem execução diferencial correspondente.
### Run remoto #211 — accepted_values

O [Run #211](https://github.com/gventurasistemas/Buildra/actions/runs/51212826277)
terminou com sucesso em 2/2 jobs, confirmando a fixture bilateral DuckDB de
`accepted_values` com falha e recuperação. Esta evidência é restrita à célula;
não há promoção de paridade global.
### Run remoto #213 — relationships

O [Run #213](https://github.com/gventurasistemas/Buildra/actions/runs/51214575590)
terminou com sucesso em 2/2 jobs, confirmando a fixture bilateral DuckDB de
`relationships` com falha e recuperação. Esta evidência é restrita à célula;
não há promoção de paridade global.
### CI #215 — correção da fixture relationships

O CI #215 terminou com sucesso nos 2 jobs de build após a correção do schema da
relação pai. Isso valida a compilação/testes da fixture, mas o gate diferencial
completo ainda deve ser executado sobre o commit corrigido.
### Run remoto #60 — gate diferencial completo corrigido

O [Run #60](https://github.com/gventurasistemas/Buildra/actions/runs/51216569520)
terminou com sucesso nos quatro jobs, com artefatos DuckDB, PostgreSQL e SQL
Server publicados. A execução confirma a reprodutibilidade do gate corrigido,
mas a matriz global continua parcial e não há promoção automática para GO de
paridade.

Próxima etapa priorizada: ampliar a fixture diferencial PostgreSQL além do
`view` mínimo. As áreas de qualidade, incremental, seeds, snapshots, DAG e
artefatos continuam sem evidência diferencial PostgreSQL específica.
### Evidência adicional — Run #61

O [Run #61](https://github.com/gventurasistemas/Buildra/actions/runs/51218810422)
passou nos quatro jobs e publicou os três artefatos. A execução confirma o gate
remoto reprodutível sobre `7baaf84`, sem promover células parciais por inferência.

### Evidência adicional — Run #66

O [Run #66](https://github.com/gventurasistemas/Buildra/actions/runs/51226314196) passou nos quatro jobs sobre `45d3360` e publicou os três artefatos. A célula PostgreSQL `accepted_values` agora tem execução bilateral real e está `passed`; as demais células PostgreSQL continuam parciais ou não-testadas.

### Evidência adicional — Run #65

### Evidência adicional — Run #67

O [Run #67](https://github.com/gventurasistemas/Buildra/actions/runs/51226938924) passou nos quatro jobs sobre `38bc9dd` e publicou os três artefatos. A fixture `orders_incremental` foi executada bilateralmente em PostgreSQL e passou; as demais células continuam sem promoção por falta de evidência específica.

### Próxima célula — PostgreSQL seed

O commit `8d0a38f` versiona um CSV de seed e um modelo consumidor, com captura nos snapshots de referência e candidato. O build local passou, mas a execução remota aguarda autenticação do GitHub CLI; a célula permanece `not-tested` até o gate bilateral concluir.

O [Run #65](https://github.com/gventurasistemas/Buildra/actions/runs/51225380080) passou nos quatro jobs sobre `a5705f1` e publicou os três artefatos. A célula de qualidade PostgreSQL continua não-testada bilateralmente; não há promoção de paridade global.

### Evidência adicional — Run #74

O [Run #74](https://github.com/gventurasistemas/Buildra/actions/runs/51326525542) passou nos quatro jobs sobre `c72d723` e publicou os três artefatos. A fixture de seed PostgreSQL foi executada bilateralmente e passou. PostgreSQL ainda permanece parcial nas áreas não cobertas por fixtures específicas; não há promoção automática para GO de paridade.

### Prompt 1 diagnostic update — PostgreSQL snapshot (23/12/2026)

The latest remote Run #90 failed in `Execute PostgreSQL candidate`; its
published PostgreSQL artifact was not treated as evidence because anonymous
artifact download returned 401 and job-log download returned 403. A local
PostgreSQL 17.12 disposable reproduction proved that the imported snapshot
SQL retained `{{  }}` after `config(...)` removal, producing a syntax error
near `{` (SQLSTATE class 42601). The importer and regression tests now remove
the complete config block. The PostgreSQL fixture and comparator now require
and compare a two-load snapshot history using key, change value and active
state. This is local candidate evidence only: the fixed dbt reference could
not be installed under the available Python 3.14, and no remote rerun has
occurred. Therefore the PostgreSQL snapshot differential cell remains
unaccepted for the remote gate; no native result is converted into
differential evidence. The later local bilateral replay below supersedes the
earlier local `not-tested` description only for the observed scenario.

The comparator also has a verified negative path: when either required
snapshot is absent it exits with code 2 and writes `status=not-tested` before
running either engine. This prevents an uploaded or partial artifact from
being promoted to `passed`. The remote PostgreSQL snapshot cell remains
unaccepted until the fixed dbt reference and the remote bilateral gate execute
on the corrected branch.

### Local bilateral replay after Prompt 1 fix

The corrected fixture was executed against PostgreSQL 17.12 with dbt Core
1.8.2/dbt-postgres 1.8.2 and DataBuildra in isolated `reference_pg` and
`candidate_pg` schemas. Both engines returned exit code 0 for seed, run,
snapshot and test on the first load. After changing `orders.updated_at`, both
selected only `orders` for the second run and returned exit code 0 for the
second run, snapshot and test. Normalized comparisons passed for schema,
rows, snapshot active/history, labeled model, incremental model and seed. The
local reference and candidate snapshots share SHA-256
`22CF3F4438A8573494C252090783FA7E53A2353299D5CC6E1A51C7F7A535BB90`.

This is `partial` local bilateral evidence only. It remains unaccepted as a
remote gate result until the workflow runs on the corrected branch with
structured status and retained artifacts. No native result is counted as
differential evidence.

### Prompt 1 — remote bilateral gate on corrected branch

The corrected branch commit `19110c1fc35ee933d6ae95cf5ef7b6124e5923fc` was
validated by [Parity differential Run #91](https://github.com/gventurasistemas/Buildra/actions/runs/51467045126),
which passed `unit`, DuckDB, PostgreSQL and SQL Server. The PostgreSQL job
comparison step reported `status=passed`, `reference_exit=0`,
`candidate_exit=0`, `sql_equal=true`, `schema_equal=true`, `rows_equal=true`,
`snapshot_equal=true` and `reason=null`. The [job log](https://github.com/gventurasistemas/Buildra/actions/runs/51467045126/job/159046500399)
shows the reference and candidate commands completed before comparison.

The PostgreSQL snapshot cell is therefore accepted for this fixture and this
commit. The run's retained artifact digests were PostgreSQL
`sha256:103acd26820271318e6dd99805a0fd1fa6124bfc28cfb627a5873ada0bab9a93`,
DuckDB `sha256:4f3930df9c3ded729d6f86bc735254c37c7c9d63a1703492e87cb5c1deac52de`
and SQL Server
`sha256:38328f3501c6cec341c0aba0ed0009160b2414e26509b9a134c4e140747bc110`.
This result is not a global parity or public-release decision; native-only
rows and unrelated historical cells remain classified independently.
