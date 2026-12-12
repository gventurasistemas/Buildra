# DataBuildra — Trilha P28 de compatibilidade

**30 etapas técnicas + P28.00 de preparação | .NET 10 LTS | 11/12/2026**

## Comando inicial para o Codex

Atue como arquiteto sênior C#/.NET 10, ELT, SQL, Jinja, REA, SDD e TDD. Trabalhe na raiz DataBuildra. Leia este documento integralmente e AGENTS.md, docs/MASTER.md, docs/PROMPTS.md, docs/status.md e docs/compatibility.md. Localize o PDF original em docs/DataBuildra_Documento_Mestre.pdf; preserve-o. Se não conseguir ler este PDF, use o arquivo Markdown equivalente ou pare e informe o bloqueio.

Autorizo executar as etapas P28.00 a P28.30 automaticamente, em ordem estrita, UMA POR VEZ. Não aguarde confirmação a cada etapa aprovada. Esta autorização não permite ignorar critérios de aceite, executar em paralelo etapas distintas ou iniciar P35–P40. A primeira etapa com pendências é a única elegível. Ao concluir P28.30, encerre a sessão com relatório; aguarde nova instrução para retomar o roadmap original.

Antes de começar, registre esta regra de execução sequencial em AGENTS.md, preservando as demais regras. Se a instrução antiga exigir uma solicitação por etapa, esclareça que esta autorização abrange a sequência P28.00–P28.30, mas apenas uma etapa ativa. Atualize a documentação de acordo com P28.00. Siga o protocolo de bloqueio descrito a seguir em TODAS as etapas.

## Protocolo obrigatório de execução

### 01 — Uma etapa ativa
Leia status.md e identifique a primeira etapa não concluída. Marque-a Em andamento. Não inicie etapas seguintes, nem alterações antecipadas fora do escopo.

### 02 — Investigar e especificar
Leia apenas arquivos relevantes; use ../dbt-main somente quando necessário e em modo leitura. Documente especificação, critérios, testes e decisões antes de alterar código. Subdivida internamente etapas grandes.

### 03 — Implementar e testar
Use TDD quando aplicável. Execute dotnet build DataBuildra.slnx e dotnet test DataBuildra.slnx, além dos testes específicos e diferenciais exigidos. Use o nome da solução real se diferente. Registre comandos, resultados e evidências.

### 04 — Portão de aceite
Só marque Concluído quando todos os critérios obrigatórios estiverem comprovados, testes exigidos executados com sucesso, ausência de regressões conhecida e documentação atualizada. Teste ignorado, ausente ou falho não equivale a aprovado.

### 05 — Falhas e bloqueios
Corrija falhas dentro da etapa atual e reexecute as verificações. Se houver infraestrutura, credenciais, referência executável, autorização ou dependência faltante, marque Bloqueado, documente o motivo e PARE. Não salte nem afrouxe critérios.

### 06 — Persistência e retomada
Atualize docs/status.md com arquivos, comandos, resultados, critérios, riscos, pendências e próxima etapa. Se o contexto ou a sessão terminar, retome a mesma etapa na próxima sessão, sem marcar conclusão antecipada.

### 07 — Avanço automático
Depois de aprovar e registrar uma etapa, passe à próxima em ordem, sem confirmação extra. Se P28.30 terminar aprovado, feche P28 e entregue relatório. Não avance para P35–P40 sem autorização separada.

## Regras permanentes

Motor nativo C#/.NET 10 LTS; não introduzir Python, Rust ou dbt no runtime. Ferramentas externas podem ser usadas exclusivamente como referência em testes autorizados. Preservar arquitetura, funcionalidades e histórico; aplicar SOLID, DI, async, CancellationToken, ADO.NET/Dapper quando útil, sem Entity Framework. Não alterar ../dbt-main, traduzir literalmente seu código ou reutilizar conteúdo sem verificar licenças e registrar procedência. Usar SQL parametrizado, quoting por adapter, fixtures sintéticas e ambientes descartáveis; nunca produção. Proteger secrets, evitar telemetria externa padrão, downloads não aprovados e publicação/push sem autorização. Não inventar resultados, APIs, cobertura ou compatibilidade; registrar limitações e distinguir inspeção estática de execução real. Não otimizar sem profiling. Manter o Jinja genérico desacoplado de dbt, SQL e adapters.

