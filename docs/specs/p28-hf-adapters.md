# P28-HF.09 — adapters extensíveis

## Investigação

A CLI ainda usava `switch` sobre `SqlServerAdapter`, `DuckDbAdapter` e
`PostgreSqlAdapter` para seeds, snapshots e freshness. Isso impedia que uma
factory registrada adicionalmente atendesse o host sem modificá-lo. O loader
também restringia perfis aos três nomes embutidos.

## Contrato e decisão

As capacidades operacionais foram separadas em `ISeedAdapter`,
`ISnapshotAdapter` e `IFreshnessAdapter`. A CLI solicita essas interfaces e
falha explicitamente quando o adapter não as oferece; não há fallback por tipo
concreto. A validação de perfil aceita um nome de adapter válido e deixa a
decisão de disponibilidade ao `AdapterRegistry`. A regra `trust_cert` continua
exclusiva de SQL Server.

SQL Server não implementa `ISnapshotAdapter`, pois sua capability de snapshot
não está disponível; isso preserva a falha explícita anterior. DuckDB e
PostgreSQL implementam o contrato completo, e SQL Server continua oferecendo
seed e freshness.

## Evidência — 14/12/2026

`ResolvesAnAdditionalResourceCapableAdapterWithoutHostTypeBranches` registra
uma factory de teste com seed/snapshot/freshness e a resolve pelo registry sem
alterar CLI ou núcleo. Os testes focados passaram 26/26; Build Release passou
sem avisos/erros e a regressão integral configurada passou 320/320, sem
ignorados (204 + 11 + 75 + 14 + 16), com PostgreSQL 17 descartável, dbt OSS
2.0.11 e MiniJinja 2.5.0.
