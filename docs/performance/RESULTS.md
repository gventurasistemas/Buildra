# P41.02 — resultados macro

Execução de 15/12/2026 com Windows x64, .NET SDK 10.0.405, dbt OSS 2.0.11
fixado em `docs/REFERENCE_ENVIRONMENT.md`, DuckDB, uma thread e processos
independentes. Cada grupo teve cinco repetições para 10, 100 e 500 modelos.
Os tempos incluem inicialização e escrita de artefatos. Mediana e p95 abaixo
foram calculados sobre as cinco amostras; CPU é o tempo do processo principal.

| Modelos | Motor | Mediana ms | p95 ms | CPU mediana ms | SQL |
|---:|---|---:|---:|---:|---|
| 10 | DataBuildra | 259,8 | 267,8 | 218,8 | igual |
| 10 | dbt OSS | 1.213,8 | 1.246,9 | 234,4 | referência |
| 100 | DataBuildra | 518,3 | 521,2 | 359,4 | igual |
| 100 | dbt OSS | 1.522,6 | 1.549,2 | 406,2 | referência |
| 500 | DataBuildra | 1.819,1 | 1.836,2 | 1.000,0 | igual |
| 500 | dbt OSS | 2.976,6 | 3.067,4 | 1.156,2 | referência |

O ensaio separado de 1.000 e 5.000 modelos teve uma amostra por motor e
terminou sem timeout; o ensaio de 10.000 terminou no dbt em 29.182 ms, enquanto
DataBuildra atingiu o timeout de 60.000 ms. Esse resultado não é comparável
estatisticamente com os grupos de cinco repetições. Os dados CSV/JSON e logs
estão nos diretórios `target/performance/compile-wide-*` gerados pelo script.

`dotnet-trace` registrou um perfil de tempo de threads para 5.000 modelos. O
perfil inclui espera e não deve ser interpretado como uso exclusivo de CPU;
`AddRange`, `SetOrAdd` e escrita de arquivos são apenas hotspots para a próxima
investigação. Não foi declarado ganho de performance de produto.
