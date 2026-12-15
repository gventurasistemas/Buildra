# P28-HF.06 — SQL e modelos ephemeral

## Investigação inicial

`NormalizeSelectSql` aceita SQL por prefixo textual (`SELECT`/`WITH`) e procura
ponto e vírgula fora de aspas simples ou duplas. Não há parser SQL por dialeto;
comentários de bloco/linha, identificadores delimitados específicos e gramática
de CTE não são validados. `ExpandEphemeral` também usava quoting SQL Server
fixo tanto no nome da CTE como ao substituir `ref()`.

## Contrato

- CTEs ephemeral usam o quoting do adapter selecionado e preservam ordem,
  dependências transitivas e ciclos explícitos.
- A normalização rejeita múltiplas instruções sem confundir delimitadores em
  strings ou comentários, e aceita somente consultas observáveis pelo adapter.
- DuckDB e PostgreSQL executam fisicamente consultas complexas/CTE; SQL Server
  permanece limitado a validação de compilação enquanto não houver schema
  descartável autorizado.

## Evidência inicial

`CompilesEphemeralCtesWithTheSelectedDialect` valida SQL Server, DuckDB e
PostgreSQL, inclusive uma string SQL escapada contendo `;`. A correção removeu
o uso de `Identifier.Quote` e `Relation.Sql` de `ExpandEphemeral` quando o
adapter é DuckDB/PostgreSQL.

O teste físico DuckDB
`PhysicalEphemeralCteMaterializesWithoutPhysicalDependencyAsync` encontrou e
corrigiu a composição inválida `WITH <ephemeral> ... WITH <consumidor> ...`.
As CTEs agora são unidas em uma única cláusula, preservando o `WITH` já
existente no consumidor. A execução comprovou o literal com `;`, a tabela
consumidora e a ausência da relação ephemeral.
