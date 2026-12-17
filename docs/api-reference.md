# API and SDK reference

Public SDK contracts are under `src/DataBuildra.Sdk` and cover loading,
compilation, graphs, planning, execution, artifacts, state, and adapter
factories. The HTTP API is under `src/DataBuildra.Api`; health endpoints are
`/health/live` and `/health/ready`. API execution uses the same engine contracts
as the CLI. Observability is opt-in and no external telemetry is enabled by default.
