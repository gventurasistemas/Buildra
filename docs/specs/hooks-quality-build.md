# P28.27 — hooks, qualidade e build

## Estado observado

`ExecutionEngine` já propaga falhas de qualidade para dependentes e preserva
`warn` como sucesso. A configuração Jinja já resolve `pre_hook`/`post_hook`,
mas o modelo executável não os transporta até o adapter. O adapter SQL Server
tem contagem para testes genéricos; DuckDB e PostgreSQL ainda falham
explicitamente nessa operação. O comando `build` hoje executa somente modelos.

## Contrato

- hooks de modelo executam pre antes da materialização e post somente após
  sucesso, na mesma unidade transacional quando o adapter puder fornecê-la;
  hook inválido ou falho torna o nó `Failed` e bloqueia descendentes;
- hooks globais `on_run_start` e `on_run_end` são comandos SQL declarados,
  executados uma vez pelo Engine, sem interpolação de credenciais;
- testes genéricos, singulares, severidade e `store_failures` devem operar em
  bancos descartáveis. Valores de `accepted_values` permanecem parâmetros;
- `build` deve materializar e testar o mesmo plano, incluindo os recursos
  operacionalmente suportados, e retornar não-zero em falha error.

## Evidência exigida

Testes devem cobrir ordem pre/post, rollback/falha, start/end, warning/error,
armazenamento autorizado de falhas, seleção e bloqueio de dependentes, mais
execução física DuckDB e PostgreSQL. SQL Server não será declarado validado sem
uma instância descartável.
