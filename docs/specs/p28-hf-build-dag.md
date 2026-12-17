# P28-HF.07 — build e DAG

## Investigação inicial

`BuildCommand` cria nós de seed e snapshot sem dependências e converte cada
dependência de modelo em `test:<modelo>`. Assim um modelo consumidor aguarda o
teste de seu modelo upstream, mas não há uma aresta declarativa entre modelos e
seeds/snapshots que eles consultam. Seleção de recursos também é separada da
seleção do grafo de modelos.

O carregador não adiciona seeds ao catálogo de `ref()` nem expõe dependências
de source/snapshot no `CompiledModel`; inferir relações por substituição
textual de SQL seria inseguro e não satisfaria o contrato de dependências reais.

## Contrato de aceite

- Todo nó executável deve ter dependências reais e existentes; seed/snapshot
  selecionado não pode ser tratado como paralelo a um consumidor que o exige.
- Falha, cancelamento, timeout e fail-fast devem propagar estado terminal sem
  executar descendentes.
- Hooks, transações e paralelismo obedecem as capacidades do adapter.
- O build físico deve comprovar ordem e bloqueio para seeds, snapshots, modelos
  e testes em bancos descartáveis.

## Decisão e implementação

`depends_on` passa a ser uma lista explícita de recursos `seed:<nome>` ou
`snapshot:<nome>` nos blocos nativos de `models`, `model_overrides` e
`snapshots`. O loader normaliza identificadores, rejeita outros tipos e o
comando `build` cria arestas correspondentes; relações entre modelos continuam
derivadas de `ref()` e passam pelo nó de teste upstream. Não se infere uma
aresta a partir de texto SQL: isso confundiria literais, comentários e relações
externas.

A seleção fecha transitivamente sobre recursos exigidos. Excluir uma
dependência necessária falha antes da execução. `BuildActionEngine` agora
entrega um token cancelável por nó com o timeout solicitado, de modo que uma
ação cooperativa excedida falha e bloqueia seus descendentes.

## Evidência de aceite — 14/12/2026

- `BuildPhysicallyHonorsSeedSnapshotAndModelDependenciesAsync` executou pela
  CLI, em DuckDB descartável e com duas threads, seed → snapshot → modelo →
  teste; confirmou a linha materializada e cada resultado de nó.
- `BuildSelectingSnapshotIncludesItsRequiredSeedAsync` confirmou que selecionar
  o snapshot inclui sua seed e que excluí-la retorna erro de argumento antes
  de executar o plano.
- `BuildActionTimeoutFailsAndBlocksDescendants` confirmou timeout, falha e
  bloqueio; a regressão também cobre falha de qualidade, hooks e fail-fast.
- Build Release (`--warnaserror`) passou sem avisos/erros. A regressão integral
  com PostgreSQL 17 descartável e as referências oficiais configuradas passou
  317/317, sem ignorados (201 + 11 + 75 + 14 + 16).
- `dotnet list DataBuildra.slnx package --vulnerable --include-transitive` não
  encontrou pacotes vulneráveis nas fontes configuradas.

`depends_on` é uma extensão nativa delimitada; a fixture oficial dbt OSS
2.0.11 disponível não descreve o mesmo contrato, portanto não há alegação de
paridade diferencial para ela. A referência oficial foi executada nas suites
diferenciais já publicadas, não como substituto para este contrato nativo.
