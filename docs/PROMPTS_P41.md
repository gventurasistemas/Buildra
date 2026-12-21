# DataBuildra — P41 v2 | Consolidação, performance e qualidade

**Data:** 15/12/2026 · **Escopo:** P41.00–P41.39 (40 etapas) · **Agente:** Codex GPT 5.6, conforme disponível.

Este arquivo substitui integralmente a proposta anterior P41.00–P41.17 (18 etapas), preservando seus objetivos e ampliando-os. Não substitui P01–P40, P28 ou P28-HF. Não reexecute etapas históricas por padrão. O projeto já existe: evolua o código, não o recrie. Se alguma etapa antiga P41 já tiver sido iniciada, faça a reconciliação por objetivo e evidência em P41.00, nunca pelo número isolado.

## 1. Contexto e evidências da revisão estática

Fontes locais: `DataBuildra.zip` (versão de 15/12/2026) e `DataBuildra_e_dbt-main.zip` (referência anterior). Não houve execução .NET nesta auditoria: o SDK não estava disponível. As sugestões abaixo são hipóteses de melhoria ou lacunas estáticas, não resultados de benchmarks novos.

| Evidência local | Oportunidade a verificar |
|---|---|
| `src/DataBuildra.Compiler/ModelCompiler.cs`, linhas 218–294: `CompileRuntimeAsync` chama `Compile` para montar catálogo em projetos importados e filtra modelos selecionados. | Sessão de compilação compartilhada; evitar renderização global por modelo; corrigir closure ephemeral e defer. |
| `src/DataBuildra.Engine/ExecutionEngine.cs` e `BuildActionEngine.cs`: varredura de `pending`, `Task.WhenAny` e busca de tarefa concluída. | Ready queue com contadores de dependências, propagação por adjacência, execução limitada, evitar repetição de trabalho. |
| `src/DataBuildra.Jinja.Dbt/DbtJinjaRenderer.cs`, linhas 60–62, 113, 155, 161: cópia de catálogos, parse e compilação de bytecode. | Reuso de catálogos imutáveis, AST e bytecode; cache seguro por conteúdo/contexto. |
| `src/DataBuildra.Jinja/JinjaVirtualMachine.cs`, linhas 46–88: parse na composição de templates, dicionários e cópias de escopo. | Medir alocações, composição e dispatch; otimizar somente hotspots. |
| `src/DataBuildra.Core/Seeds.cs`, linhas 15–22: leitura integral do arquivo, materialização de linhas e hash. | Streaming e parsing CSV correto, memória limitada. |
| `src/DataBuildra.Adapters.SqlServer/SqlServerAdapter.cs`, linhas 52–59; `DuckDbAdapter.cs`, 158–167. | INSERT por linha; bulk/batch transacional por capacidade do driver. |
| `src/DataBuildra.Artifacts/ArtifactStore.cs`, linhas 95–117, 179–224, 247: strings JSON e escrita/redação. | Streaming, serialização eficiente, publicação atômica e sanitização preservada. |
| `src/DataBuildra.State/SqliteStateStore.cs`: snapshots serializados e persistidos. | Cache incremental versionado, escrita em lote, concorrência e invalidação. |
| `src/DataBuildra.Api/MetadataStore.cs`: listagens completas, queries e chave de idempotência global; `DataBuildra.Web/src/app/app.ts`: chamadas e assinaturas por seleção de projeto. | Índices e paginação; isolamento; cancelamento de requisições obsoletas e UI escalável. |
| `benchmarks/DataBuildra.Jinja.Benchmarks/Program.cs` e `docs/specs/observability-performance.md`: microbenchmarks e ShortRun. | Harness macro e comparação controlada com dbt. |
| `docs/RELEASE_AUDIT.md`: NO-GO; 211 aprovações e 8 falhas de infraestrutura relatadas. | CI reproduzível e release gate; não confundir tarefa concluída com release aprovada. |