## P28.00 — Reorganização documental

Preserve os 40 prompts originais e o PDF original. Leia a documentação, confirme o progresso real e preserve o histórico P01–P27 e P29–P34. Não presuma que uma etapa concluída continua sem regressões. Crie docs/PROMPTS_P28.md (conteúdo integral deste documento ou Markdown equivalente), atualize AGENTS.md e MASTER.md, e inclua P28.00–P28.30 em docs/status.md. Mantenha o P28 original em andamento e P35–P40 suspensos. Estabeleça o escopo obrigatório inicial e os critérios da referência; não reduza o escopo para contornar falhas. Não implemente funcionalidades nesta etapa.

**Aceite:** documentos sincronizados, histórico preservado, sequência e bloqueios registrados; build/test de baseline executados quando exigidos por AGENTS.md. Nenhuma alteração funcional.

## 01 / Auditoria e preparação

### P28.01 — Auditoria técnica e roadmap
Execute P28.01. Siga AGENTS.md e o protocolo deste documento.

Compare DataBuildra com ../dbt-main em modo somente leitura. Confirme lacunas de integração, compilação, Jinja, configurações, adapters, materializações, DAG e testes. Crie docs/COMPATIBILITY_AUDIT.md e docs/COMPATIBILITY_ROADMAP.md. Classifique cada problema por severidade, evidência, impacto, solução e aceite. Defina referência, escopo e capacidades por adapter. Não implemente correções ainda.

**Aceite:** Inventário rastreável, critérios de aceite explícitos por etapa e matriz de compatibilidade; lacunas e bloqueios registrados.

### P28.02 — Infraestrutura de testes diferenciais
Execute P28.02. Siga AGENTS.md e o protocolo deste documento.

Crie DataBuildra.CompatibilityTests com fixtures, ReferenceRunner, DataBuildraRunner, comparadores e relatórios. Compare SQL compilado, schemas, tipos, registros, multiplicidade, nulos e erros. Prepare execução da referência exclusivamente em testes e registre versões, hashes e comandos. Não simule resultados indisponíveis.

**Aceite:** Harness executável, comparadores testados inclusive com divergências propositais; referência real e fixtures identificadas. Se faltar referência executável, mantenha os testes diferenciais como não executados e bloqueie o avanço quando exigido pelo aceite.

### P28.03 — Engenharia reversa do MiniJinja
Execute P28.03. Siga AGENTS.md e o protocolo deste documento.

Analise ../dbt-main/crates/dbt-jinja, minijinja, compiler, lexer, parser, AST, codegen, VM, values, filters, macros e testes. Investigue dbt-jinja-ctx, dbt-jinja-vars, dbt-jinja-utils e dependências relevantes. Documente arquitetura, fluxos, contratos, diferenças do Jinja original, semântica, features habilitadas e licenças em docs/rea/JINJA.md. Não implemente código nesta etapa.

**Aceite:** Mapa de arquivos/símbolos e casos de teste com origem verificável; distinção entre Jinja genérico e extensões dbt.

### P28.04 — Arquitetura do DataBuildra.Jinja
Execute P28.04. Siga AGENTS.md e o protocolo deste documento.

Crie DataBuildra.Jinja independente em C#/.NET 10, sem dependências de SQL, dbt ou adapters. Crie DataBuildra.Jinja.Tests, DataBuildra.Jinja.CompatibilityTests e DataBuildra.Jinja.Benchmarks. Defina API, opções, contexto, diagnósticos, extensibilidade, limites, estratégia de bytecode/VM e especificação técnica com ADRs. Preserve o compilador existente até a integração.

**Aceite:** Projetos incluídos na solução, referências acíclicas, contratos e smoke tests aprovados; escopo Jinja definido.

## 02 / Motor Jinja nativo

### P28.05 — Lexer e tokenização
Execute P28.05. Siga AGENTS.md e o protocolo deste documento.

Implemente o Lexer segundo a semântica observada no MiniJinja. Suporte texto, expressões, statements, comentários, strings, números, operadores, delimitadores e whitespace control. Registre posição, linha e coluna dos tokens.

**Aceite:** Testes positivos, negativos e diferenciais de tokenização e whitespace aprovados.

