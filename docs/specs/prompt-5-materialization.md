# Prompt 5 - matriz diferencial de materialização

Referência: dbt OSS 2.0.11 e DuckDB descartável. Em 21/12/2026,
`ConfiguredDbtReferenceMatchesNativeDuckDbIncrementalDataAsync` passou 1/1:
duas cargas `delete+insert` com chave `id` produziram schema e multiset final
iguais no dbt e no adapter nativo.

| Cenário | Estado | Evidência/limite |
|---|---|---|
| incremental `delete+insert` em duas cargas | partial | Execução diferencial DuckDB aprovada; não generaliza estratégias. |
| table, view, full-refresh, append, upsert/merge e rollback | not-tested diferencialmente | Há contratos físicos nativos; não houve a mesma fixture dbt executada. |
| ephemeral | not-tested diferencialmente | Há compilação/CTE nativa; sem cenário dbt físico comparado. |

Nenhuma perda de linha, divergência de schema ou chave foi normalizada na
comparação executada. PostgreSQL e SQL Server não entram nesta célula.
