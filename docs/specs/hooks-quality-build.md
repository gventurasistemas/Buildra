# P28.27 — hooks, qualidade e build

## Estado observado

`ExecutionEngine` propaga falhas de qualidade para dependentes e preserva
`warn` como sucesso. Modelos carregam `pre_hook`/`post_hook` resolvidos pela
camada dbt-Jinja; `on_run_start`/`on_run_end` pertencem ao projeto nativo e
são encaminhados ao motor como opções de execução. DuckDB e PostgreSQL contam
falhas e armazenam a contagem em bancos descartáveis. O comando `build` ainda
executa somente o plano de modelos: a inclusão de seeds e snapshots no mesmo
DAG permanece pendente nesta etapa.

## Contrato

- hooks de modelo executam pre antes da materialização e post somente após
  sucesso, na mesma unidade transacional quando o adapter puder fornecê-la;
  hook inválido ou falho torna o nó `Failed` e bloqueia descendentes;
- hooks globais `on_run_start` e `on_run_end` são listas de comandos SQL
  declaradas no projeto, executadas uma vez pelo Engine antes e depois de um
  plano que terminou normalmente, sem interpolação de credenciais; cancelamento
  interrompe o run sem forçar `on_run_end`;
- testes genéricos, singulares, severidade e `store_failures` devem operar em
  bancos descartáveis. `store_failures` substitui uma relação por
  `databuildra_quality.<modelo>__<teste>` contendo as linhas reprovadas;
  valores de `accepted_values` permanecem parâmetros;
- `build` deve materializar e testar o mesmo plano, incluindo os recursos
  operacionalmente suportados, e retornar não-zero em falha error.

## Plano de build

O plano operacional usa nós de ação nomeados e determinísticos: `seed:<nome>`,
`snapshot:<nome>`, `model:<nome>` e `test:<nome>`. Cada teste depende da
materialização do seu modelo; um modelo dependente espera o teste de cada pai,
de modo que falhas de qualidade bloqueiam descendentes. Seeds e snapshots sem
referência explícita permanecem raízes independentes, e portanto não são
serializados artificialmente com modelos. A seleção por tipo/nome é aplicada
ao plano antes da execução; excluir um pai necessário é erro, nunca um sucesso
simulado.

## Evidência exigida

Testes devem cobrir ordem pre/post, rollback/falha, start/end, warning/error,
armazenamento autorizado de falhas, seleção e bloqueio de dependentes, mais
execução física DuckDB e PostgreSQL. SQL Server não será declarado validado sem
uma instância descartável.
