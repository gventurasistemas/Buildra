# P41.02 — baseline de performance

Data: 2026-12-15. Commit/base: árvore de trabalho após P41.01; nenhuma
otimização P41 foi aplicada. Ambiente: Windows 11 10.0.26300.10251, x64,
.NET SDK 10.0.405, runtime .NET 10.0.16, RyuJIT AVX2, Concurrent Workstation
GC, BenchmarkDotNet 0.14.0, ShortRun (1 launch, 3 warmups, 3 iterações), plano
de energia Alto desempenho durante a medição e restaurado ao final.

Comando:

```text
dotnet run --project benchmarks/DataBuildra.Jinja.Benchmarks/DataBuildra.Jinja.Benchmarks.csproj --configuration Release --no-restore -- --job short --filter *
```

## Resultados observados

| Operação | Média | Alocado/operação | Observação |
|---|---:|---:|---|
| SQL Compile | 27.519 us | 69.62 KB | 3 amostras; ShortRun |
| DAG sort | 675.5 ns | 3.05 KB | 3 amostras; dispersão alta |
| Plan execution in-memory | 1.958 us | 6.50 KB | 3 amostras |
| Composition initialization | 11.83 ns | 104 B | 3 amostras; não é startup de processo |
| Jinja parse | 2.003 us | 7.39 KB | 3 amostras |
| Jinja compile | 514.5 ns | 2.07 KB | 3 amostras |
| Jinja cold render | 9.359 us | 28.05 KB | 3 amostras |
| Jinja cached bytecode | 6.401 us | 18.63 KB | 3 amostras |

Os CSV/HTML/Markdown brutos estão em `BenchmarkDotNet.Artifacts/results/`.
ShortRun é baseline inicial, não evidência de superioridade nem benchmark de
produção. CPU/RSS de processos, workloads escaláveis, I/O de banco e comparação
dbt equivalente ainda não foram medidos nesta etapa.

## Budgets provisórios

Investigar redução de pelo menos 20% somente em hotspots confirmados; rejeitar
regressão material acima de 5% em mediana ou 10% em pico RSS quando acima do
ruído. Esses são critérios de investigação, não ganhos declarados.

## Lacunas P41.02

Faltam harness macro 10–10.000 modelos, seeds 1k–1M, perfis CPU/memória/I/O,
RSS/GC/round-trips e workloads dbt OSS 2.0.11 equivalentes. Portanto P41.02
permanece **Em andamento** e nenhuma otimização está autorizada a ser
considerada validada por estes números isolados.

## Ensaio adicional: compilação de modelos independentes

Em 15/12/2026, na árvore baseada em `10bd4581b0f770cf8606c52b1b9e53b31bd6da6e`,
com alterações documentais P41 ainda não commitadas, foi criado o script
`scripts/performance/compile-wide.ps1`. Ele gera projetos dbt isolados com
SQL `select <n> as id`, perfil DuckDB e uma thread, executa processos novos,
alterna a ordem nas repetições e compara os arquivos SQL produzidos. A saída
inclui tempos de processo, CPU do processo principal e working set máximo
amostrado a cada 50 ms; não inclui processos filhos. O SO e os caches de
arquivos não são limpos. A primeira execução de cada projeto é indicada como
fria e as seguintes como aquecidas, sem afirmar cache de sistema frio.

```powershell
./scripts/performance/compile-wide.ps1 -DbtExecutable '<dbt.exe fixado>' -Sizes 10,100,500 -Repetitions 3 -TimeoutSeconds 120
./scripts/performance/compile-wide.ps1 -DbtExecutable '<dbt.exe fixado>' -Sizes 1000,5000,10000 -Repetitions 1 -TimeoutSeconds 60
```

O hash SHA-256 do executável corresponde ao registrado em
`docs/REFERENCE_ENVIRONMENT.md`. Dados brutos, projetos e logs estão em
`target/performance/compile-wide-9aed5e37aa6340ce958366b39cd7e232/` e
`target/performance/compile-wide-abb95204bfb7470f9a4d55f116e502ce/`
(diretório ignorado pelo Git). Os dois motores produziram SQL igual para todos
os modelos até 5.000. Em 10.000, DataBuildra atingiu o timeout de 60 s;
3.909 saídas ficaram ausentes ou não comparáveis; o dbt terminou. O script
retornou 1 nesse ensaio. Os tempos observados em 1.000 modelos foram 3,015 s
e 4,797 s, respectivamente; em 5.000 foram 22,492 s e 16,447 s. São amostras
únicas, incluindo inicialização e I/O; as CLIs também geram artefatos diferentes.
Não constituem ranking nem comparação estatística de desempenho equivalente.

Em separado, `dotnet-trace` 10.0.750501 coletou
`native-5000.nettrace` sobre o projeto aquecido de 5.000 modelos. O perfil
padrão `dotnet-sampled-thread-time` inclui espera: `AddRange` apareceu com
5,26% exclusivo, `SetOrAdd` com 4,64% e `MoveFileExPrivate` com 4,00%.
São hipóteses de hotspots, não percentuais de CPU nem prova de causa do
timeout. A primeira tentativa com `--profile cpu-sampling` falhou porque esse
perfil da ferramenta é exclusivo de Linux; a coleta padrão seguinte passou.
O trace é separado do benchmark e não serve para comparar tempos.

Permanecem necessários DAGs linear e diamante, macros/ephemeral, cache e
alterações, seeds, concorrência, bancos físicos e plataforma, amostras para
p95/dispersão, GC/alocações macro, I/O/round-trips, perfil de CPU e budgets por
workload. O ensaio atual não demonstra equivalência operacional completa.
