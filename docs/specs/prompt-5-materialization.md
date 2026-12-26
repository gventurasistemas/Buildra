# Prompt 5 - matriz diferencial de materialização

Referência: dbt OSS 2.0.11 e DuckDB descartável. Em 21/12/2026,
`ConfiguredDbtReferenceMatchesNativeDuckDbIncrementalDataAsync` passou 1/1:
duas cargas `delete+insert` com chave `id` produziram schema e multiset final
iguais no dbt e no adapter nativo.

| Cenário | Estado | Evidência/limite |
|---|---|---|
| incremental `delete+insert` em duas cargas | partial | Execução diferencial DuckDB aprovada; não generaliza estratégias. |
| table e view, execução única | passed | Run #126, commit `5c14928`; a nova fixture executou dbt OSS 2.0.11 e DataBuildra em bancos DuckDB separados e comparou schema e multiset de linhas para os dois modelos. O TRX remoto teve 23/23 testes aprovados; SHA-256 `97B77A3DC6574B171C3B8580B735520EFE346D7D8D9B66B7F2338D4FC8E7F3FA`. |
| full-refresh explícito | passed | Run #127, commit `ee15fc0`; dbt OSS 2.0.11 e DataBuildra executaram `run --full-refresh` em arquivos DuckDB separados e compararam schema/multiset final. TRX remoto 24/24, SHA-256 `F71A6F35D370B83758B3945BE9E3ED804C65113FBADF872E8775FF8A4C2EBF50`. |
| append | passed | Run #128, commit `6d159b5`; duas cargas reais executaram a estratégia dbt `append` e o caminho nativo em arquivos DuckDB separados, com schema/multiset final iguais. TRX remoto 25/25, SHA-256 `A0A9A3734E939134F39F7B26FE591C1E299F7CA4A05DD39EB424154BE5AED030`. |
| upsert/merge, duas cargas e chave `id` | passed | Run #130, commit `5b5e3e6`; dbt executou `merge` e o candidato executou `upsert`, com identidade canônica somente para a comparação observável de schema/multiset. TRX remoto 26/26, SHA-256 `09669B46D02F9598FDD1CC028046002037772C8D151AE5253DC48EC44CFC9C99`. |
| rollback após falha real, preservando carga anterior | passed | Run #131, commit `b9d98b4`; ambos executaram uma carga inicial, falharam em uma segunda execução e preservaram schema/multiset anterior. TRX remoto 27/27, SHA-256 `F1F4DADFEF5E9C6011C347470CC3DF8BBE99FA2615A7E4CCE47A92295C0C770C`. |
| ephemeral | passed | Run [#51607541194](https://github.com/gventurasistemas/Buildra/actions/runs/51607541194), commit `9f588c3`; dbt OSS 2.0.11 e DataBuildra executaram um ephemeral referenciado por consumidor table em DuckDBs separados. Schema/linhas do consumidor foram equivalentes, exit codes 0 e nenhuma relação física ephemeral foi criada; TRX 36/36. Fixture exata, sem generalização para outros grafos/adapters. |

Nenhuma perda de linha, divergência de schema ou chave foi normalizada na
comparação executada. PostgreSQL e SQL Server não entram nesta célula.
