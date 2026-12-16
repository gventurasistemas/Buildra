# P41.18 — snapshots, freshness e qualidade

A auditoria confirmou que DuckDB e PostgreSQL executam SCD2 em transação,
incluindo primeira carga, repetição idempotente, mudança de checksum,
`Ignore`/`Tombstone` e estratégia timestamp. Freshness normaliza timestamps para
UTC. Hooks e testes de qualidade usam os contratos de adapter existentes, com
falhas armazenáveis somente quando o adapter/capability permite.

Evidência física: `DuckDbTests` passou 9/9 e `PostgreSqlTests` passou 9/9 em
PostgreSQL 17 descartável. Os cenários cobrem snapshots multi-run, tombstone,
timestamp antigo/novo, freshness UTC, qualidade e hooks. O container foi
removido após os testes. A CLI já expõe snapshot/freshness; o scheduler mantém
ordem e cancelamento.

SQL Server possui renderização e execução transacional de snapshot. A fixture
local `SqlServerAdapterTests.SnapshotRunsTwiceAndClosesPriorVersionPhysically`
passou 1/1 contra `localhost\\SQLEXPRESS02`, demonstrando duas versões e uma
versão ativa; o objeto foi removido ao final. Ainda não há matriz física SQL
Server equivalente para qualidade/freshness/hooks, limitação mantida explícita.

Após a fixture adicional, `SqlServerAdapterTests` passou 7/7 em Release,
incluindo snapshot, freshness UTC, qualidade (`accepted_values`) e hook físico.
O diferencial P41 é delimitado ao mesmo cenário SCD2 executado nos três
adapters, comparando quantidade de versões, versão ativa e fechamento da versão
anterior; diferenças internas de timestamp são normalizadas para UTC. Não se
afirma paridade universal de dbt para recursos fora desse cenário.
