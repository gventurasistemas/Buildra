# P41.05 — SQL parser multidialeto

O estado atual reutiliza o lexer/parser interno do módulo de lineage para o
subconjunto de análise de colunas. Foram adicionadas fixtures de T-SQL,
PostgreSQL e DuckDB cobrindo comentários, quoting, strings, CTEs e diagnóstico
de string não terminada; `ColumnLineageTests` passou 18/18 em Release.

A validação estrutural agora está integrada ao compilador por
`SqlSourceValidator`: comentários são ignorados para classificação, strings e
identificadores têm escape duplicado respeitado, terminadores fora de strings
são rejeitados e SQL não-`SELECT`/`WITH` recebe diagnóstico explícito. O SQL
original continua preservado para compilação. A expansão de CTEs ainda usa o
fluxo existente e permanece limitada ao subconjunto suportado; não se declara
paridade geral.

`SqlSourceParser.Parse` agora expõe a AST imutável mínima `SqlSourceAst` (SQL
normalizado e indicador `HasCte`) e é o ponto único usado pelo compilador para a
validação estrutural.

Validação: `MaterializationTests` + `ColumnLineageTests` passaram 28/28 em
Release. Benchmark local do CLI `compile` sobre `examples/sales`, 5 execuções:
min 270,61 ms, média 439,84 ms, máximo 1.101,09 ms. A medição é baseline de
processo completo, não atribui todo o custo ao parser.

O diferencial configurado contra dbt OSS 2.0.11 executou 11/11 testes do
`CompatibilityHarnessTests`. A equivalência observada permanece limitada às
fixtures publicadas; SQL fora do subconjunto continua diagnosticado, não
silenciosamente transformado.
