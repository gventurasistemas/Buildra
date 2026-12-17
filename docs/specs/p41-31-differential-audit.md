# P41.31 — Auditoria diferencial expandida

## Referência e escopo

A referência executável é dbt OSS 2.0.11 (fixture DuckDB fixada) e MiniJinja
CLI 2.5.0. A matriz foi executada no mesmo commit do gate P41.30; não há
Python, Rust ou dbt no runtime do DataBuildra.

| Recurso | Evidência executável | Resultado |
|---|---|---|
| macros, `vars`, packages/importação | `ImportedDbtProjectRunsThroughBothClisWithEquivalentDagSqlDataAndTestsAsync` e `JinjaContractCompatibilityTests` | equivalente no escopo suportado |
| seletores e dependências | `NativeExecutionPlanner` (nome, FQN, path, tag, type, package, `+`) e contratos de seleção CLI | equivalente para a gramática nativa; sintaxe dbt não suportada é rejeitada explicitamente |
| ephemeral | `PhysicalEphemeralCteMaterializesWithoutPhysicalDependencyAsync` (DuckDB/PostgreSQL) e `MaterializationTests` | CTE equivalente; nenhuma relação física criada |
| incremental | `ConfiguredDbtReferenceMatchesNativeDuckDbIncrementalDataAsync` | linhas e esquema equivalentes após duas execuções |
| snapshots | `ConfiguredDbtReferenceMatchesNativeCheckSnapshotHistoryAsync` e suites físicas DuckDB/PostgreSQL | histórico ativo/inativo equivalente; nomes de colunas são contrato nativo |
| hooks | `RunExecutesConfiguredGlobalHooksAgainstDuckDbAsync`, testes físicos de hooks PostgreSQL/SQL Server | execução ordenada e capability-gated; SQL Server físico depende de instância externa |
| contratos e testes | `ConfiguredDbtReferenceMatchesNativeTestFailureAndRecoveryAsync`, `ModelContractValidator` | falha e recuperação equivalentes; contrato nativo não é alegado como artefato dbt |
| artefatos | teste de importação valida manifest, DAG, SQL, dados e testes; leitores de manifest/run-results/catalog são versionados | equivalência dos campos consumidos; famílias não suportadas são rejeitadas |
| MiniJinja | 14 casos diferenciais (saída, whitespace, valor, loop, macro, filtros e strict) | equivalente nos casos documentados |

## Limitações deliberadas

A fixture oficial disponível só fornece adapter DuckDB; portanto não se vende
paridade dbt para PostgreSQL ou SQL Server. Esses adapters têm contratos físicos
próprios e testes de integração, mas não são comparações com dbt. Packages
remotos, seleção por estado e sintaxes dbt fora da matriz são rejeitados ou
documentados como não suportados. Divergências de apresentação booleana entre
MiniJinja upstream e dbt permanecem registradas em `docs/JINJA_COMPATIBILITY.md`.

## Reprodução

Configure `DATABUILDRA_DBT_REFERENCE_EXECUTABLE`,
`DATABUILDRA_DBT_REFERENCE_PROFILES_DIR`, `DATABUILDRA_DBT_REFERENCE_FIXTURE`,
`DATABUILDRA_DBT_REFERENCE_DATABASE`, `DATABUILDRA_DBT_REFERENCE_TARGET` e
`DATABUILDRA_MINIJINJA_REFERENCE_EXECUTABLE`, além de
`DATABUILDRA_POSTGRES_TEST_CONNECTION`, e execute:

```text
dotnet test DataBuildra.slnx --configuration Release --no-restore --no-build
```

O resultado do gate P41.30 foi 402/402, sem skips silenciosos.
