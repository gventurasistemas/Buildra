# P41.32 — benchmark comparativo escalável

## Execução

O harness `scripts/performance/compile-wide.ps1` foi corrigido para manter
dimensões de workload em segmentos de caminho separados (a execução descartada
que concatenava `10,100,500` não é evidência). A matriz válida foi executada em
15/12/2026, Windows x64, .NET 10 Release, dbt OSS 2.0.11 fixado, DuckDB e uma
thread, três repetições por tamanho, ordem alternada. Cada linha é um processo
novo; a primeira repetição é cold de projeto e as seguintes warm. O CSV/JSON
bruto permanece em `target/performance/` (árvore ignorada pelo Git):

- `compile-wide-c6348b0feee841b2856c133f3dcb9b88` (10 modelos)
- `compile-wide-5914c9281cc14a699c10ed55775868f3` (100 modelos)
- `compile-wide-da0b4f392e4649d09cc730a5ab66b996` (500 modelos)

SQL compilado foi igual em todas as 610 validações (zero divergências). Mediana
e p95 abaixo são do tempo de processo (ms); CPU é `TotalProcessorTime` da
mesma amostra.

| modelos | motor | mediana ms | p95 ms | CPU mediana ms |
|---:|---|---:|---:|---:|
| 10 | DataBuildra | 273,4 | 461,9 | 265,6 |
| 10 | dbt OSS | 1.224,9 | 9.496,4 | 250,0 |
| 100 | DataBuildra | 612,5 | 618,2 | 453,1 |
| 100 | dbt OSS | 1.591,3 | 1.627,9 | 406,2 |
| 500 | DataBuildra | 1.984,2 | 2.073,6 | 1.109,4 |
| 500 | dbt OSS | 3.273,3 | 3.436,8 | 1.390,6 |

O p95 tem apenas três amostras e deve ser lido como máximo observado, não como
estimativa estatística estável. Não foi declarado ranking: os processos geram
artefatos diferentes e o workload mede compilação, não execução de SQL.

## Escopo e lacunas

O harness não mede round-trips ou tempo interno de banco porque `compile` não
abre conexão; esses campos ficam explicitamente N/A, não zero. Incremental
físico, cold de sistema, GC detalhado e RSS contínuo exigem uma matriz separada
de `build --apply` com banco descartável; continuam lacunas para P41.38. O
benchmark de seeds 100k/1M e seus dados brutos estão registrados em
`docs/specs/p41-17-seeds-bulk.md` e não foram misturados nesta comparação.

Reprodução:

```powershell
pwsh -NoProfile -File scripts/performance/compile-wide.ps1 `
  -DbtExecutable '<dbt OSS 2.0.11 fixado>' -Sizes 10 -Repetitions 3
pwsh -NoProfile -File scripts/performance/compile-wide.ps1 `
  -DbtExecutable '<dbt OSS 2.0.11 fixado>' -Sizes 100 -Repetitions 3
pwsh -NoProfile -File scripts/performance/compile-wide.ps1 `
  -DbtExecutable '<dbt OSS 2.0.11 fixado>' -Sizes 500 -Repetitions 3
```
