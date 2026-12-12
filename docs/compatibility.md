# Compatibility matrix — pre-alpha

Last updated: 12/12/2026. No broad dbt compatibility is claimed. P28.01 audit is recorded in `docs/COMPATIBILITY_AUDIT.md` and its roadmap in `docs/COMPATIBILITY_ROADMAP.md`. `../dbt-main` is a read-only workspace declaring 2.0.11 but without Git metadata and divergent from the official tree. For P28.02 only, an isolated official dbt OSS 2.0.11 executable is configured for differential tests; identity, hashes and limits are in `docs/REFERENCE_ENVIRONMENT.md`. No local v1 source is available. Status definitions: `supported`, `partial`, `unsupported`, `not-tested`.

| Reference | Adapter | Feature/scenario | DataBuildra state | Compatibility status | Evidence / gap |
|---|---|---|---|---|---|
| Native | SQL Server | Literal `ref`/`source`, offline compile | Starter source + offline smoke | not-tested | Native behavior only; no differential fixture. |
| Native | SQL Server | Model DAG and stable order | Starter source + unit test | not-tested | No reference comparison. |
| Native | SQL Server | V1 session, TLS, quoting, catalog, staging/swap tables and ephemeral CTE | Source + unit tests | not-tested | Real SQL Server contract suite and DDL validation blocked: no authorized disposable connection/schema. |
| Native | SQL Server | Source metadata and freshness SLA | Source + unit tests | not-tested | Native UTC evaluator and generated `MAX(loaded_at)` query; no differential fixture or database execution. |
| Native | Any | Local packages, lockfile and plugin SDK | Source + unit/CLI smoke | not-tested | Native local-only contract; no remote registry, Git source or dbt comparison. |
| Native | PostgreSQL | Npgsql dialect, session contract and SQL plans | Source + unit tests | not-tested | No disposable PostgreSQL instance; no I/O or physical materialization evidence. |
| Native | DuckDB | Local dialect, plans and single-writer limit | Source + unit tests | not-tested | Session path/host integration and local database execution remain pending. |
| dbt v2 observable 2.0.11 | Any | Parse/compile/run/build | Reference inventory/architecture only | not-tested | P28 read-only audit: missing pinned commit, installed CLI/runtime and differential fixture execution. |
| dbt v1 | Any | Any | No local reference | not-tested | Source, commit and executable runtime unavailable. |

Planned import/export, Jinja subset, artifacts, state selection and adapters remain `not-tested` until P28 publishes fixtures and normalized results. Native artifacts must not be renamed to imply dbt compatibility.

P28.02 supplies a local harness with tested comparators (`docs/COMPATIBILITY_HARNESS.md`) and one real dbt OSS 2.0.11 differential fixture: a materialized model has matching normalized SQL, two-column schema and one data row in a disposable DuckDB database. This is evidence only for that fixture; the remaining matrix stays `not-tested` until each capability has a published, repeatable differential suite.

P28.05 adds a configured dbt OSS 2.0.11 compile comparison for lexical comment/whitespace removal only. The fixture `select 1 {# ignored lexical comment #} as id` produces matching visible SQL after tokenization and normalization. Token stream shape, spans, strings and operators are native unit-test evidence; dbt CLI does not expose MiniJinja tokens, so they are not claimed as a direct runtime comparison.

P28.11 adds a configured dbt OSS 2.0.11 compile comparison for `trim`, `lower`, `upper`, `range` and `join`. The published `filter_semantics.sql` fixture has matching normalized SQL from the native parser, bytecode compiler and VM. Collection filters (`map`, `select`, `reject`) are native tested only; they remain outside the differential claim until a matching reference fixture is added.

P28.12 adds configured dbt OSS 2.0.11 compile comparisons for macro arguments/defaults, local scope, finite recursion and `call`/`caller`. The four published macro fixtures have matching normalized SQL. Unknown named arguments are observed as accepted with an undefined missing parameter; recursion limit and duplicate/excessive arguments are native negative coverage only. Imports, inheritance and template loaders remain `not-tested` until P28.13.
