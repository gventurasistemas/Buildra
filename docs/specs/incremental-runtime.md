# P28.21 — compilação incremental em runtime

## Decisão e escopo

Em 13/12/2026, a autorização explícita do usuário permitiu antecipar somente o
subconjunto de P28.22/P28.23 indispensável para validar P28.21: uma sessão
DuckDB descartável que implemente o contrato já publicado de adapter e uma
composição de runtime que consulta o catálogo antes de renderizar o modelo.
Isso não conclui arquitetura de registry/DI, seleção por profile, PostgreSQL ou
materializações gerais dessas etapas.

## Contrato

`RuntimeModelCompiler` recebe um `IDataBuildraAdapter`, abre uma única sessão
assíncrona e, por modelo:

1. consulta `GetRelationAsync` para a relação atual;
2. informa `DbtJinjaContext` com fase `Execute`, materialização, existência e
   `fullRefresh` do próprio modelo;
3. executa `run_query` e `{% statement %}` por `QueryAsync`, sem interpolar
   valores nem abrir conexão fora do contrato;
4. converte linhas de resultado em valores Jinja imutáveis;
5. mantém `Compile` offline: não abre sessão e `is_incremental()` é falso.

Uma relação existente somente habilita `is_incremental()` quando é uma tabela
e o modelo é incremental. View, ausência da relação e `fullRefresh` retornam
falso. Falhas de catálogo ou consulta são erros, nunca sucesso simulado.

## Casos de aceite

- primeira carga: tabela ausente, `is_incremental()` falso;
- segunda carga: tabela existente, `is_incremental()` verdadeiro;
- atualização: `run_query` e `statement` consultam a sessão real;
- full-refresh: tabela existente, mas `is_incremental()` falso;
- compilação offline: não abre adapter nem consulta banco;
- uma fixture DuckDB temporária confirma catálogo, SQL e dados físicos.

## Limites

O mecanismo não materializa ainda o modelo compilado; esse planejamento e as
estratégias append/merge/delete+insert são P28.24. O CLI continua fora deste
subconjunto até P28.22 introduzir registry e seleção por profile.