Referências de REA no `../dbt-main` (somente leitura): `crates/dbt-scheduler/src/schedule.rs` (grafo e scheduling), `crates/dbt-tasks-sa/src/compiled_sql_cache.rs` (cache de SQL e spans), `crates/dbt-adapter-engine/src/duckdb/seed.rs` (ingestão em lote), `crates/dbt-jinja/minijinja/` (semântica Jinja), `crates/dbt-state/`, `crates/dbt-parser/`, `crates/dbt-compilation/` e `crates/dbt-adapter/`. A árvore de referência não tem proveniência Git completa segundo a auditoria anterior; não a trate como a release oficial. Use o executável oficial fixado em `docs/REFERENCE_ENVIRONMENT.md` para comparações comportamentais, registrando versão, hash, adapter e limites. Não copie código literalmente nem funcionalidades comerciais de licença incompatível.

## 2. Regras de execução e aceite (aplicam-se a todos os prompts)

- Diretório de trabalho: `E:\03-Projetos\DBT\DataBuildra`; referência local: `../dbt-main`. Caminhos relativos para scripts e CI. Não modificar a referência.
- Motor C#/.NET 10; SQL, YAML e JSON permitidos; Angular/TypeScript no frontend; Dapper, ADO.NET e Stored Procedures quando pertinentes; sem EF. Sem Python/Rust/dbt em runtime; referências externas somente no ambiente de testes. Open source Apache-2.0, sem open-core; auditar licenças de novas dependências.
- Na primeira etapa, reconciliar as autorizações antigas em AGENTS.md com a autorização explícita P41 v2. Preservar histórico, corrigir instruções obsoletas (inclusive o starter) e manter P42+ não autorizado. Não sobrescrever alterações do usuário, nem excluir dados/artefatos históricos sem inventário e autorização quando necessário.
- Uma etapa ativa por vez, em ordem. REA direcionada -> SDD (contrato e casos extremos) -> TDD (reprodução falhando quando cabível) -> implementação mínima e refatoração -> validação diferencial/integração -> documentação. Reutilizar módulos existentes; não criar implementações paralelas desnecessárias.
- Antes de cada etapa: ler AGENTS.md, MASTER.md, status.md, esta trilha e especificações pertinentes. Marcar Em andamento; registrar baseline/escopo e critérios. Após a etapa: atualizar status.md, compatibility.md, specs e ADRs pertinentes; guardar comandos, resultados, commit/árvore, artefatos e próximo ID. Atualizar uma única tabela canônica, sem apagar o histórico.
- Executar build Release com warnings como erros, testes unitários e suítes pertinentes; executar gate completo nos checkpoints P41.01, P41.30, P41.38 e P41.39 conforme disponibilidade/escopo (P41.01 registra baseline e falhas conhecidas). Falhas de infraestrutura nunca são aprovação. Regressões novas impedem avanço. Uma falha conhecida que pertence a etapa futura pode ficar explicitamente registrada como baseline NO-GO em P41.00–02, sem marcar o requisito de produto aprovado. Se impossibilitar medir/validar a etapa corrente, registrar Bloqueado e parar. Não alterar critérios para esconder falhas.
- Testes reais: CLI, API, Worker, Scheduler, Angular e bancos descartáveis, conforme escopo. Sem produção, sem credenciais em logs, sem chamadas externas não autorizadas. Não confundir teste unitário de componente com suporte operacional. Não usar retornos antecipados para simular sucesso. Registrar pass/fail/skip/bloqueado separadamente.
- Sem publicação, push, tag, registro de marca, alteração destrutiva ou downloads não aprovados. Se uma dependência externa for necessária, usar referência previamente autorizada e verificada ou registrar o bloqueio. Pode criar commits locais somente se permitido pelo usuário e sem incluir mudanças alheias.
- Não avançar para P42. P41.39 emite GO/NO-GO técnico; GO não autoriza publicação. Se houver bloqueio real, interromper e registrar causa, reprodução e como retomar. Se a sessão acabar, retomar pelo primeiro ID não concluído, sem repetir resultados aprovados.

## 3. Protocolo de performance (obrigatório para etapas de otimização)

