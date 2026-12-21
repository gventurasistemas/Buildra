# P41.08 — baseline da VM Jinja

O baseline BenchmarkDotNet ShortRun foi executado em Release/.NET 10 com
MemoryDiagnoser. Resultados: parse 1,879.2 ns e 7.39 KB; compile 483.8 ns e
2.07 KB; render cold 8,948.4 ns e 28.05 KB; render com bytecode cacheado
6,064.5 ns e 18.63 KB. A diferença observada é baseline de medição, não uma
alegação de otimização.

Nenhuma alteração adicional da VM foi feita antes de medir hotspots. A etapa
segue em andamento para profiling direcionado e testes de limites/cancelamento.

`JinjaVirtualMachineTests` passou 13/13 em Release, cobrindo orçamento de
instruções, tempo, profundidade, saída, carregamento e cancelamento. Esses
resultados preservam os contratos atuais; nenhuma otimização foi inferida.

O relatório de alocações BenchmarkDotNet foi preservado: parse 7,39 KB,
compile 2,07 KB, render cold 28,05 KB e render cacheado 18,63 KB. A decisão da
etapa é manter a implementação atual até existir hotspot isolado; não houve
mudança especulativa.
