# Lineage por coluna (P34)

Versão: 1.0.0. Estado: contrato de implementação.

## Escopo observável

`ColumnLineageAnalyzer` analisa offline um único `SELECT` compilado. O parser constrói AST própria para o subconjunto comum de SQL Server, PostgreSQL e DuckDB: projeções, aliases explícitos/implícitos, relações com alias, joins, CTEs não recursivas, referências qualificadas/não qualificadas e `*` qualificado ou global.

O catálogo de entrada associa relação a colunas conhecidas. Nenhuma conexão é aberta. Quoting aceito: colchetes no SQL Server e aspas duplas nos três dialetos; identificadores sem aspas são comparados sem diferenciar casing no subconjunto inicial.

## Resultado e invariantes

- `Exact`: cópia direta de uma única coluna resolvida.
- `Derived`: expressão cujas referências foram todas resolvidas.
- `Unknown`: origem não demonstrável; contém motivo e nenhuma origem/aresta.
- aliases de tabela/coluna e CTEs são resolvidos por escopo;
- `qualifier.*` expande somente com schema conhecido; `*` exige schema de todas as entradas;
- coluna não qualificada presente em mais de uma entrada é `Unknown`;
- catálogo ausente, colisão de saída, SQL dinâmico, subquery/CTE recursiva e sintaxe fora do subconjunto são `Unknown`, nunca sucesso parcial inventado;
- a análise é determinística, offline e limitada a 1 MiB, 256 projeções, 64 fontes e 32 CTEs.

`lineage.json` preserva as arestas de tabela de P25 e acrescenta `column_edges` e `column_unknowns`. Cada aresta possui relação/coluna de origem, relação/coluna de destino e confiança. Unknowns ficam separados e não são serializados como arestas.

## Uso operacional

P34 é executado como parte da geração de artefatos de documentação:

```text
databuildra docs --project-dir <diretório-do-projeto>
```

O comando grava `target/lineage.json`. Consumidores devem tratar
`column_edges` como relações comprovadas e `column_unknowns` como ausência
explícita de prova, não como uma aresta parcial. O comando não abre conexão
para resolver catálogo: o catálogo declarativo disponível ao `ArtifactBuilder`
é o único insumo de esquema. A invocação não amplia o subconjunto suportado.

## Fora do escopo

Sem SQL dinâmico, procedures, DML, recursive CTE, lateral/apply, set operations, subqueries correlacionadas, resolução de tipos, semântica de UDF ou consulta automática de catálogo. Construções não suportadas permanecem observáveis como `Unknown`.

## Critérios e fixtures

1. aliases e cópias diretas geram `Exact`;
2. expressão sobre colunas resolvidas gera `Derived`;
3. CTE propaga origens físicas;
4. estrela qualificada expande pelo catálogo;
5. coluna ambígua e estrela sem catálogo geram `Unknown` sem origens;
6. quoting SQL Server/PostgreSQL/DuckDB é aceito;
7. artefato registra confiança e unknown separadamente;
8. build Release e testes específicos/completos passam.