1. Baseline antes da mudança: mesmo commit/base, hardware, SO, arquitetura, versão do SDK/runtime, Release, configuração GC, threads, versões de drivers/bancos e dataset. Fixar seed aleatória. Registrar se processo frio, cache frio, cache aquecido ou execução incremental. Separar profiling de benchmark sem profiler.
2. Medir microbenchmarks com BenchmarkDotNet (tempo, alocações, GC) e macrobenchmarks por processos CLI independentes. Workloads: 10/100/500/1.000/5.000/10.000 modelos, DAG linear/largo/diamante, macros/ephemeral, cache hit/miss, alterações pontuais, seeds 1k/100k/1M linhas e concorrência 1/2/4/8/16 conforme capacidade. Escalonar com limites de memória/tempo; timeout/OOM é resultado, não descartar. Incluir bancos físicos e plataforma com carga sintética; distinguir tempo de banco, rede e motor.
3. Registrar mediana, p95 quando houver amostra suficiente, dispersão/intervalos, CPU, pico RSS/working set, memória gerenciada/alocações, GC, throughput, número de renders, visitas de nós, queries/round-trips e erros. Gerar CSV/JSON e relatório Markdown com comandos reproduzíveis. Não usar somente ShortRun para concluir superioridade. Alternar ordem de execução e repetir em condições equivalentes.
4. Definir orçamento por workload antes da otimização. Meta proposta, ajustável com justificativa: reduzir pelo menos 20% no hotspot medido quando viável; impedir regressão material (referência inicial 5% em mediana e 10% em pico RSS/p95, somente acima do ruído medido). São metas de investigação, não ganhos já obtidos nem promessa universal. Se não houver ganho confiável, manter versão simples ou justificar benefício distinto. Não maquiar benchmarks reduzindo trabalho ou segurança.
5. Preservar semântica: SQL, DAG, dados, tipos, nulls, duplicidades, ordem quando contratual, erros, artefatos e isolamento. Cache invalidado por conteúdo, macros transitivas, versão, dialeto, configuração, target e opções relevantes; segredos nunca em chave persistida em claro. Não cachear resultados de run_query, estado de catálogo ou efeitos colaterais sem escopo/consistência comprovados.
6. Comparar com dbt OSS fixado apenas em workloads e funcionalidades equivalentes, mesmo banco/dados/hardware/threads, e separar tempos de startup e I/O. Incompatível ou não suportado = N/A com motivo, não velocidade zero. Sem ranking ou alegação de superioridade sem medições equivalentes. Registrar licenças e hashes das referências.

Estrutura proposta (adaptar à existente): `docs/performance/BASELINE.md`, `docs/performance/RESULTS.md`, `docs/performance/BUDGETS.md`, `benchmarks/`, `scripts/performance/`, `target/performance/` (artefatos volumosos fora do Git), `docs/rea/`, `docs/specs/`, `docs/adr/`.

## 4. Prompts sequenciais

### P41.00 — Reconciliação e escopo
Audite P01–P40 e P28-HF contra código e evidências; reconcilie AGENTS.md, MASTER.md, status.md, compatibility.md e RELEASE_AUDIT.md. Registre baseline NO-GO, autorização P41 v2 e lacunas sem reabrir etapas indiscriminadamente.
**Aceite:** tabela canônica 40 IDs, histórico preservado, versão/árvore e bloqueios identificados; conflitos de instruções resolvidos.

### P41.01 — Infraestrutura de testes reproduzível
Separe suites unitárias, integração, diferencial e segurança. Provisione bancos descartáveis e referências oficiais fixadas; configure CI Windows/Linux, TRX, cobertura e falhas explícitas de infraestrutura. Registre regressão baseline.
**Aceite:** runner limpo reproduzível, testes obrigatórios executados ou bloqueio explícito; falhas conhecidas catalogadas, nenhuma aprovação falsa.

### P41.02 — Baseline de performance e profiling
Crie harness micro/macro com projetos sintéticos, perfis CPU/memória/I/O e métricas do protocolo. Meça código atual e dbt em cenários equivalentes antes das refatorações.
**Aceite:** relatórios brutos e reproduzíveis, budgets definidos, hotspots priorizados e limitações registradas.

### P41.03 — CompilationSession compartilhada
Elimine recompilação global por modelo; construa catálogo/configuração efetiva e contexto imutável reutilizável por parse, compile, run e build. Separe preparação global e render runtime.
**Aceite:** contadores comprovam ausência de recompilação global por nó; SQL e dependências preservados; escala medida.

