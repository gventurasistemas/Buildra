# Compatibility matrix — pre-alpha

Last updated: 13/12/2026. No broad dbt compatibility is claimed. P28.01 audit is recorded in `docs/COMPATIBILITY_AUDIT.md` and its roadmap in `docs/COMPATIBILITY_ROADMAP.md`. `../dbt-main` is a read-only workspace declaring 2.0.11 but without Git metadata and divergent from the official tree. For P28.02 only, an isolated official dbt OSS 2.0.11 executable is configured for differential tests; identity, hashes and limits are in `docs/REFERENCE_ENVIRONMENT.md`. No local v1 source is available. Status definitions: `supported`, `partial`, `unsupported`, `not-tested`.

| Reference | Adapter | Feature/scenario | DataBuildra state | Compatibility status | Evidence / gap |
|---|---|---|---|---|---|
| Native | SQL Server | Literal `ref`/`source`, offline compile | Starter source + offline smoke | not-tested | Native behavior only; no differential fixture. |
| Native | SQL Server | Model DAG and stable order | Starter source + unit test | not-tested | No reference comparison. |
| Native | SQL Server | V1 session, TLS, quoting, catalog, staging/swap tables and ephemeral CTE | Source + unit tests | not-tested | Real SQL Server contract suite and DDL validation blocked: no authorized disposable connection/schema. |
| Native | SQL Server | Source metadata and freshness SLA | Source + unit tests | not-tested | Native UTC evaluator and generated `MAX(loaded_at)` query; no differential fixture or database execution. |
| Native | Any | Local packages, lockfile and plugin SDK | Source + unit/CLI smoke | not-tested | Native local-only contract; no remote registry, Git source or dbt comparison. |
| Native | PostgreSQL | Session, catálogo, transação, view/table/incremental | Fonte + PostgreSQL 17 descartável | partial | P28.24 validou staging, promoção, upsert e rollback; não há diferencial dbt PostgreSQL nem execução SQL Server autorizada. |
| dbt v2 observable 2.0.11 | DuckDB | Incremental `delete+insert` com chave | Execução diferencial descartável | partial | Duas cargas reais do dbt OSS foram comparadas a duas cargas do adapter nativo por schema e multiset final. |
| Native | DuckDB | View/table/incremental | Fonte + fixture física descartável | partial | P28.24 valida append, upsert, delete+insert, schema estrito, chaves nulas/duplicadas/compostas, rollback e full-refresh. |
| dbt v2 observable 2.0.11 | Any | Parse/compile/run/build | Reference inventory/architecture only | not-tested | P28 read-only audit: missing pinned commit, installed CLI/runtime and differential fixture execution. |
| dbt v1 | Any | Any | No local reference | not-tested | Source, commit and executable runtime unavailable. |

Planned import/export, Jinja subset, artifacts, state selection and adapters remain `not-tested` until P28 publishes fixtures and normalized results. Native artifacts must not be renamed to imply dbt compatibility.

P28.02 supplies a local harness with tested comparators (`docs/COMPATIBILITY_HARNESS.md`) and one real dbt OSS 2.0.11 differential fixture: a materialized model has matching normalized SQL, two-column schema and one data row in a disposable DuckDB database. This is evidence only for that fixture; the remaining matrix stays `not-tested` until each capability has a published, repeatable differential suite.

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
