# Prompt 10 — gate de paridade e release

Data da decisão: 21/12/2026. Referência: dbt OSS 2.0.11, commit
`32b858a762d6d41c4b254f837fc926587a14c8a2`, conforme
`docs/REFERENCE_ENVIRONMENT.md`.

## Matriz decisória

| Célula observável | Adapter | Evidência executável | Estado | Efeito no gate |
|---|---|---|---|---|
| Identidade da referência e smoke `parse`/`compile`/`run` | DuckDB | `scripts/verify-dbt-reference.ps1`; hashes, versão e fixture imutável | passed | Necessário, mas insuficiente para paridade. |
| Importação, `ref`, fonte, SQL, schema, dados e testes | DuckDB | `ImportedDbtProjectRunsThroughBothClisWithEquivalentDagSqlDataAndTestsAsync` | partial | O comparador registra divergência de DAG/artefatos; não há aprovação global. |
| Projeto, alias, schema, `this`, macro/var local | DuckDB | `ImportedDbtProjectResolvesProjectPathAndInlineRelationsEquivalentlyAsync` | partial | Escopo de fixture; `config` inline permanece `not-tested`. |
| Incremental `delete+insert`, duas cargas | DuckDB | `ConfiguredDbtReferenceMatchesNativeDuckDbIncrementalDataAsync` | partial | Demais estratégias e rollback são `not-tested`. |
| Seed e snapshot `check` | DuckDB | testes configurados dos Prompts 6 | partial | Freshness diferencial e demais estratégias são `not-tested`. |
| Falha e recuperação `not_null` | DuckDB | `ConfiguredDbtReferenceMatchesNativeTestFailureAndRecoveryAsync` | partial | `unique`, singular, hooks e store failures são `not-tested`. |
| Matriz dbt por adapter | PostgreSQL | nenhuma fixture dbt PostgreSQL fixada | not-tested | Bloqueia GO de paridade multi-adapter. |
| Matriz dbt por adapter | SQL Server | nenhuma fixture dbt SQL Server fixada | not-tested | Bloqueia GO de paridade multi-adapter. |
| Execução automatizada do gate | CI remoto | `.github/workflows/parity-differential.yml` criado, sem run remoto | not-tested | Bloqueia GO: definição de CI não é evidência de execução. |

`passed` nesta tabela só significa que a evidência daquela célula passou. Não
promove uma célula `partial` ou `not-tested`, nem autoriza uma alegação global
de paridade.

## Decisão

**NO-GO — paridade global e release.** O gate não abre enquanto houver células
obrigatórias sem execução diferencial. Em particular, é preciso prover e
executar fixtures dbt oficiais fixadas para PostgreSQL e SQL Server, ampliar e
executar a matriz DuckDB fora do sandbox, e obter uma execução remota
bem-sucedida do workflow diferencial com seus artefatos.

O NO-GO também preserva a decisão independente de `docs/RELEASE_AUDIT.md`.
Esta etapa não criou release, tag, push, publicação de pacote, nem execução em
produção.

## Próxima ação condicionada

Não há novo prompt nesta série. A retomada só é autorizada como remediação de
uma célula `not-tested` ou `partial`, começando pelas fixtures oficiais de
PostgreSQL e SQL Server; cada nova execução deve atualizar esta matriz com
comando, resultado e artefato verificável.
