# P41.22 — API → fila → Worker → Engine

O endpoint `POST /api/v1/runs` agora cria o registro de metadados e despacha
atomicamente (no escopo do request) um payload sanitizado para `IRunQueue`, com
chave idempotente por execução. O cancelamento solicita também a fila; o
dispatcher mantém o vínculo run/API–run/fila durante a vida do host. A fila
PostgreSQL continua disponível para o Worker e a fila em memória é usada apenas
quando o host não tem conexão configurada. Projetos podem declarar `projectRoot`,
persistido no metadata store e aceito somente sob `DATABUILDRA_PROJECTS_ROOT`,
sem symlink/reparse point.

`ProjectEngineRunExecutor` agora carrega projetos nativos ou dbt, seleciona os
adapters built-in, compila a sessão compartilhada, executa o Engine e grava
`target/run_results.json` por escrita atômica. O payload não expõe o path no
contrato público de `RunResponse`; ele é anexado pelo dispatcher após a
autorização do projeto.

Evidência local: `ApiTests` 12/12 e `WorkerTests` 6/6 em Release. O E2E físico
`ProjectExecutorRunsNativeFixtureAgainstPostgresAndWritesArtifacts` passou 1/1
com PostgreSQL 17 descartável: API/queue → Worker → Engine materializou
`analytics.answer = 42`, atualizou status `succeeded` e escreveu
`target/run_results.json`. O container foi removido ao final.
