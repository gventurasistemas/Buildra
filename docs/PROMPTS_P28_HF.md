# DataBuildra — P28-HF

## P28-HF.01 — Baseline e documentação

Audite o estado real de P28.00–P28.30. Corrija inconsistências em status.md, MASTER.md, compatibility.md e AGENTS.md sem apagar o histórico. Execute restore, build e testes com infraestrutura configurada. Registre evidências e lacunas reais. Não avance para P35.

## P28-HF.02 — Importação dbt

Integre DbtProjectImporter ao fluxo principal da CLI e Engine. Permita carregar e executar projetos dbt suportados sem modificar seus arquivos. Valide configurações, sources, modelos e testes com fixtures end-to-end.

## P28-HF.03 — Macros e packages

Integre DbtMacroRegistry, PackageResolver, macros externas, namespaces, dispatch, var e env_var ao ModelCompiler e aos hosts. Valide pelo fluxo real da CLI, preservando segurança e compatibilidade nativa.

## P28-HF.04 — Configurações e relações

Separe descoberta, resolução de configuração efetiva, catálogo de relações e compilação. Corrija ref(), source(), this, alias, schema e target. Valide precedência e referências cruzadas com testes diferenciais.

## P28-HF.05 — Runtime incremental

Integre CompileRuntimeAsync ao ciclo de execução real de cada modelo. Garanta is_incremental(), execute, run_query, statement, full-refresh e defer conforme a fase e o catálogo. Teste primeira e segunda cargas pela CLI.

## P28-HF.06 — SQL e ephemeral

Audite a validação sintática por dialeto e corrija ExpandEphemeral. Elimine quoting fixo de SQL Server, combine CTEs corretamente e valide comentários, strings escapadas, consultas complexas e modelos ephemeral nos três adapters.

## P28-HF.07 — Build e DAG

Unifique dependências reais entre seeds, snapshots, modelos e testes. Corrija seleção, paralelismo, hooks, transações, timeout, cancelamento, fail-fast e propagação de falhas. Valide fisicamente o fluxo build completo.

## P28-HF.08 — Artefatos e estado

Integre o leitor de manifestos dbt aos hosts. Implemente ou delimite importação e exportação versionadas de manifest, run_results, catalog e sources. Valide state:modified, defer, round-trip e rejeição segura de formatos incompatíveis.

## P28-HF.09 — Adapters extensíveis

Remova verificações de tipos concretos da CLI. Consolide interfaces de capacidades para seeds, snapshots, freshness, materializações e qualidade. Demonstre um adapter adicional de teste sem modificar o núcleo ou a CLI.

## P28-HF.10 — Segurança Jinja

Audite limites de memória, cardinalidade, range, filtros, valores intermediários, recursão, timeout e cancelamento. Implemente limites verificáveis e testes adversariais, fuzzing e isolamento. Documente garantias e limitações.

## P28-HF.11 — Infraestrutura de testes

Elimine testes diferenciais aprovados por retorno antecipado. Separe suites unitárias, integração e compatibilidade. Provisione bancos descartáveis no CI e referências fixadas. Gere TRX, cobertura e relatórios com resultados executados, ignorados e bloqueados.

## P28-HF.12 — Auditoria final

Execute projetos dbt equivalentes pela CLI oficial e pela CLI DataBuildra em ambientes isolados. Compare SQL, DAG, configurações, dados, tipos, testes, incremental, snapshots e artefatos. Execute regressões e benchmarks escaláveis. Atualize documentação e aprove 0.2.0 somente com evidências. Não publique nem inicie P35.