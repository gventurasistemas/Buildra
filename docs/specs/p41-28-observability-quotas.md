# P41.28 — Observabilidade e quotas

O host API já mantém telemetria opt-in (`Observability:Enabled`), `ActivitySource`/`Meter` sem exportador externo por padrão, contador de requests com método/status de baixa cardinalidade e `ExecutionQuota` cancelável configurável. O Worker agora aplica `WorkerExecutionQuota` ao ciclo real de execução, com aquisição cancelável e liberação em `finally`, além de criar span `DataBuildra.Worker/worker.run` com run/worker/attempt. O readiness executa `SELECT 1` quando o store é PostgreSQL e responde 503 em falha/cancelamento.

Validação: Worker físico PostgreSQL 12/12, PostgreSQL/Scheduler físicos 15/15, `ApiTests` 15/15 e build Release 0/0. O dispatcher serializa `traceparent` e o Worker cria span consumidor com contexto pai e tags run/worker/attempt. Ausência de telemetria externa padrão preservada; exportadores continuam opt-in.
