# P41.17 — seeds streaming e bulk

O primeiro corte desta etapa substitui o INSERT por linha do caminho DuckDB
por lotes de até 256 linhas e usa `SqlBulkCopy` transacional no SQL Server.
Cada valor continua sendo provider value nomeado;
nenhum valor do CSV é concatenado em SQL. A transação de substituição permanece
atômica e a inferência de tipos/validação de schema não foi alterada.

`SeedTests` + `MaterializationPhysicalTests` passaram 10/10 em Release: 100.000
linhas processadas com estado de linha limitado, além de 10.000
linhas via `IAsyncEnumerable`, cancelamento durante a enumeração, 1.000 linhas
em lotes parametrizados, cancelamento antes da abertura, cancelamento no meio do
lote com rollback e materializações físicas regressivas. O caso de 1.000 linhas
confirmou 1.000 registros. O snapshot
de métricas ficou entre 1 e 10 comandos de escrita, em vez de 1.000 comandos,
demonstrando a redução de round-trips no adapter DuckDB.

O runner `scripts/performance/p41-17-seed-benchmark.ps1 -Rows 100000`
executou os testes em Release: 10/10, duração observada de 550 ms no runner
local, e gravou `docs/performance/p41-17-seed-benchmark.json`. A duração é um
baseline de fixture, não uma comparação de superioridade.

Reexecutado com `-Rows 1000000`: 10/10, 7.070,96 ms no runner local. A fixture
física SQL Server (`SqlServerAdapterTests.StreamingSeedUsesBulkCopyAndCanBeReadBackPhysically`)
passou 1/1 contra `localhost\\SQLEXPRESS02`, com 1.000 linhas e limpeza do
objeto. `SeedTests.StreamingBenchmarkRecordsAllocationsAndWorkingSet` registrou
1M em 561,25 ms, 414.584.408 bytes alocados e delta de working set de 1.736.704
bytes em `docs/performance/p41-17-memory.json`; a alocação inclui a geração da
fixture e não é uma alegação de superioridade.

`SeedCsv.ReadAsync` agora lê o arquivo incrementalmente com `StreamReader`,
cancelamento e varredura sequencial; o contrato legado `SeedDocument` ainda
retém as linhas para compatibilidade. PostgreSQL ainda usa INSERT parametrizado
por linha. O contrato streaming agora é implementado pelos três adapters e o
CLI; o caminho legado permanece por compatibilidade.

`SeedCsv.ReadRowsAsync` fornece o caminho incremental sem construir
`SeedDocument`; `SeedTests` consumiu 10.000 linhas via `IAsyncEnumerable` e o
build Release passou sem avisos. O adapter legado ainda precisa aceitar esse
fluxo diretamente para que a redução de memória atravesse toda a execução.

O contrato opcional `IStreamingSeedAdapter` foi adicionado, o CLI faz análise
em primeira passagem (headers, tipos, contagem e hash) e carrega as linhas em
segunda passagem quando o adapter o implementa. DuckDB já implementa esse
contrato com batches transacionais; o teste físico correspondente passou 1/1.
PostgreSQL e SQL Server agora implementam o mesmo contrato streaming (lotes
parametrizados e `SqlBulkCopy`, respectivamente). A fixture PostgreSQL
descartável passou 9/9 (`DATABUILDRA_POSTGRES_TEST_CONNECTION` em container
PostgreSQL 17); o container foi removido após a execução. SQL Server não tem
instância descartável configurada nesta máquina.
