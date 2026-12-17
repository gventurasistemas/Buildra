# P28-HF.10 — segurança Jinja

## Auditoria

O ambiente genérico aplica limites de fonte (2 MiB), instruções (100.000),
recursão de macro (64), composição de templates (32), saída (4 milhões de
caracteres), coleções materializadas (100.000 itens) e tempo (30 segundos).
O orçamento é compartilhado por imports/macros e o VM observa cancelamento a
cada instrução; `RenderAsync` também vincula loader e renderização a um token
com timeout.

`range()` produz uma coleção através de `JinjaValue.From`, portanto fica sujeito
ao limite de 100.000 itens. Valores CLR arbitrários não entram no runtime: só
`IJinjaObject` explicitamente autorizado é aceito. O loader normaliza nomes e
rejeita caminhos absolutos, traversal e ciclos.

## Evidência e limites

Os testes cobrem instruções, recursão, profundidade de parse/composição,
cancelamento, loader lento com timeout, limite de saída, materialização de
coleção, caminhos, ciclos e 256 entradas fuzz determinísticas. O novo cenário
`RejectsRangeThatExceedsTheSandboxCollectionLimitAsync` confirma o limite no
caminho parse → bytecode → VM. Build Release passou 0/0 e a suíte Jinja passou
76/76 em 14/12/2026.

Os limites são cooperativos para callbacks/extensões: uma extensão síncrona
não confiável que bloqueie a thread não pode ser preemptada pelo runtime .NET.
Hosts devem registrar apenas callbacks confiáveis e respeitadores de
cancelamento. A remoção de retornos antecipados das suites diferenciais é
tratada separadamente pela P28-HF.11.
