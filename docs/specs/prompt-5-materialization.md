# Prompt 5 - matriz diferencial de materialização

Referência: dbt OSS 2.0.11 e DuckDB descartável. Em 21/12/2026,
`ConfiguredDbtReferenceMatchesNativeDuckDbIncrementalDataAsync` passou 1/1:
duas cargas `delete+insert` com chave `id` produziram schema e multiset final
iguais no dbt e no adapter nativo.

| Cenário | Estado | Evidência/limite |
|---|---|---|
| incremental `delete+insert` em duas cargas | partial | Execução diferencial DuckDB aprovada; não generaliza estratégias. |
| table e view, execução única | passed | Run #126, commit `5c14928`; a nova fixture executou dbt OSS 2.0.11 e DataBuildra em bancos DuckDB separados e comparou schema e multiset de linhas para os dois modelos. O TRX remoto teve 23/23 testes aprovados; SHA-256 `97B77A3DC6574B171C3B8580B735520EFE346D7D8D9B66B7F2338D4FC8E7F3FA`. |
| full-refresh, append, upsert/merge e rollback | not-tested diferencialmente | Há contratos físicos nativos; ainda não houve a mesma fixture dbt executada. |
| ephemeral | not-tested diferencialmente | Há compilação/CTE nativa; sem cenário dbt físico comparado. |

Nenhuma perda de linha, divergência de schema ou chave foi normalizada na
comparação executada. PostgreSQL e SQL Server não entram nesta célula.