### P41.04 — Runtime, ephemeral e defer
Corrija closure transitiva ephemeral, relações efetivas, alias/schema/target, defer, full-refresh e contexto runtime. Reutilize a CompilationSession sem cachear efeitos de banco indevidamente.
**Aceite:** testes CLI físicos nos três adapters, seleção isolada, CTE existente e incremental; sem divergência não documentada entre plano e execução.

### P41.05 — SQL parser multidialeto
Consolide parsing/AST SQL para validação e expansão de CTEs/referências; elimine substituição textual ambígua. Estude parsers .NET compatíveis e análise original do dbt; preserve SQL fora do subconjunto com diagnóstico claro.
**Aceite:** fixtures T-SQL/PostgreSQL/DuckDB, quoting, comentários, strings, CTEs e erros; sem execução inesperada; custo medido.

### P41.06 — Parsing incremental e cache de compilação
Implemente cache por conteúdo e dependências transitivas para YAML, modelos, macros e SQL puro. Invalide por dialeto/config/target/versão; suporte cache corrompido, alterações pontuais e concorrência.
**Aceite:** cold/warm/incremental comparados; mudança de macro invalida dependentes corretos; cache limitado e sem segredos.

### P41.07 — Cache Jinja integrado
Reutilize AST e bytecode imutáveis no fluxo real do DbtJinjaRenderer, incluindo imports/macros; evite cópias de catálogos estáveis e isole globals/escopos por execução.
**Aceite:** hits/misses/evictions observáveis; invalidade correta, concorrência segura, equivalência diferencial e medição de alocações.

### P41.08 — Jinja VM e alocações
Profile lexer, parser, VM, builtins e composição. Otimize tokens, pilha, escopos, strings, boxing e dispatch apenas onde medido; avalie Span, pooling seguro e coleções imutáveis.
**Aceite:** contratos Jinja, limites, cancelamento e fuzzing preservados; ganho comprovado ou mudança rejeitada.

### P41.09 — DAG e scheduler do motor
Substitua varreduras de pending por ready queue, indegree e adjacência; consolide execução homogênea/heterogênea e propagação de falhas. Preserve determinismo e seleção transitiva.
**Aceite:** DAG linear/largo/diamante até 10k nós, ciclos, skip/fail-fast e cancelamento; visitas a nós/arestas e tempo medidos.

### P41.10 — Concorrência e backpressure
Aplique concorrência limitada por adapter, conexão e projeto; separe CPU de I/O; revise Task.WhenAny, drenagem de tarefas, timeouts e cancelamento. Avalie Channels e quotas justas sem Task.Run para I/O.
**Aceite:** não exceder limites nem abandonar tarefas; testes de falha e carga 1–16 workers/threads; throughput, latência e memória registrados.

### P41.11 — Importação de projetos dbt
Amplie DbtProjectLoader para PostgreSQL e SQL Server conforme contratos de referência disponíveis; complete profiles, targets, vars, seletores e diagnóstico de incompatibilidade.
**Aceite:** fixtures CLI nativas/importadas por adapter; configuração e dados comparados; recursos não suportados rejeitados explicitamente.

### P41.12 — Macros e packages
Amplie namespaces, dispatch, filtros, macros, resolução de packages e lock de dependências; use fixtures open source versionadas, com política de download/segurança e invalidação transitiva.
**Aceite:** testes com packages locais e remotos autorizados; conflitos/versões/ciclos tratados; diferencial real, sem paridade presumida.

### P41.13 — Contratos e governança
Integre contracts, versões, access/groups, exposures e métricas ao compilador, DAG, materializações e artefatos; valide tipos/colunas, autorização e evolução de schemas.
**Aceite:** build real rejeita contrato/access inválidos; fixtures positivas/negativas e compatibilidade delimitada.

### P41.14 — SDK e adapters extensíveis
Consolide interfaces de capacidades e descoberta/registro de plugins opt-in, versionados e confiáveis; elimine acoplamentos concretos dos hosts, preserve compatibilidade pública.
**Aceite:** adapter de teste registrado sem alterar CLI/Engine; suite de conformidade e diagnóstico de capacidades ausentes.

