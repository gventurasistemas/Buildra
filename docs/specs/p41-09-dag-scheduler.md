# P41.09 — DAG e scheduler

O grafo já utiliza fila ordenada de nós prontos, graus de entrada e adjacência
de filhos, preservando determinismo. Foi adicionada uma fixture linear de
10.000 nós; `GraphTests` passou 6/6 em Release, cobrindo diamante, ciclos,
gráficos aleatórios e a escala linear.

O benchmark da fixture de 10.000 nós ainda não foi separado do tempo de teste;
nenhuma otimização adicional é declarada nesta etapa.

`ExecutionRuntimeTests` passou 6/6 em Release, cobrindo bloqueio de
descendentes, fail-fast, timeout e cancelamento do scheduler.

O `ExecutionEngine` agora usa `remainingParents`, adjacência de filhos e uma
`SortedSet` de nós prontos, eliminando a varredura repetida de `pending`. A
ordenação permanece determinística e os testes focados continuam 6/6.

As métricas `VisitedNodes` e `VisitedEdges` ficaram expostas por execução para
registrar o custo estrutural do plano sem telemetria externa.

A fixture linear de 10.000 nós também possui limite de regressão de 2 s no teste
e passou; o valor é um gate local, não benchmark comparativo.
