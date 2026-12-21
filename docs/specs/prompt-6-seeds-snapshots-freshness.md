# Prompt 6 - matriz diferencial de seeds, snapshots e freshness

Referência: dbt OSS 2.0.11/DuckDB descartável. Em 21/12/2026, os testes de
seed CSV e snapshot check passaram 2/2.

| Cenário | Estado | Evidência/limite |
|---|---|---|
| seed CSV | partial | Schema e multiset de linhas equivalentes em DuckDB. |
| snapshot check, primeira carga e alteração | partial | Duas versões de uma chave; id, checksum e versão ativa. |
| snapshot timestamp, tombstone e erro | not-tested diferencialmente | Contratos nativos não são equivalência dbt. |
| freshness/SLA/nulo | not-tested diferencialmente | Leitura UTC nativa; não há fixture dbt comparável. |

Nomes internos de validade do snapshot são projetados para chave, checksum e
estado ativo; timestamps físicos não são tratados como identidade.