### P28.06 — Parser e AST
Execute P28.06. Siga AGENTS.md e o protocolo deste documento.

Implemente Parser e AST tipada. Suporte expressões, statements, blocos aninhados, chamadas e precedência de operadores. Valide sintaxe inválida, diagnósticos e profundidade máxima.

**Aceite:** AST determinística, testes de precedência, aninhamento, localização de erros e entradas inválidas aprovados.

### P28.07 — Sistema de valores e tipos
Execute P28.07. Siga AGENTS.md e o protocolo deste documento.

Implemente undefined, none, booleanos, inteiros, números de ponto flutuante, strings, listas, dicionários, iteráveis e objetos autorizados. Reproduza truthiness, coerção, comparação, igualdade e operações numéricas no escopo de referência.

**Aceite:** Testes diferenciais de valores, limites, tipos incompatíveis e semântica aprovados.

### P28.08 — Compilador de bytecode
Execute P28.08. Siga AGENTS.md e o protocolo deste documento.

Compile AST Jinja em instruções intermediárias ou bytecode. Defina opcodes, constantes, saltos, chamadas, operações de pilha e mapas de localização. Não traduza literalmente Rust.

**Aceite:** Validação de integridade, saltos, pilha e compilação determinística comprovada por testes.

### P28.09 — Máquina virtual
Execute P28.09. Siga AGENTS.md e o protocolo deste documento.

Implemente VM para executar bytecode: pilha, frames, escopos, chamadas, resolução de valores, saída textual e propagação de erros. Inclua CancellationToken, orçamento de instruções, profundidade e tamanho de saída.

**Aceite:** Renderização executável, erros e cancelamento testados; nenhuma saída fictícia.

### P28.10 — Expressões e controle de fluxo
Execute P28.10. Siga AGENTS.md e o protocolo deste documento.

Implemente operadores, short-circuit, if/elif/else, for/else, set, variáveis de loop, acesso a propriedades e condições aninhadas. Implemente break/continue apenas quando suportados pela configuração de referência.

**Aceite:** Resultados e erros equivalentes nos casos selecionados; testes de escopo e loops aprovados.

### P28.11 — Filtros, funções e testes Jinja
Execute P28.11. Siga AGENTS.md e o protocolo deste documento.

Implemente registries extensíveis de filtros, funções e testes. Priorize default, length, lower, upper, trim, replace, join, map, select, reject, int, float, list, sort, range, defined e none.

**Aceite:** Validação diferencial de argumentos, tipos, encadeamento e erros; capacidades indisponíveis explícitas.

### P28.12 — Macros Jinja
Execute P28.12. Siga AGENTS.md e o protocolo deste documento.

Implemente declaração e execução de macros: parâmetros posicionais, nomeados, defaults, escopos, retorno textual, macros aninhadas, recursão controlada e call blocks conforme referência.

**Aceite:** Casos diferenciais de macros, escopo, argumentos inválidos e recursão aprovados.

### P28.13 — Templates múltiplos e imports
Execute P28.13. Siga AGENTS.md e o protocolo deste documento.

Implemente loader de templates, include, import, from import, namespaces, blocks e extends conforme escopo. Detecte dependências circulares e path traversal. Não permita acesso arbitrário a arquivos.

**Aceite:** Testes de composição, resolução, ciclos e isolamento aprovados.

### P28.14 — Segurança e robustez do Jinja
Execute P28.14. Siga AGENTS.md e o protocolo deste documento.

Implemente sandbox, limites de recursos, orçamento de instruções, recursão, timeout e cancelamento. Bloqueie reflection irrestrita, comandos, rede, arquivos arbitrários e objetos internos. Execute testes negativos e fuzzing.

**Aceite:** Limites efetivos sob entradas adversariais, testes de isolamento e exaustão aprovados; documente limites de garantias de memória.

### P28.15 — Compatibilidade e performance do Jinja
Execute P28.15. Siga AGENTS.md e o protocolo deste documento.

Execute harness diferencial DataBuildra.Jinja versus MiniJinja da referência. Compare saída exata, whitespace, tipos, escopos, macros, filtros e erros. Use BenchmarkDotNet para compilação, renderização, cache, throughput e alocações.

