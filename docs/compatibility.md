# Compatibility matrix — pre-alpha

Last updated: 12/12/2026. No dbt compatibility is claimed. P28.01 audit is recorded in `docs/COMPATIBILITY_AUDIT.md` and its roadmap in `docs/COMPATIBILITY_ROADMAP.md`. The only local reference is `../dbt-main`, observed as workspace version 2.0.11 without Git metadata or executable CLI; no local v1 source is available. Status definitions: `supported`, `partial`, `unsupported`, `not-tested`.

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

P28.02 supplies a local harness with tested comparators (`docs/COMPATIBILITY_HARNESS.md`), but no dbt reference result was executed because this workspace has no fixed executable runtime. The matrix remains `not-tested`.
