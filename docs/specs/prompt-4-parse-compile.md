# Prompt 4 - matriz diferencial de parse e compile

Referência: dbt OSS 2.0.11 fixado em `docs/REFERENCE_ENVIRONMENT.md`.
Adapter/banco: DuckDB descartável. A comparação usa SQL com a normalização
restrita do Prompt 3, DAG e resultados observáveis quando a fixture os expõe.

| Recurso | Fixture/teste executado | Resultado | Limite |
|---|---|---|---|
| `ref` e DAG | `ImportedDbtProjectRunsThroughBothClisWithEquivalentDagSqlDataAndTestsAsync` | supported para a fixture | Dois modelos table; não é seletor geral. |
| `source` | mesmo teste | supported para a fixture | Uma fonte DuckDB. |
| `var` e macro local | mesmo teste | supported para a fixture | Um var escalar e uma macro local. |
| alias, schema, `this` | `ImportedDbtProjectResolvesProjectPathAndInlineRelationsEquivalentlyAsync` | supported para a fixture | Configuração de projeto/caminho somente. |
| filtros `trim/lower/upper/range/join` | `ConfiguredDbtReferenceAgreesOnFiltersAndFunctionAsync` histórico | partial | Comparação de compile Jinja; não CLI-to-CLI para todos os filtros. |
| configuração inline `{% config %}` | probe dbt OSS 2.0.11 | not-tested | A referência rejeita a statement (`dbt1502`); não há equivalência declarada. |
| diagnósticos de erro | nenhuma fixture comparável publicada | not-tested | Mensagens/códigos não são normalizados nem comparados. |

Em 21/12/2026, os dois testes CLI-to-CLI acima passaram 2/2. Qualquer linha
fora da tabela permanece `not-tested`; a matriz não afirma equivalência global.
