# Prompt 6 - matriz diferencial de seeds, snapshots e freshness

Referência: dbt OSS 2.0.11/DuckDB descartável. Em 21/12/2026, os testes de
seed CSV e snapshot check passaram 2/2.

| Cenário | Estado | Evidência/limite |
|---|---|---|
| seed CSV | partial | Schema e multiset de linhas equivalentes em DuckDB. |
| snapshot check, primeira carga e alteração | partial | Duas versões de uma chave; id, checksum e versão ativa. |
| snapshot timestamp, tombstone e erro | passed | Run [#51609097933](https://github.com/gventurasistemas/Buildra/actions/runs/51609097933), commit `e979b40`; dbt OSS 2.0.11 e o adapter DuckDB compararam duas versões timestamp, deleção/tombstone e falha por coluna ausente em bancos isolados; TRX 37/37. `dbt_is_deleted` foi convertido a booleano no comparador. Fixture exata; outras estratégias/adapters não são promovidos. |
| freshness/SLA/nulo | not-tested diferencialmente | A fixture fresh/warn/nulo foi preparada, mas dbt OSS 2.0.11 em DuckDB retornou exit code 1 sem gerar `sources.json` no [Run #51613749728](https://github.com/gventurasistemas/Buildra/actions/runs/51613749728); sem artefato de referência não há comparação. |

Nomes internos de validade do snapshot são projetados para chave, checksum e
estado ativo; timestamps físicos não são tratados como identidade.
