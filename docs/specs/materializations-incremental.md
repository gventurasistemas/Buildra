# P28.24 — materializações e estratégias incrementais

## Contrato implementado

`TransactionalMaterialization` é o caminho físico de PostgreSQL e DuckDB para
`view`, `table` e `incremental`. Ele cria staging em schema já quoted, abre uma
transação por materialização e só promove staging após sua criação. A promoção
renomeia o destino atual para backup, renomeia staging para o nome estável e
remove o backup ainda na mesma transação; uma exceção aciona rollback.

`ephemeral` não abre objeto físico. `view` usa a operação de substituição do
dialeto. Um alvo existente que seja view não pode ser substituído por table.

## Incremental

- A primeira execução cria a tabela por promoção; `table` e `full_refresh`
  usam a mesma promoção segura.
- `append` insere a lista explícita de colunas do catálogo.
- `upsert` atualiza somente colunas não-chave e insere linhas ausentes.
- `delete_insert` remove as linhas correspondentes e reinserta a lista
  explícita de colunas.
- Para estratégias com chave, `unique_key` deve ser não vazia e referir-se a
  colunas existentes. Nulos e duplicidades simples ou compostas na staging
  falham antes de qualquer mutação.
- O schema é estrito nesta etapa: nomes ou cardinalidade de colunas diferentes
  falham; `append_new_columns` e sincronização de tipos não foram autorizados.

O plano SQL Server agora também obtém a lista de colunas de `sys.columns`,
valida incompatibilidade de schema e monta DML dinâmico com colunas explícitas;
ele preserva o lock transacional já existente. A execução física SQL Server não
é alegada porque não há conexão descartável autorizada.

## Evidência

`DuckDbTests.PhysicalIncrementalStrategiesUseKeysAndPreserveDataAsync` prova
primeira carga, upsert, rejeição/rollback para duplicidade, nulo, chave composta
e schema incompatível, além de full-refresh. A mesma sequência essencial foi
executada em PostgreSQL 17 descartável. O teste diferencial configurado cria um
projeto dbt OSS 2.0.11 temporário com incremental `delete+insert`, executa duas
cargas reais e compara schema e multiset final ao DuckDB nativo.