**Aceite:** Matriz por feature, resultados reais reproduzíveis e benchmarks com ambiente registrado; divergências obrigatórias resolvidas.

## 03 / Integração Jinja e ELT

### P28.16 — Camada DataBuildra.Jinja.Dbt
Execute P28.16. Siga AGENTS.md e o protocolo deste documento.

Crie camada de integração separada do Jinja genérico. Defina contextos de parsing, compilação e execução. Disponibilize ref(), source(), this, target, execute, var(), env_var() e resolução de relações pelo adapter.

**Aceite:** Testes de dependências, fases, variáveis e proteção de secrets; Jinja genérico permanece desacoplado.

### P28.17 — Configurações inline e precedência
Execute P28.17. Siga AGENTS.md e o protocolo deste documento.

Implemente config() funcional. Crie resolvedor central com precedência equivalente ao escopo dbt. Suporte materialized, schema, alias, unique_key, incremental_strategy, tags, enabled, hooks e on_schema_change.

**Aceite:** Testes de precedência, conflitos e configuração efetiva, incluindo aplicação real da materialização.

### P28.18 — Importação de projetos dbt
Execute P28.18. Siga AGENTS.md e o protocolo deste documento.

Implemente importação de dbt_project.yml, profiles.yml, schema.yml e arquivos de propriedades. Suporte hierarquia, sources, seeds, macros, snapshots, testes, tags, vars e targets no escopo definido. Preserve formato nativo e não altere projetos importados.

**Aceite:** Fixtures dbt importadas sem alterações, configurações comparadas e erros explícitos para recursos não suportados.

### P28.19 — Macros e packages
Execute P28.19. Siga AGENTS.md e o protocolo deste documento.

Integre novo motor Jinja, MacroRegistry, macros SQL, packages e namespaces ao compilador. Implemente adapter.dispatch(), return(), log(), exceptions e resolução por projeto/package.

**Aceite:** Testes de precedência, dispatch, retorno tipado, conflitos e isolamento; macros funcionam pelo fluxo principal.

### P28.20 — Substituição do compilador limitado
Execute P28.20. Siga AGENTS.md e o protocolo deste documento.

Integre DataBuildra.Jinja e DataBuildra.Jinja.Dbt ao ModelCompiler e CLI. Substitua gradualmente NativeTemplateRenderer após regressões. Corrija CTEs, comentários iniciais e strings com ponto e vírgula; valide SQL pelo dialeto, sem bloquear consultas legítimas nem aceitar instruções indevidas.

**Aceite:** Testes end-to-end do compilador, modelos com CTE, SQL válido/inválido e regressões existentes aprovados.

### P28.21 — Incremental em runtime
Execute P28.21. Siga AGENTS.md e o protocolo deste documento.

Corrija is_incremental() constante. Considere fase, existência e tipo da relação, materialização e full-refresh. Implemente run_query(), statement e resultados de consulta conforme contratos de fase e adapter.

**Aceite:** Primeira carga, segunda carga, atualizações, full-refresh e compilação offline validados; sem falso sucesso.

## 04 / Motor e adapters

### P28.22 — Arquitetura de adapters
Execute P28.22. Siga AGENTS.md e o protocolo deste documento.

Remova instanciação direta de SqlServerAdapter na CLI e restrição SQL Server no ProjectLoader. Implemente AdapterRegistry, factories e DI. Delegue quoting, relações, tipos, catálogo, capacidades e materializações ao dialeto.

**Aceite:** Seleção por profile, contratos de adapter, quoting por dialeto e regressões SQL Server aprovados.

### P28.23 — PostgreSQL e DuckDB operacionais
Execute P28.23. Siga AGENTS.md e o protocolo deste documento.

Integre PostgreSQL e DuckDB de ponta a ponta à CLI e Engine. Implemente sessões reais, conexão, transações, catálogo, cancelamento, quoting e materializações suportadas. Use bancos descartáveis.

**Aceite:** Criação, leitura, atualização, rollback e descarte comprovados fisicamente em cada adapter.

### P28.24 — Materializações e estratégias incrementais
Execute P28.24. Siga AGENTS.md e o protocolo deste documento.

Audite view, table, ephemeral e incremental. Diferencie append, merge/upsert e delete+insert conforme adapter. Substitua INSERT SELECT * quando inadequado por mapeamento de colunas. Valide unique_key, chaves compostas, nulos, duplicidades, schema changes, full-refresh e rollback.

