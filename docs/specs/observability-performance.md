# P36 — Observabilidade e performance

## Primeiro bloco: observabilidade opt-in e healthchecks

`DataBuildra.Api` expõe `/health/live` para liveness e `/health/ready` para
readiness da store de metadados. Instrumentação de requests usa `ActivitySource`
e `Meter` somente quando `Observability:Enabled=true`; o padrão permanece sem
telemetria externa. A métrica não inclui SQL, segredos ou PII.

O baseline reproduzível foi executado em 15/12/2026 com BenchmarkDotNet 0.14.0,
.NET 10.0.16, x64 RyuJIT AVX2, GC workstation concorrente e ShortRun (1
launch, 3 warmups, 3 iterações). O workload Jinja mediu Parse 1.909 us,
Compile 518.6 ns, RenderCold 9.837 us e RenderCachedBytecode 6.598 us.
O baseline anterior permanece em `docs/JINJA_COMPATIBILITY.md`.
`ExecutionQuota` aplica `Execution:MaxConcurrent` (padrão 4), rejeita valores
menores que 1 e libera slots com cancelamento explícito. A carga controlada de
32 requests concorrentes a `/health/live` retornou 200 em todos os casos.
