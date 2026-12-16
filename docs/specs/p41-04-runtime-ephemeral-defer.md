# P41.04 — runtime, ephemeral e defer

Os testes focados de materialização, incremental, seleção e defer passaram
30/30 em Release. Os testes de `CompilationSession` e runtime incremental
passaram 3/3 e o build Release com `--warnaserror` passou 0 avisos e 0 erros.
Com PostgreSQL 17 descartável em `localhost:55432`, `PostgreSqlTests` passou
9/9 e a suíte principal passou 220/220; o container foi removido ao final.

O aceite CLI físico foi completado nos três adapters: DuckDB possui cobertura
física local; PostgreSQL 17 descartável passou 9/9 e a suíte principal passou
220/220; SQL Server `localhost\\SQLEXPRESS02` executou a fixture
`DataBuildraP4104` criada no SSMS, com `debug`, `compile` e `build --apply`
passando. A primeira falha foi causada pela ausência do schema de destino
`analytics` na fixture, corrigida sem alteração do código do produto.

P41.04 está concluída; P41.05 pode iniciar.
