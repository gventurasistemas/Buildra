# P28-HF.05 — runtime incremental

## Investigação inicial

A CLI monta `completePlan` com `ModelCompiler.Compile` antes de abrir o adapter.
`CompileRuntimeAsync` consulta o catálogo e disponibiliza `is_incremental`,
`run_query` e `statement`, mas só é chamado por testes diretos. Portanto nenhum
comando real da CLI usa a fase execute, nem observa um modelo anterior antes de
compilar o próximo.

## Contrato de aceite

- O scheduler deve compilar um nó pronto na fase execute imediatamente antes de materializá-lo.
- `is_incremental`, `full-refresh`, `run_query`, `statement` e defer devem respeitar fase e catálogo.
- A CLI deve comprovar primeira e segunda carga DuckDB, full refresh e efeitos de query/statement.

## Implementação e evidência

`ExecutionEngine` aceita um compilador runtime opcional e o invoca somente
quando um nó de materialização fica pronto. A CLI `run` recompila o nó
selecionado com o adapter real, preservando `--full-refresh`; o planejamento
continua sem I/O. Na fase de planejamento, `run_query` e `statement` são
inertes, jamais executados; na fase execute exigem a sessão do adapter.

`RunCompilesIncrementalModelsAgainstTheLiveDuckDbCatalogAsync` executa a CLI
contra um arquivo DuckDB: primeira carga resulta em `1`, segunda carga observa
a tabela e adiciona `2`, e `--full-refresh` volta ao conjunto `1`. A fixture
também executa um `run_query` e um `statement` que cria o schema necessário.
