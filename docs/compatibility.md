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

## Prompt 2 — reconciled parity inventory (23/12/2026)

This is the canonical inventory for the current demand. It reconciles the
P4–P8 specifications, Prompt 10, the release audit and the verified run
history. A `passed` row is only the exact fixture/scenario named in that row;
it does not promote a broader feature family. `native` rows are deliberately
not differential evidence. The inventory has 39 rows: 35 passed, 1 not-tested,
1 unsupported, 1 native-only and 1 historical failed run. The only remaining
`not-tested` row is `RELEASE`; it is a public-release authorization gate, not
unexecuted bilateral parity evidence.

| ID | Reference/version | Adapter | Scenario and scope | Fixture/commands | Run, commit, artifact/digest | Classification | Gap or gate effect |
|---|---|---|---|---|---|---|---|
| P4.01 | dbt OSS 2.0.11 | DuckDB | `ref`, source, two-model DAG, SQL, schema, rows, tests and input hashes | `ImportedDbtProjectRunsThroughBothClisWithEquivalentDagSqlDataAndTestsAsync`; parse/compile/run/test | Run [#197](https://github.com/gventurasistemas/Buildra/actions/runs/51200635050), `337e804`; digest not recorded in current audit | passed | Exact fixture only; no general selector/import claim. |
| P4.02 | dbt OSS 2.0.11 | DuckDB | project path, alias, schema, `this`, local macro/var, SQL/schema/rows/hashes | `ImportedDbtProjectResolvesProjectPathAndInlineRelationsEquivalentlyAsync` | Runs [#198](https://github.com/gventurasistemas/Buildra/actions/runs/51203500195)/[#199](https://github.com/gventurasistemas/Buildra/actions/runs/51203677762), `b45cab5`/`0e14736`; digest not recorded | passed | Fixture scope only. |
| P4.03 | dbt OSS 2.0.11 | DuckDB | `trim`, `lower`, `upper`, range and join filter semantics | `ConfiguredDbtReferenceMatchesDataBuildraCliForFilterSemanticsAsync`; dbt and DataBuildra ran against separate DuckDB files; normalized SQL, schema, rows, exit codes and artifact presence compared | Run [#51602864588](https://github.com/gventurasistemas/Buildra/actions/runs/51602864588), `656dc09`; artifact `parity-duckdb-results`, `sha256:cee61a957dd9d43b413a0a888830892e405a269b64b7033e7d70e033bfe0ea87`; TRX 33/33 passed | passed | Exact fixture only; `map`, `select`, `reject` and other filters remain outside this claim. |
| P4.04 | dbt OSS 2.0.11 | DuckDB | rejection of inline statement `{% config %}` | `InlineConfigStatementIsRejectedByBothEnginesAsync`; dbt `compile` and DataBuildra `compile` against isolated DuckDB profiles | Run [#51957997525](https://github.com/gventurasistemas/Buildra/actions/runs/51957997525), `2231ade`; artifact `parity-duckdb-results`, `sha256:977a1fb0e51cf1c69b6471dcbe056b04847af041211dc4d837762fed7b55e59c`; TRX 37/37 passed, 1 skipped | passed | Exact negative fixture only: both engines reject `{% config %}`. The valid dbt expression `{{ config(...) }}` remains covered only by separately scoped fixtures. |
| P4.05 | dbt OSS 2.0.11 | DuckDB | missing-relation diagnostic and non-zero exit semantics | `ConfiguredDbtReferenceAndDataBuildraReportComparableMissingRelationDiagnosticsAsync`; dbt `run` and DataBuildra `run --apply` against isolated DuckDB profiles | Run [#51606160190](https://github.com/gventurasistemas/Buildra/actions/runs/51606160190), `7df834c`; artifact `parity-duckdb-results`, TRX 35/35 passed | passed | Exact missing-relation fixture only; compares non-zero exit, non-empty output and stable missing-relation marker, not byte-identical text or all error classes. |
| P5.01 | dbt OSS 2.0.11 | DuckDB | incremental `delete+insert`, two real loads, key `id`, final schema/multiset | `ConfiguredDbtReferenceMatchesNativeDuckDbIncrementalDataAsync` | Run [#53](https://github.com/gventurasistemas/Buildra/actions/runs/51177777873), `115fc33`; DuckDB `sha256:86314b31676b3c84d88a31771390bb4527f95155409e46473b34e614ef8546e6` | passed | Exact strategy only. |
| P5.02 | dbt OSS 2.0.11 | DuckDB | `table` and `view` materialization, one real run, schema and row multiset | `ConfiguredDbtReferenceMatchesNativeDuckDbTableAndViewDataAsync`; separate reference/native DuckDB files | Run [#126](https://github.com/gventurasistemas/Buildra/actions/runs/51496401906), `5c14928`; TRX SHA-256 `97B77A3DC6574B171C3B8580B735520EFE346D7D8D9B66B7F2338D4FC8E7F3FA`; differential-duckdb job passed and test was 23/23 | passed | Exact table/view fixture only; no claim for incremental strategies or rollback. |
| P5.03 | dbt OSS 2.0.11 | DuckDB | explicit `run --full-refresh`, schema and row multiset | `ConfiguredDbtReferenceMatchesNativeDuckDbFullRefreshDataAsync`; separate reference/native DuckDB files | Run [#127](https://github.com/gventurasistemas/Buildra/actions/runs/51497067267), `ee15fc0`; TRX SHA-256 `F71A6F35D370B83758B3945BE9E3ED804C65113FBADF872E8775FF8A4C2EBF50`; differential-duckdb job passed and test suite was 24/24 | passed | Exact full-refresh fixture only. |
| P5.04 | dbt OSS 2.0.11 | DuckDB | incremental `append`, two real loads, final schema and row multiset | `ConfiguredDbtReferenceMatchesNativeDuckDbAppendDataAsync`; separate reference/native DuckDB files | Run [#128](https://github.com/gventurasistemas/Buildra/actions/runs/51497728293), `6d159b5`; TRX SHA-256 `A0A9A3734E939134F39F7B26FE591C1E299F7CA4A05DD39EB424154BE5AED030`; differential-duckdb job passed and test suite was 25/25 | passed | Exact append fixture only. |
| P5.05 | dbt OSS 2.0.11 | DuckDB | `merge` no dbt versus `upsert` no candidato, duas cargas, chave `id`, schema e row multiset | `ConfiguredDbtReferenceMatchesNativeDuckDbUpsertMergeDataAsync`; separate reference/native DuckDB files; adapter-specific strategy mapping recorded | Run [#130](https://github.com/gventurasistemas/Buildra/actions/runs/51499020687), `5b5e3e6`; TRX SHA-256 `09669B46D02F9598FDD1CC028046002037772C8D151AE5253DC48EC44CFC9C99`; differential-duckdb job passed and test suite was 26/26 | passed | SQL text is intentionally compared under the canonical observable strategy identity; schema and rows remain exact. |
| P5.06 | dbt OSS 2.0.11 | DuckDB | rollback after a real failed second run, preserving prior schema and rows | `ConfiguredDbtReferenceMatchesNativeDuckDbRollbackAfterFailureAsync`; initial successful load followed by failed run in both engines | Run [#131](https://github.com/gventurasistemas/Buildra/actions/runs/51499672743), `b9d98b4`; TRX SHA-256 `F1F4DADFEF5E9C6011C347470CC3DF8BBE99FA2615A7E4CCE47A92295C0C770C`; differential-duckdb job passed and test suite was 27/27 | passed | Exact failure/rollback fixture only. |
| P5.07 | dbt OSS 2.0.11 | DuckDB | ephemeral model referenced by table consumer; consumer schema/rows and absence of physical ephemeral relation | `ConfiguredDbtReferenceMatchesNativeDuckDbEphemeralConsumerAsync`; dbt and DataBuildra `run` against isolated DuckDB profiles | Run [#51607541194](https://github.com/gventurasistemas/Buildra/actions/runs/51607541194), `9f588c3`; artifact `parity-duckdb-results`, TRX 36/36 passed | passed | Exact ephemeral-consumer fixture only; no broad materialization or adapter claim. |
| P6.01 | dbt OSS 2.0.11 | DuckDB | CSV seed, schema and row multiset | seed fixture through both CLIs | Run [#57](https://github.com/gventurasistemas/Buildra/actions/runs/51185270573), `7c224b8`; DuckDB `sha256:9f05acac16a3769c9b9b0fd94a019b44636e7671c3b7c475d68e4e10f659fbba` | passed | Exact seed fixture only. |
| P6.02 | dbt OSS 2.0.11 | DuckDB | check snapshot, first load and changed version, active history | snapshot fixture through both CLIs | Run [#57](https://github.com/gventurasistemas/Buildra/actions/runs/51185270573), `7c224b8`; same DuckDB artifact above | passed | Exact check strategy/key scope only. |
| P6.03 | dbt OSS 2.0.11 | DuckDB | timestamp snapshot, changed version, tombstone and snapshot error behavior | `ConfiguredDbtReferenceMatchesNativeDuckDbTimestampTombstoneAndErrorAsync`; dbt snapshots and DataBuildra DuckDB snapshot adapter against isolated source databases | Run [#51609097933](https://github.com/gventurasistemas/Buildra/actions/runs/51609097933), `e979b40`; artifact `parity-duckdb-results`, TRX 37/37 passed | passed | Exact timestamp/tombstone/error fixture; `dbt_is_deleted` is cast to boolean for type normalization, and other snapshot strategies remain outside scope. |
| P6.04 | native contract only | SQL Server | snapshot execution | adapter explicitly does not advertise snapshot execution | no dbt differential run | unsupported | Not a failed parity claim; capability is outside the declared adapter contract. |
| P6.05 | dbt OSS 2.0.11 | DuckDB | freshness/SLA and null behavior | `ConfiguredDbtReferenceMatchesNativeDuckDbFreshnessStatusesAndNullAsync`; dbt `freshness --resource-type source` and DataBuildra `freshness` against isolated DuckDB files | Run [#51959343764](https://github.com/gventurasistemas/Buildra/actions/runs/51959343764), `9f62382`; artifact `parity-duckdb-results`, `sha256:e2ef6453cb859e203918b2e209d9ba308a4df473da33b372f95e1e70e9629dbd`; TRX 38/38 passed | passed | Exact fresh/warn/null fixture only. dbt v2 config is nested under `config:` and `run_results.json` is accepted when `sources.json` is absent. |
| P7.01 | dbt OSS 2.0.11 | DuckDB | `not_null` failure and repair | configured compatibility failure/recovery fixture | Run [#195](https://github.com/gventurasistemas/Buildra/actions/runs/51198557240), `86687a3`; artifact audit recorded 15/15, digest not recorded | passed | Exact test and recovery path only. |
| P7.02 | dbt OSS 2.0.11 | DuckDB | `unique` failure and recovery | bilateral unique fixture | Run [#201](https://github.com/gventurasistemas/Buildra/actions/runs/51204774965), `3aae542`; digest not recorded | passed | Exact fixture only. |
| P7.03 | dbt OSS 2.0.11 | DuckDB | singular test failure and recovery | bilateral singular fixture | Run [#203](https://github.com/gventurasistemas/Buildra/actions/runs/51206141973), `ab44d27`; digest not recorded | passed | Exact fixture only. |
| P7.04 | dbt OSS 2.0.11 | DuckDB | pre-hook and post-hook markers | bilateral hook fixtures | Runs [#205](https://github.com/gventurasistemas/Buildra/actions/runs/51207707129)/[#207](https://github.com/gventurasistemas/Buildra/actions/runs/51208536589), `c73a45e`/`49672ea`; digests not recorded | passed | Hook cases only; no general cancellation claim. |
| P7.05 | dbt OSS 2.0.11 | DuckDB | `store_failures` and materialized failure relation | bilateral store-failures fixture | Run [#209](https://github.com/gventurasistemas/Buildra/actions/runs/51209331072), `3a18499`; digest not recorded | passed | Exact `not_null` store-failure path only. |
| P7.06 | dbt OSS 2.0.11 | DuckDB | `accepted_values` failure and recovery | bilateral accepted-values fixture | Run [#211](https://github.com/gventurasistemas/Buildra/actions/runs/51212826277), `ad901a6`; digest not recorded | passed | Exact fixture only. |
| P7.07 | dbt OSS 2.0.11 | DuckDB | `relationships` failure and recovery | bilateral relationships fixture | Run [#213](https://github.com/gventurasistemas/Buildra/actions/runs/51214575590), `b43b2a5`; digest not recorded | passed | Exact fixture only. |
| P8.01 | dbt Core 1.12.3 + dbt-postgres 1.11.0 | PostgreSQL 17 | minimum view `select 1 as id`, isolated schemas, SQL/schema/row/artifacts | PostgreSQL bilateral view fixture | Run [#42](https://github.com/gventurasistemas/Buildra/actions/runs/51135633386), `d5f6df7`; PostgreSQL `sha256:b5ce81e1c1140251566bc1e86dc22038d85417c5cf44a9ac333a2806f19a26ec` | passed | One v1 view cell; not broad PostgreSQL parity. |
| P8.02 | dbt Core 1.12.3 + dbt-sqlserver 1.12.3 | SQL Server 2022 | minimum view `select 1 as id`, `dbo.orders:id:int`, row 1 and artifacts | SQL Server bilateral view fixture | Run [#42](https://github.com/gventurasistemas/Buildra/actions/runs/51135633386), `d5f6df7`; SQL Server `sha256:c0ed118cab010232509f16d1b71478a2428f4b46f18a72d63c74ea96fa2c8091` | passed | One view cell; not broad SQL Server parity. |
| P8.03 | dbt Core 1.8.2 + dbt-postgres 1.8.2 | PostgreSQL 17 | orders snapshot: first load, selected second load, active/history, schema/rows/artifacts | `p41-11-dbt-postgres`; seed/run/snapshot/test on both engines; comparator status JSON | Run [#91](https://github.com/gventurasistemas/Buildra/actions/runs/51467045126), `19110c1`; PostgreSQL `sha256:103acd26820271318e6dd99805a0fd1fa6124bfc28cfb627a5873ada0bab9a93` | passed | Exact corrected two-load fixture; does not replace the broader P8 matrix. |
| P8.04 | dbt Core 1.8.2 + dbt-postgres 1.8.2 | PostgreSQL 17 | `accepted_values` failure/recovery fixture | bilateral quality fixture and status JSON | Run [#66](https://github.com/gventurasistemas/Buildra/actions/runs/51226314196), `45d3360`; PostgreSQL `sha256:e660661397f5ca77149a3d0dde77b2ca2ef2f1bc0363f33d6186530e19889363` | passed | Exact quality test only. |
| P8.05 | dbt Core 1.8.2 + dbt-postgres 1.8.2 | PostgreSQL 17 | incremental fixture, two loads and final comparison | bilateral incremental fixture | Run [#67](https://github.com/gventurasistemas/Buildra/actions/runs/51226938924), `38bc9dd`; artifact digest not recorded in current audit | passed | Exact incremental strategy/fixture only. |
| P8.06 | dbt Core 1.8.2 + dbt-postgres 1.8.2 | PostgreSQL 17 | CSV seed and consumer model | bilateral seed fixture, schema/rows and status JSON | Run [#74](https://github.com/gventurasistemas/Buildra/actions/runs/51326525542), `c72d723`; PostgreSQL `sha256:fb46dabd3f13794949c120d2d6d8425a8293a098b076dda8918427b3dc960455` | passed | Exact seed fixture only. |
| P8.07 | dbt Core 1.8.2 + dbt-postgres 1.8.2 | PostgreSQL 17 | two-model `ref`/DAG (`base_orders -> orders`), isolated schemas, SQL/schema/rows | `p41-12-dbt-postgres-ref`; reference dbt run/compile and candidate DataBuildra run/compile; status JSON | Run [#103](https://github.com/gventurasistemas/Buildra/actions/runs/51480363999), `f68e778`; PostgreSQL `sha256:fe797d44bc228a45f0ee3210c50c8c1c285f1bf8e36dae33659d0522f24e307a` | passed | Exact two-model DAG fixture only; snapshot history is not part of this cell. |
| P8.08 | dbt Core 1.8.2 + dbt-postgres 1.8.2 | PostgreSQL 17 | `not_null` failure and repair, final schema/rows and differential comparison | `p41-13-dbt-postgres-not-null`; reference dbt and candidate DataBuildra run/test, repair and comparator | Run [#105](https://github.com/gventurasistemas/Buildra/actions/runs/51481399723), `5b6054b`; artifact `sha256:83a4ca100be7eafef97dd7c07da1cf9f612ab94a903116df1acde2ba86200605` | passed | Exact failure/recovery fixture only; global run remains blocked by unrelated legacy differential jobs. |
| P8.09 | dbt Core 1.8.2 + dbt-postgres 1.8.2 | PostgreSQL 17 | `source('raw','orders')`, external source relation, isolated output schemas, SQL/schema/rows | `p41-14-dbt-postgres-source`; reference dbt and candidate DataBuildra run/compile with common immutable source and differential comparator | Run [#108](https://github.com/gventurasistemas/Buildra/actions/runs/51482882905), `ded20d4`; artifact `sha256:a453366fec76504b2605d4b27b266eae92d4c38698e390e8a0b0aacaf975b785` | passed | Exact source fixture only; three-part database qualification normalized in comparator; global legacy jobs remain failed. |
| P8.10 | dbt Core 1.8.2 + dbt-postgres 1.8.2 | PostgreSQL 17 | `table` materialization, run/compile, isolated schemas, SQL/schema/rows | `p41-15-dbt-postgres-table`; reference dbt and candidate DataBuildra run/compile with differential comparator | Run [#110](https://github.com/gventurasistemas/Buildra/actions/runs/51483700740), `3d80d36`; artifact `sha256:8df0aaeff0d6e3cbac3bd15c83b12818edae11e441e2b3378be1eefb07fadd52` | passed | Exact table fixture only; global legacy jobs remain failed. |
| P8.11 | dbt Core 1.8.2 + dbt-postgres 1.8.2 | PostgreSQL 17 | source freshness/SLA, isolated source schemas, status and `loaded_at` | `p41-16-dbt-postgres-freshness`; dbt `source freshness` and candidate `freshness` executed against identical rows, with independent status JSON comparison | Run [#118](https://github.com/gventurasistemas/Buildra/actions/runs/51488137218), `5577665`; artifact `sha256:e757d6877f40553a3b67fb684cc570c0fc334d7f44663d9f2b413c088a2c84ce` | passed | Exact freshness fixture only; reference/candidate exits 0, both fresh, identical UTC `loaded_at`; global legacy jobs remain failed. |
| P8.12 | dbt Core 1.12.3 + dbt-sqlserver 1.12.3 | SQL Server 2022 | `table` materialization, isolated schemas, schema/rows and differential comparison | `p41-17-dbt-sqlserver-table`; reference and candidate executed with independent snapshots and comparator | Run [#126](https://github.com/gventurasistemas/Buildra/actions/runs/51495314833), commit `12e16a5`; artifact `parity-sqlserver-table-results`, digest `F9B98AAAB7954F15504AB3789CBD95029623C8871FA9942C3EBAD2FC1F3A3D44`; `status.json` has both exits 0 and `sql_equal=true`, `schema_equal=true`, `rows_equal=true` | passed | Exact SQL Server `table` fixture only; the global workflow remains failed in the unrelated legacy `differential-sqlserver` job. |
| P8.NATIVE | native contracts | PostgreSQL, SQL Server, DuckDB | physical adapters, freshness, hooks and quality contracts without dbt reference | native test suites and disposable DB checks | individual native runs; no differential artifact | native | Must remain separate from differential inventory. |
| HIST-PG-90 | dbt Core 1.8.2 + dbt-postgres 1.8.2 | PostgreSQL 17 | candidate snapshot failure before correction | Run #90 `Execute PostgreSQL candidate` | Run [#90](https://github.com/gventurasistemas/Buildra/actions/runs/51426859309), `2c3c7cc`; artifact presence not accepted as proof | failed (historical) | Superseded by Run #91; retained for diagnosis, never counted as current pass. |
| RELEASE | release audit requirements | all | public package/tag/release, security/dependency review, human approval and rollback | `docs/RELEASE_AUDIT.md` | no release run/tag/package | not-tested | Explicit NO-GO; no publication is authorized by this inventory. |

The matrix is a denominator for this prompt, not a compatibility promise. The
mandatory global gate remains **NO-GO** while the `partial`, `not-tested`,
`unsupported` and release rows remain unresolved or explicitly out of scope.

## Prompt 8 — decisão final da demanda (24/12/2026)

The exact candidate commit `9d8b40e` was rechecked by [P41 release gate run
51596646345](https://github.com/gventurasistemas/Buildra/actions/runs/51596646345):
425/425 configured tests passed with zero skipped, clean installation passed on
Ubuntu and Windows, Docker smoke passed, and OIDC/SLSA provenance verified the
workflow, branch and commit. This is release-gate evidence, not differential
parity evidence.

The reconciled denominator remains 34 rows: 24 `passed`, 7 `not-tested`, 1
`unsupported`, 1 `native-only` and 1 historical `failed`.
Native-only rows remain outside the differential denominator for promotion and
no row is broadened beyond its named fixture. Therefore the final decision is
**NO-GO for global parity**. The independent release decision is also
**NO-GO**: public publication still lacks human legal/brand approval and has
no authorization for tag/release/publication. Historical technical GO P41.39
remains separate.

## Atualização de célula P4.04 — configuração inline (24/12/2026)

O guard negativo `InlineConfigReferenceRejectionRemainsNotTestedAsync` passou no
[Run #51604943687](https://github.com/gventurasistemas/Buildra/actions/runs/51604943687),
commit `6638cf5`; o TRX DuckDB registrou 34/34 aprovados e zero ignorados. Na
fixture exata, dbt OSS 2.0.11 retornou exit code não zero para
`{% config(materialized='table') %}`, enquanto o DataBuildra retornou 0 no
compile. O resultado foi classificado como `DifferentialHarness.NotTested`.

Isso documenta a rejeição da sintaxe pela referência, não uma comparação de
equivalência. A linha P4.04 permanece `not-tested` e o denominador continua 34
linhas: 24 `passed`, 7 `not-tested`, 1 `unsupported`, 1 `native-only` e 1
`failed` histórica.

## Atualização de célula P4.05 — diagnósticos de relação inexistente (24/12/2026)

No [Run #51606160190](https://github.com/gventurasistemas/Buildra/actions/runs/51606160190),
commit `7df834c`, a fixture executou dbt OSS 2.0.11 e DataBuildra em DuckDBs
isolados. O TRX do job DuckDB registrou 35/35 aprovados e zero ignorados. O
`run` de ambos retornou exit code não zero, saída diagnóstica não vazia e o
marcador estável de relação inexistente.

P4.05 é `passed` somente para essa semântica de falha. Mensagens textuais
completas, códigos específicos e outras classes de erro continuam fora da
afirmação.

O denominador atual da matriz é 34 linhas: 27 `passed`, 4 `not-tested`, 1
`unsupported`, 1 `native-only` e 1 `failed` histórica.

## Atualização de célula P5.07 — ephemeral (24/12/2026)

No [Run #51607541194](https://github.com/gventurasistemas/Buildra/actions/runs/51607541194),
commit `9f588c3`, dbt OSS 2.0.11 e DataBuildra executaram um modelo ephemeral
referenciado por um consumidor table em DuckDBs isolados. O TRX do job DuckDB
registrou 36/36 aprovados e zero ignorados. O schema e as linhas do consumidor
foram equivalentes, ambos retornaram exit code 0 e nenhuma relação física do
modelo ephemeral foi encontrada.

P5.07 é `passed` somente para essa fixture; não generaliza materializações,
adapters ou grafos além do caso observado.

## Atualização de célula P6.03 — timestamp, tombstone e erro (24/12/2026)

Após duas execuções diagnósticas, a fixture passou no [Run
#51609097933](https://github.com/gventurasistemas/Buildra/actions/runs/51609097933),
commit `e979b40`; o workflow completo passou e o TRX DuckDB registrou 37/37
testes aprovados e zero ignorados. dbt OSS 2.0.11 e o adapter DuckDB do
DataBuildra compararam duas versões timestamp, a deleção com novo registro
`is_deleted`, e uma execução inválida por coluna ausente; os dois lados
falharam na etapa inválida.

O campo `dbt_is_deleted` foi convertido para booleano no SELECT comparador,
normalização de tipo observável, sem alterar valores ou multiplicidade. P6.03 é
`passed` somente para essa fixture; outras estratégias e adapters permanecem
fora da afirmação.

## Bloqueio de P6.05 — freshness DuckDB (24/12/2026)

A fixture guard foi preparada para estados fresh, warn e nulo, com DuckDBs
isolados e os comandos dbt `source freshness` e DataBuildra `freshness`. No
[Run #51613749728](https://github.com/gventurasistemas/Buildra/actions/runs/51613749728),
o dbt OSS 2.0.11 retornou exit code 1 no estado fresh e não produziu
`sources.json`; sem o artefato de referência não existe comparação verificável.

O teste foi deixado explicitamente `Skip` com esse bloqueio, sem converter a
falha em sucesso. P6.05 permanece `not-tested`; o denominador não muda.

## Atualização de P4.04 — rejeição bilateral da statement config (26/12/2026)

O parser deixou de aceitar `{% config(...) %}` como statement e as fixtures
internas foram migradas para a expressão dbt válida `{{ config(...) }}`. No
[Run #51957997525](https://github.com/gventurasistemas/Buildra/actions/runs/51957997525),
commit `2231ade`, os 10 jobs passaram. O TRX DuckDB registrou 37/37 testes
executados e aprovados, um ignorado, e a fixture
`InlineConfigStatementIsRejectedByBothEnginesAsync` confirmou exit code não
zero nos dois motores e diagnóstico contendo `config` no candidato.

P4.04 é `passed` somente como rejeição da statement inválida; não é promoção
de configuração inline além da forma e das fixtures explicitamente cobertas.
O denominador atual é 34 linhas: 28 `passed`, 3 `not-tested`, 1 `unsupported`,
1 `native-only` e 1 falha histórica.

## Atualização de P6.05 — freshness DuckDB (26/12/2026)

A fixture foi corrigida para o contrato dbt v2: `freshness` e
`loaded_at_field` ficaram sob `config:`, e a referência executou
`dbt freshness --resource-type source`. No [Run #51959343764](https://github.com/gventurasistemas/Buildra/actions/runs/51959343764),
commit `9f62382`, os 10 jobs passaram. O TRX DuckDB registrou 38/38 aprovados
e a fixture comparou os estados fresh, warn e nulo entre dbt OSS 2.0.11 e
DataBuildra em bancos isolados.

O leitor aceita `sources.json` ou o `run_results.json` emitido pela referência
v2 e normaliza apenas a capitalização/representação textual do status. P6.05 é
`passed` somente nessa fixture; a recontagem verificável da matriz canônica é
39 linhas: 35 `passed`, 1 `not-tested` (`RELEASE`), 1 `unsupported`, 1
`native-only` e 1 falha histórica.
