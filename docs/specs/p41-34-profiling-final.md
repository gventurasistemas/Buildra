# P41.34 — profiling final e otimização seletiva

O profiling do caminho de compilação foi repetido com BenchmarkDotNet 0.14.0,
Release/.NET 10.0.16, Windows 11 x64, ShortRun (1 launch, 3 warmups, 3
iterações), sem alterar o código entre a linha de base e esta medição. Resultado
do benchmark `EngineBenchmarks`:

| operação | média | alocação | Gen0 |
|---|---:|---:|---:|
| `CompileSql` | 23,479 us | 69,62 KB | 80 |
| `SortDag` | 659,870 ns | 3,05 KB | 522 |
| `ExecutePlan` | 1,719 us | 6,50 KB | 0 |
| `InitializeComposition` | 9,408 us | 104 B | 75 |

Também foram revalidados parse/render Jinja: 1.947,8 ns/7,39 KB, 553,7
ns/2,07 KB, render frio 9.408,2 ns/28,05 KB e cacheado 6.559,2 ns/18,63 KB.
Os artefatos Markdown/CSV de BenchmarkDotNet permanecem em
`BenchmarkDotNet.Artifacts/results/`.

## Avaliação de otimizações

O trace histórico `native-5000.nettrace` (registrado no baseline P41.02) aponta
`AddRange`, `SetOrAdd` e escrita de artefatos como hipóteses, mas inclui espera e
não separa CPU exclusiva. Não há evidência suficiente para substituir os
`Dictionary`/LINQ por `FrozenDictionary`/pooling: as estruturas são mutáveis no
carregamento e a troca aumentaria complexidade sem budget reproduzível. Logging
JSON e artefatos usam contratos dinâmicos versionados; source generation seria
incompatível com extensões/plugins sem uma medição de redução de alocação.

Portanto nenhuma otimização especulativa foi aplicada. O budget de “redução de
20%” fica **NO-GO justificado** para este ciclo; não houve regressão semântica,
e o caminho legível/seguro foi preservado. Uma otimização futura deve trazer
trace CPU exclusivo, workload macro e comparação antes/depois no mesmo host.
