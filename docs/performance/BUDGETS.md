# P41.02 — budgets de medição

Os budgets são limites de investigação para a árvore sem otimizações P41. Eles
não são metas de compatibilidade nem uma alegação de superioridade.

| Área | Budget inicial | Regra de decisão |
|---|---:|---|
| Latência de compilação | redução de 20% no hotspot confirmado | só aceitar após repetição, mediana e p95 comparáveis |
| Mediana | regressão máxima de 5% | acima do ruído medido exige investigação |
| Pico de working set | regressão máxima de 10% | medir o processo principal e declarar exclusões |
| Timeout | 120 s para 10–5.000 modelos; 60 s no ensaio de 10.000 | timeout é resultado e impede aprovação do workload |
| Semântica | zero divergências de SQL nas fixtures equivalentes | divergência bloqueia qualquer otimização |

As medições devem separar processo frio, projeto aquecido e incremental,
alternar a ordem dos motores, registrar CPU, working set, GC/alocações,
round-trips e erros, e manter os artefatos brutos fora do Git.