### P41.15 — Conexões, catálogo e round-trips
Profile sessões, pooling e introspecção. Reutilize data sources/pools corretamente, agrupe consultas de catálogo e evite N+1; cache catálogo somente com invalidação após DDL e isolamento adequado.
**Aceite:** contagem de conexões/queries reduzida quando aplicável; testes de transação, concorrência, cancelamento e catálogo atualizado.

### P41.16 — Materializações SQL eficientes
Otimize view/table/incremental por dialeto, staging, DDL, merge/delete+insert, índices e predicates; use planos de execução em banco descartável, mantendo transação e rollback.
**Aceite:** primeira carga, incremental, full-refresh e falhas atômicas comparados em dados/tipos; tempos de banco e motor separados.

### P41.17 — Seeds streaming e bulk
Substitua leitura integral e INSERT por linha por CSV streaming e carga em lote; avalie SqlBulkCopy, COPY binário PostgreSQL e Appender/alternativa DuckDB suportada. Preserve hash, quoting, tipos e nulls.
**Aceite:** 1k/100k/1M linhas quando viável; memória limitada, rollback, cancelamento e equivalência de dados; nenhum SQL com valor concatenado.

### P41.18 — Snapshots, freshness e qualidade
Consolide snapshots nos três adapters ou delimite capacidade ausente; revise SCD2, deleções, relógio, testes genéricos/singulares, hooks e freshness. Reduza queries redundantes sem alterar semântica.
**Aceite:** histórico multi-run, falhas e warnings, freshness e hooks físicos; resultado comparado e limitações documentadas.

### P41.19 — Artefatos e interoperabilidade
Evolua manifest/run_results/catalog/sources versionados e import/export dbt no escopo suportado; otimize JSON streaming e escrita atômica com sanitização. Avalie Parquet somente se houver requisito comprovado.
**Aceite:** round-trip, schema validation, arquivos grandes, redaction, corrupção e concorrência; memória medida.

### P41.20 — State, fingerprints e defer persistentes
Otimize SQLite, transações em lote, índices e fingerprints incrementais; garanta state:modified, defer e recuperação após crash. Separe cache descartável de estado durável.
**Aceite:** alterações diretas/transitivas, versões, concorrência e recuperação; invalidar precisamente, nunca perder estado válido.

### P41.21 — Lineage por coluna escalável
Evolua P34 explicitamente no escopo P41: reutilize AST e catálogo, cacheie análise por conteúdo, amplie SQL suportado e mantenha Unknown para ambiguidades.
**Aceite:** fixtures multidialeto, não inventar origens, regressão de contratos e custo em DAG grande medido.

### P41.22 — API → fila → Worker → Engine
Conecte registro de execução e fila persistente de forma atômica; crie host operacional com execução de projetos nativos/importados, status e artefatos. Use contratos compartilhados com CLI.
**Aceite:** Angular/API cria execução real, Worker transforma banco, status e artefatos corretos; testes ponta a ponta com PostgreSQL.

### P41.23 — Confiabilidade do Worker
Corrija agregação NodeResult, heartbeat, lease, fencing, cancelamento, retry limitado, recovery e idempotência. Evite prometer exactly-once para SQL não idempotente.
**Aceite:** dois Workers concorrentes, falha real, lease expirado, crash, reinício e retry; nenhum sucesso falso nem efeito duplicado não tratado.

### P41.24 — Scheduler persistente
Integre Scheduler e fila com cron completo, timezone, DST, misfire real, no-overlap, retries e deduplicação. Avalie biblioteca open source madura ou implementação equivalente testada.
**Aceite:** múltiplas instâncias e relógio controlável; finais de semana, DST e downtime; ocorrências persistidas corretamente.

### P41.25 — Segurança e isolamento
Corrija idempotência por projeto, RBAC/IDOR, paths e symlinks, secrets, permissões de SQL e extensões. Endureça Jinja contra amplificação de memória/CPU e callbacks; avalie isolamento por processo/SO.
**Aceite:** testes adversariais, isolamento entre projetos, quotas e cancelamento; nenhuma credencial em logs/artefatos; riscos restantes explícitos.

