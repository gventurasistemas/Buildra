# Prompt 8 - matriz por adapter

| Adapter | Referência/banco | Fixture/evidência | Resultado | Limite |
|---|---|---|---|---|
| DuckDB | dbt OSS 2.0.11 / arquivos descartáveis | Prompts 4-7; freshness físico nativo reexecutado | differential parcial + native | Único adapter com dbt executado. |
| PostgreSQL | PostgreSQL 17 descartável | contratos físicos registrados em P41.18 | native | Nenhuma fixture dbt PostgreSQL executada. |
| SQL Server | `SQLEXPRESS02` descartável histórico | contratos físicos registrados em P41.17/P41.18 | native | Nenhuma fixture dbt SQL Server executada; não reexecutado nesta etapa. |

Em 21/12/2026, `DuckDbTests.PhysicalFreshnessReadsUtcSourceTimestampAsync`
passou 1/1. PostgreSQL e SQL Server permanecem `not-tested` diferencialmente;
evidência nativa não é contada como equivalência dbt.
