# Prompt 7 - matriz diferencial de qualidade, hooks e falhas

Em 21/12/2026, `ConfiguredDbtReferenceMatchesNativeTestFailureAndRecoveryAsync`
passou 1/1 com dbt OSS 2.0.11 e DuckDB descartável: `not_null` falhou para
uma linha nula e passou após reparo nos dois lados.

| Cenário | Estado | Limite |
|---|---|---|
| `not_null`, falha e reparo | partial | Execução diferencial DuckDB. |
| `unique`, `accepted_values`, singular, hooks, store failures, cancelamento | not-tested diferencialmente | Cobertura física/nativa, sem a mesma fixture dbt executada. |

Status e linhas de falha são comparados somente no cenário executado. Nenhum
contrato nativo é promovido a equivalência dbt sem a execução correspondente.
