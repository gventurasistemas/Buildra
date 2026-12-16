# P41.10 — concorrência e backpressure

Foi adicionada uma matriz de carga do `ExecutionEngine` com 1, 2, 4, 8 e 16
workers sobre 32 nós independentes. `ExecutionRuntimeTests` passou 11/11 em
Release; em nenhuma configuração o número de execuções ativas excedeu a quota.
Cancelamento e timeout continuam drenados pelos testes existentes.

O uso atual de `Task.WhenAny` permanece limitado pelo ready queue e não usa
`Task.Run` para I/O. Métricas de throughput/latência/memória dedicadas ainda
precisam ser registradas antes do aceite.

Baseline controlado (64 nós, 16 workers, Release): 70,73 ms e 904,83 nós/s.
A leitura de `GC.GetAllocatedBytesForCurrentThread` foi negativa (-63.896 B)
por causa de trabalho assíncrono em threads diferentes e foi descartada como
métrica inválida.

Como proxy reproduzível de memória, o BenchmarkDotNet `EngineBenchmarks.ExecutePlan`
com `MemoryDiagnoser` registrou 6.656 B alocados por operação. Esse número é do
plano pequeno de benchmark, não representa uma carga de 64 nós.