**Aceite:** Testes físicos e diferenciais das estratégias suportadas, dados e tipos equivalentes; sem perda ou duplicação indevida.

### P28.25 — DAG, seletores e execução paralela
Execute P28.25. Siga AGENTS.md e o protocolo deste documento.

Corrija seleção parcial; separe dependências selecionadas de relações externas já materializadas. Implemente seleção por nome, path, tag, ancestrais, descendentes, união, interseção e exclusão no escopo dbt.

**Aceite:** DAG, concorrência, skip, fail-fast, cancelamento e determinismo comprovados; seleção parcial válida.

### P28.26 — Seeds, snapshots e freshness
Execute P28.26. Siga AGENTS.md e o protocolo deste documento.

Integre seeds, snapshots e source freshness à CLI e Engine. Corrija schema fixo das seeds; implemente tipos CSV configuráveis/inferidos. Valide SCD2 timestamp/check e exclusões conforme referência.

**Aceite:** Testes físicos de tipos, schemas, reexecução, histórico lógico, timestamps e SLAs de freshness.

### P28.27 — Hooks, testes e comando build
Execute P28.27. Siga AGENTS.md e o protocolo deste documento.

Implemente hooks pre/post, on-run-start/end conforme transações dos adapters. Integre testes genéricos personalizados, singulares, severity, warn/error e store_failures. Unifique modelos, seeds, snapshots e testes no DAG de build.

**Aceite:** Fluxo build completo validado, seleção de recursos, hooks, falhas, transações e bloqueio de dependentes.

### P28.28 — Artefatos, state e defer
Execute P28.28. Siga AGENTS.md e o protocolo deste documento.

Implemente importação/exportação de artefatos dbt apenas nas versões suportadas. Valide manifest, run_results, catalog, sources, state:modified e defer. Preserve formatos nativos e diferencie schemas/versionamento.

**Aceite:** Round-trip, comparação de schemas, seleção por estado, relações deferidas e rejeição de formatos incompatíveis testados.

## 05 / Validação e release

### P28.29 — Auditoria diferencial completa
Execute P28.29. Siga AGENTS.md e o protocolo deste documento.

Execute suíte diferencial contra a referência dbt-main disponível usando fixtures idênticas e schemas isolados. Compare SQL, DAG, configurações, tipos, dados, multiplicidade, materializações, incremental, seeds, snapshots, testes e recuperação de falhas. Publique relatório por adapter, cenário e versão.

**Aceite:** Todos os cenários obrigatórios do escopo aprovado executados e equivalentes; divergências críticas resolvidas. Nenhum teste não executado contado como aprovado.

### P28.30 — Release de compatibilidade e benchmarks
Execute P28.30. Siga AGENTS.md e o protocolo deste documento.

Realize auditoria final de arquitetura, segurança, regressão, compatibilidade e performance. Execute benchmarks de parsing, Jinja, compilação SQL, DAG, execução, memória e inicialização. Use profiling antes de otimizar. Atualize MASTER.md, PROMPTS.md, compatibility.md, status.md e ADRs.

**Aceite:** Aprove a proposta de release 0.2.0 apenas com critérios comprovados. Se houver bloqueio ou regressão, mantenha P28 aberto. Não publique nem faça push; não inicie P35 automaticamente.

## Retomada após interrupção

Leia AGENTS.md, docs/status.md e docs/PROMPTS_P28.md (ou o PDF correspondente). Continue a primeira etapa P28 não concluída, preservando evidências e trabalho existente. Se estiver Bloqueada, verifique se o impedimento foi resolvido; caso contrário, pare e informe. Não repita etapas validadas sem evidência de regressão. Prossiga automaticamente em ordem somente após todos os portões de aceite; encerre em P28.30.

## Encerramento

P28 concluído somente após todos os aceites. P35–P40 permanecem suspensos até nova autorização. A versão 0.2.0 é uma proposta; não representa uma release já publicada. A referência local foi registrada no projeto como 2.0.11, sem commit Git ou CLI executável verificável no ZIP. O MiniJinja deve ser identificado pelo manifesto local e por hashes; ausência de infraestrutura pode bloquear a execução.