### P41.26 — Performance e contratos da API
Adote paginação estável, filtros e índices de metadados/fila; otimize queries Dapper/ADO.NET e evite N+1. Avalie streaming e ETags com cache segregado por autorização.
**Aceite:** contratos versionados, paginação sem duplicidade/perda sob cenário definido; p50/p95, throughput, queries e memória sob carga.

### P41.27 — Angular e experiência operacional
Otimize lazy loading, requisições canceláveis, paginação/virtualização, renderização de DAG, signals/track e atualização de status; melhore acessibilidade, erros e feedback de execução.
**Aceite:** testes unitários/E2E, grandes listas/grafos, troca de projeto sem resposta obsoleta; bundle e métricas de carregamento comparadas.

### P41.28 — Observabilidade e quotas reais
Integre OpenTelemetry opt-in, tracing CLI/API/Worker/banco, métricas e logs sanitizados; aplique ExecutionQuota e readiness de dependências. Evite cardinalidade alta e overhead excessivo.
**Aceite:** traces correlacionados, falha de banco altera readiness, quotas efetivas, ausência de telemetria externa padrão e overhead medido.

### P41.29 — Docker e implantação completa
Crie imagens/Compose para API, Angular/Nginx, Worker, Scheduler e PostgreSQL; OIDC opcional. Use non-root, volumes, healthchecks, secrets e limites; valide instalação limpa Linux.
**Aceite:** compose sobe plataforma real, executa projeto e sobrevive reinício; smoke tests e consumo de imagem/memória registrados.

### P41.30 — Qualidade e regressão integrada
Amplie testes de propriedade, fuzzing, contratos, concorrência e integração; execute checkpoint integral, inspecione cobertura dos fluxos críticos e flakiness. Não use percentual de cobertura como único aceite.
**Aceite:** TRX e cobertura do mesmo commit, todos gates obrigatórios executados e aprovados ou etapa bloqueada; regressões corrigidas.

### P41.31 — Auditoria diferencial expandida
Compare CLI DataBuildra e dbt OSS fixado: projetos equivalentes, macros/packages, seletores, ephemeral, incremental, snapshots, hooks, contratos e artefatos. Amplie além de DuckDB onde referência permitir.
**Aceite:** matriz por versão/adapter/recurso, resultados reais e limitações; incompatibilidade conhecida não vendida como paridade.

### P41.32 — Benchmark comparativo escalável
Execute novamente a matriz de P41.02, separando cold/warm/incremental e tempo de banco. Compare com baseline e dbt em escopo equivalente, registre p95, CPU, RSS, GC, round-trips e escalabilidade.
**Aceite:** dados brutos e gráficos reproduzíveis; regressões fora do budget investigadas; sem comparação de funcionalidades diferentes.

### P41.33 — Tuning do runtime e publicação .NET
Avalie Tiered PGO, ReadyToRun, GC workstation/server, limites de heap e startup self-contained/framework-dependent. Avalie trimming/AOT somente após verificar drivers, reflexão, plugins e compatibilidade.
**Aceite:** matriz Windows/Linux com startup, RSS, throughput e tamanho; escolha justificada, fallback preservado e testes completos pertinentes.

### P41.34 — Profiling final e otimização seletiva
Reprofile hotspots remanescentes com ferramentas .NET; avalie source-generated JSON/logging, FrozenDictionary, pooling e redução de LINQ/boxing apenas em caminhos medidos. Remova otimizações sem benefício.
**Aceite:** comparação antes/depois e regressão semântica, budgets atendidos ou NO-GO justificado; código legível e sem complexidade prematura.

### P41.35 — CLI, diagnóstico e migração
Consolide help, exit codes, logs JSON, diagnósticos, dry-run, seleção e UX de migração dbt; alinhe hosts e capacidades anunciadas. Evite custo de startup de comandos offline simples.
**Aceite:** scripts de smoke Windows/Linux, mensagens acionáveis, nenhum efeito destrutivo em dry-run, documentação e tempo de startup medido.

### P41.36 — Distribuição e supply chain
Consolide versionamento e artefatos únicos, lock de dependências, SBOM, hashes, assinatura/proveniência e rollback testável; audite licenças e vulnerabilidades aplicáveis sem publicar.
**Aceite:** instalação limpa Windows/Linux/Docker, hashes vinculados ao commit, política de CVEs aplicada, sem versões ambíguas; assinatura real ou bloqueio.

