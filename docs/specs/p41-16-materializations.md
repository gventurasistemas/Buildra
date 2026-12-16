# P41.16 — materializações SQL eficientes

## SDD e escopo

O caminho compartilhado em `TransactionalMaterialization` mantém a sessão e a
transação abertas durante descoberta, staging e promoção. Tabelas usam staging
seguido de rename atômico; views usam `CREATE OR REPLACE VIEW`; incrementais
usam `append`, `upsert` ou `delete+insert` com chaves validadas. `full-refresh`
de uma incremental reutiliza a promoção de tabela. SQL de valores continua
parametrizado onde há valores externos e identifiers passam pelo dialeto.

## Evidência TDD/física

`MaterializationPhysicalTests.DuckDbCoversTableIncrementalFullRefreshAndRollbackAtomically`
passou 1/1 em Release. A fixture descartável DuckDB demonstrou primeira carga,
incremental append, upsert, delete+insert, full-refresh e falha durante staging
sem perder a tabela anterior. A expectativa de `delete+insert` foi alinhada à
semântica de dbt: somente chaves presentes no lote são substituídas; registros
ausentes não são apagados.

O teste existente de compatibilidade diferencial DuckDB permanece disponível
em `DataBuildra.CompatibilityTests`; a execução depende da referência dbt OSS
fixada no ambiente e não foi contada quando indisponível. Não foi usado banco de
produção.

## Medição e limites

O teste físico foi executado em Release e o build da solução com
`--no-restore --warnaserror -m:1` passou com 0 avisos/erros. O tempo reportado
é o tempo do teste/fixture, não uma alegação de superioridade: não há baseline
de plano de execução PostgreSQL/SQL Server disponível nesta máquina. A
implementação preserva rollback e separa o tempo de banco do scheduler apenas
no nível de `AdapterMetrics`; profiling comparativo entre dialetos fica para
quando houver fixtures descartáveis correspondentes.
