# API v1 e metadados (P29)

## Contrato observável

`GET /openapi/v1.json` publica o contrato OpenAPI. A API expõe `GET` e `POST /api/v1/projects/`, `POST /api/v1/runs`, `GET /api/v1/runs/{id}/events`, leitura do grafo, resultados de testes/freshness e agenda por projeto.

O corpo de criação de projeto aceita somente `name`; propriedades desconhecidas são ignoradas e nunca são devolvidas. A criação de run exige um projeto existente e uma `idempotencyKey` limitada a 128 caracteres. Repetir a mesma chave devolve o mesmo run. O stream SSE emite o estado atual do run, sem segredo ou configuração de conexão.

## Persistência

Sem `DATABUILDRA_API_CONNECTION_STRING`, o host usa armazenamento em memória exclusivamente para desenvolvimento e testes HTTP. Com essa variável configurada, usa `PostgresMetadataStore`/`PostgresProjectInsightsStore`, Npgsql e Dapper, sempre com comandos parametrizados. As migrations versionadas `src/DataBuildra.Api/Migrations/001_initial.sql`, `002_dashboard_resources.sql` e `003_project_insights.sql` devem ser aplicadas por operação controlada antes de iniciar o host; elas criam os metadados de projetos/runs, conexões, agendas e o read-model de insights.

Em P33, as três migrations foram aplicadas com `ON_ERROR_STOP` em PostgreSQL 17 descartável. Um fluxo autenticado por token real do Keycloak gravou e releu projeto, conexão, agenda, run, DAG e freshness. A validação revelou e corrigiu a materialização de `timestamptz`: a camada Dapper usa rows internos com `DateTime` e converte explicitamente para os DTOs públicos `DateTimeOffset` em UTC.

## Dashboard P33

`GET /api/v1/connections` devolve somente metadados de conexão autorizados. `POST /api/v1/projects/{projectId}/connections` recebe `name`, `adapter` e `secretReference`. A referência deve ser um identificador de variável de ambiente; connection string, senha ou valor de segredo não são aceitos pelo contrato. O valor do secret é resolvido apenas no processo de execução, nunca pela API de dashboard.

`GET` e `POST /api/v1/projects/{projectId}/schedules` leem/criam agendas validadas pelo mesmo `CronSchedule` do scheduler: cron de cinco campos, com minuto/hora suportados e campos de dia `*`. A criação é auditada. O scheduler ainda não consome essa tabela: persistir a configuração de UI não é evidência de disparo de execução.

`POST /api/v1/projects/{projectId}/schedules/{scheduleId}/run` solicita manualmente um run para uma agenda ativa. A chave é derivada de agenda e minuto UTC, portanto repetição no mesmo minuto retorna o mesmo run. Esse é o contrato que o futuro polling do Scheduler deve acionar; ainda não existe daemon de cron no host API.

`POST /api/v1/projects/{projectId}/artifacts` recebe um ou mais conteúdos JSON de `manifest.json`, `lineage.json`, `freshness.json` e `run_results.json` já publicados por uma execução confiável. A API valida os schemas versionados de manifest/resultados e extrai somente o read-model de DAG, políticas de freshness e resultados; ela não devolve nem persiste o JSON bruto. Os `GET` de graph, freshness e tests leem esse modelo. Em desenvolvimento/teste ele fica em memória; com `DATABUILDRA_API_CONNECTION_STRING`, a migration `003_project_insights.sql` e `PostgresProjectInsightsStore` preservam as colunas derivadas JSONB por projeto.

Não há Entity Framework, nem Python, Rust ou dbt no runtime. A string de conexão não integra request/response, OpenAPI nem eventos SSE.