### P41.37 — Documentação e governança open source
Atualize README, quickstart, CLI/API, arquitetura, ADRs, compatibilidade, migração, performance, segurança, troubleshooting, contribuição e operações. Documente limites de escala e próximos adapters sem prometer suporte.
**Aceite:** exemplos executados, links/contratos coerentes, licenças e atribuições revisadas, documentação pública em inglês e orientações PT-BR quando úteis.

### P41.38 — Gate integral reproduzível
Execute CI unit/integration/compatibility/security/benchmark/Docker e testes de instalação em árvore única; valide artefatos, rollback, isolamento e ausência de dependências proibidas em runtime.
**Aceite:** todos portões obrigatórios com evidências do mesmo commit, sem skip silencioso; qualquer falha obrigatória bloqueia promoção.

### P41.39 — Auditoria final GO/NO-GO
Audite os 40 aceites, histórico, risco residual, paridade delimitada e performance. Emita relatório técnico de release e roadmap P42+ separado; não publique nem avance automaticamente.
**Aceite:** decisão GO somente com gate completo, riscos/limites explícitos e versão adequada; NO-GO fundamentado se qualquer critério obrigatório faltar. Autorizações externas continuam pendentes.

## 5. Mapeamento da proposta anterior (18 etapas)

| P41 anterior | P41 v2 |
|---|---|
| .00 Auditoria | .00 |
| .01 CompilationSession | .03, .06 |
| .02 Runtime/ephemeral | .04 |
| .03 Parser SQL | .05 |
| .04 Importação dbt | .11 |
| .05 Macros/packages | .07–08, .12 |
| .06 Governança | .13 |
| .07 API/Worker | .22 |
| .08 Worker | .23 |
| .09 Scheduler | .24 |
| .10 Segurança | .25 |
| .11 Observabilidade | .28 |
| .12 Docker | .29 |
| .13 CI | .01, .30, .38 |
| .14 Diferencial | .31 |
| .15 Performance | .02–10, .15–21, .26–28, .32–34 |
| .16 Distribuição | .36 |
| .17 Release gate | .38–39 |

## 6. Prompt controlador inicial

Leia AGENTS.md, docs/MASTER.md, docs/status.md, docs/compatibility.md, docs/PROMPTS.md, docs/PROMPTS_P28.md, docs/PROMPTS_P28_HF.md, docs/REFERENCE_ENVIRONMENT.md, docs/RELEASE_AUDIT_P28.md, docs/RELEASE_AUDIT.md e docs/PROMPTS_P41.md (v2).

Autorizo a trilha P41 v2, de P41.00 a P41.39, substituindo a proposta antiga de 18 etapas. Reconcilie as autorizações históricas em AGENTS.md e status.md sem apagar o histórico. Comece por P41.00. Execute automaticamente uma etapa por vez, em ordem, com REA, SDD, TDD, testes diferenciais, profiling e benchmarks reproduzíveis. Preserve o código correto e não recrie o projeto. Consulte ../dbt-main somente quando necessário, em modo leitura, e utilize referências oficiais fixadas para testes. Motor nativo C#/.NET 10, sem Python/Rust/dbt em runtime, sem EF, 100% open source. Antes de otimizar, meça o baseline; comprove ganho e preserve semântica. Siga os aceites e regras do arquivo. Não avance com bloqueios reais ou testes obrigatórios não comprovados; registre falhas de baseline conforme o protocolo. Atualize status, specs, ADRs, compatibilidade e evidências a cada etapa. Continue sem confirmação entre etapas aprovadas; interrompa se bloqueado. Não publique, faça push, tag, execute em produção ou modifique a referência. Encerre em P41.39 com auditoria GO/NO-GO, relatório antes/depois e limitações.

## 7. Prompt de retomada

Retome P41 v2 pelo primeiro ID não concluído em docs/status.md, seguindo AGENTS.md e docs/PROMPTS_P41.md. Revalide a evidência da etapa ativa, resolva o bloqueio quando possível e continue sequencialmente até P41.39, sem repetir etapas aprovadas nem publicar.
