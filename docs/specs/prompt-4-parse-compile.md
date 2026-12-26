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
| filtros `trim/lower/upper/range/join` | `ConfiguredDbtReferenceMatchesDataBuildraCliForFilterSemanticsAsync`; dbt e DataBuildra em DuckDBs separados, SQL/schema/rows/exit codes/artefatos | passed | Fixture exata; não cobre `map/select/reject` nem todos os filtros. Run [#51602864588](https://github.com/gventurasistemas/Buildra/actions/runs/51602864588), commit `656dc09`; artefato `parity-duckdb-results`, `sha256:cee61a957dd9d43b413a0a888830892e405a269b64b7033e7d70e033bfe0ea87`. |
| rejeição de statement `{% config %}` | `InlineConfigStatementIsRejectedByBothEnginesAsync` | passed | Run [#51957997525](https://github.com/gventurasistemas/Buildra/actions/runs/51957997525), commit `2231ade`; ambos os compiladores retornaram exit code não zero. A forma dbt válida é a expressão `{{ config(...) }}` e permanece em fixtures de escopo separado. |
| diagnósticos de erro | `ConfiguredDbtReferenceAndDataBuildraReportComparableMissingRelationDiagnosticsAsync`; ambos executam `run` contra DuckDBs isolados | passed | Somente relação inexistente: compara exit code não zero, diagnóstico não vazio e marcador estável; não cobre mensagens byte-a-byte, códigos específicos ou todas as classes. Run [#51606160190](https://github.com/gventurasistemas/Buildra/actions/runs/51606160190), commit `7df834c`; TRX 35/35. |

Em 24/12/2026, a nova fixture CLI-to-CLI de filtros passou no run remoto
`#51602864588`; o TRX do job DuckDB teve 33/33 aprovados e zero ignorados.
Os dois testes CLI-to-CLI anteriores e esta célula passaram no escopo exato.
Qualquer linha
fora da tabela permanece `not-tested`; a matriz não afirma equivalência global.

O resultado não promove filtros nativos fora da fixture: `map`, `select` e
`reject` continuam sem evidência diferencial nesta etapa.

P4.05 passou no run remoto `#51606160190`, somente para a fixture de relação
inexistente: dbt e DataBuildra retornaram exit code não zero e produziram
diagnósticos não vazios com o marcador da relação ausente. Isso não generaliza
para outras mensagens, códigos ou categorias de erro.

O guard de P4.04 também passou no [Run
#51604943687](https://github.com/gventurasistemas/Buildra/actions/runs/51604943687)
(34/34 no TRX DuckDB). A referência dbt rejeitou `{% config %}` com exit code
não zero e o DataBuildra aceitou o compile com exit code 0; por isso o teste
foi mantido como `NotTested`. A diferença de aceitação não constitui evidência
de paridade nem promoveu a célula naquele run. A forma documentada pelo próprio
renderer para dbt é `{{ config(...) }}`; ela aparece apenas em fixtures com
escopo separado. Em 26/12/2026, a correção do parser alinhou a rejeição da
statement: o Run [#51957997525](https://github.com/gventurasistemas/Buildra/actions/runs/51957997525)
passou nos 10 jobs e a fixture negativa confirmou ambos os motores com exit
code não zero. P4.04 é `passed` somente nessa semântica de rejeição.
