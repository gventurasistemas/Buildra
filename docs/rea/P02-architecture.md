# P02 — Arquitetura REA: fluxos e invariantes observados

Data da coleta: 09/12/2026. Referência: `E:/03-Projetos/DBT/dbt-main`, somente leitura. Identidade observável, licença, inventário de módulos e lacunas de commit/v1: [P01-inventory.md](P01-inventory.md).

Este é um mapa arquitetural e comportamental da referência observada. Não é especificação de DataBuildra, não declara compatibilidade e não autoriza cópia ou tradução literal. A implementação própria continuará em C#/.NET 10, sob contratos a definir em P03.

## Visão de fluxo observada

```mermaid
flowchart LR
    CLI[CLI e argumentos] --> COMP[DbtProjectCompilation]
    LOAD[Loader: projeto, perfis, pacotes, arquivos] --> COMP
    PARSE[Parser e resolver] --> COMP
    COMP --> ENV[Ambiente de templates]
    COMP --> STATE[Estado resolvido e cache]
    STATE --> PLAN[Schedule: seleção e dependências]
    ENV --> RUN[Executor de tarefas]
    PLAN --> RUN
    RUN --> ADAPTER[Adapter / conexões]
    RUN --> MAT[Materializações e hooks]
    RUN --> META[Metadados e artefatos]
    STATE --> HASH[Hashes e seleção por estado]
```

Os principais pontos de orquestração observados são `DbtCompilationDriver::compile` e `DbtTaskExecutionDriver::run_tasks` em `crates/dbt-main/src/driver.rs`. Eles expõem compilação, ambiente de template, mudanças incrementais, schedule, token de cancelamento, cache anterior e gravação opcional de metadados.

## Parse, load e resolução

```mermaid
flowchart TD
    A[Argumentos / raiz de projeto] --> B[dbt_loader::load]
    B --> C[Descoberta e filtro de arquivos]
    B --> D[Perfis, variáveis e pacotes]
    C --> E[Assets e configuração]
    D --> E
    E --> F[dbt_parser::resolver::resolve]
    F --> G[ResolverState / nós / dependências resolvidas]
    G --> H[DbtProjectCompilation]
```

| Evidência | Comportamento observado | Confiança |
|---|---|---|
| `crates/dbt-loader/src/loader.rs`: `load`, `load_inner`, `collect_all_files`, `merge_vars`, `deep_merge_yaml`, `should_exclude_path` | A camada de load agrega projeto/perfis/variáveis, descobre arquivos e contém validações de caminhos, extensões e merge de variáveis. | Observado por símbolos e testes locais. |
| `crates/dbt-parser/src/resolver.rs`: `resolve`, `resolve_inner`, `check_access`, `check_relation_uniqueness`, `resolve_package_waves` | A resolução recebe o estado carregado, acrescenta dependências e valida acesso/relações/pacotes antes de produzir estado resolvido. | Observado por símbolos. |
| `crates/dbt-main/src/compilation.rs`: `DbtProjectCompilation::initialize*`; `crates/dbt-compilation/src/core.rs` chama `dbt_parser::resolver::resolve` | A compilação compõe carregamento/resolução em uma representação de projeto compilado. | Observado por chamadas/símbolos. |

Casos extremos com evidência de testes: exclusão de caminhos de testes genéricos, diretórios de projeto aninhados, extensões de arquivo, variáveis YAML que não são mapeamentos e precedência de variáveis CLI/projeto. Os caminhos incluem `dbt-loader/src/loader.rs` (testes internos) e `dbt-parser/src/resolver.rs`.

## Compilação e templates

```mermaid
flowchart LR
    NODE[Nó resolvido] --> CTX[NodeJinja / contexto]
    CTX --> RENDER[render_sql]
    MACROS[Macros, var, env_var] --> RENDER
    DEPS[ref/source resolvidos] --> RENDER
    RENDER --> SQL[SQL renderizado]
    SQL --> TASK[Execução ou artefato]
```

| Evidência | Invariante / comportamento observado |
|---|---|
| `crates/dbt-tasks-sa/src/node_run.rs`, `NodeJinja::render` | O contexto de render inclui relações de dependências e pode receber `this`; o comentário do código identifica macros, `var`, `env_var`, `target`, `ref` e `source` como insumos do render. |
| `NodeJinja::render_data_test` | Render de teste preserva valores de `config()` registrados para o teste. |
| `NodeJinja::render_with` | A ausência do ambiente de template falha explicitamente; o render é deslocado para trabalho bloqueante porque macros podem consultar o warehouse. |
| `crates/dbt-main/src/driver.rs`, `write_metadata` | Gravação de metadados é ignorada quando `write_metadata` está desabilitado ou o comando é `Show`. |

Implicação para DataBuildra: o starter atual continua deliberadamente offline e com `ref`/`source` literais. Não se deve inferir que macros ou acesso ao banco durante render serão adotados; P03 deverá decidir limites e contratos nativos.

## DAG, seleção e planejamento

```mermaid
flowchart LR
    RES[ResolverState] --> SEL[Seletores include/exclude]
    PREV[Estado anterior opcional] --> SEL
    SEL --> SCHED[build_schedule / Schedule]
    SCHED --> READY[Ordem de execução]
    READY --> TASKS[Tarefas selecionadas]
```

| Evidência | Invariante / caso extremo observado |
|---|---|
| `crates/dbt-tasks-sa/src/compilation_pipeline.rs`: `schedule`, `schedule_with_select`, `schedule_with_unique_ids` | O schedule é construído do estado resolvido, seleção/exclusão, estado anterior opcional e token de cancelamento. Seleção explícita substitui, em vez de mesclar, a inclusão configurada nesse caminho. |
| `crates/dbt-dag/src/schedule.rs`, `Schedule::debug_assert_invariants` | Nós de fronteira e selecionados devem ser disjuntos; fontes e modelos externos não podem estar na seleção executável e devem ficar apenas na fronteira. |
| Testes em `compilation_pipeline.rs` | Há cenários para adapter não declarado, ciclos de seletor e wildcard de seletor que falha de forma fechada. |
| `crates/dbt-parser/src/resolver.rs`, `add_linked_dependencies` | Testes cobrem evitar dependência duplicada, auto-dependência e dependência sem nó. |

## Execução, adapters e cancelamento

```mermaid
flowchart TD
    S[Schedule] --> R[DbtProjectCompilation::run_tasks]
    R --> N[NodeRunCtx]
    N --> Q[AdapterStore / Adapter]
    Q --> C[ConnectionGuard / AdapterConnectionFactory]
    C --> DB[(Banco de destino)]
    R --> X[Resultados, cache e diagnósticos]
```

| Evidência | Comportamento observado |
|---|---|
| `crates/dbt-main/src/driver.rs`, `DbtTaskExecutionDriver::run_tasks` | A execução recebe schedule, token de cancelamento, mudanças incrementais e cache anterior; o tipo concreto de compilação/cache é validado por downcast antes de delegar. |
| `crates/dbt-tasks-sa/src/node_run.rs`, `NodeJinja::query_on` | Consultas são encaminhadas ao adapter correspondente ao tipo e executadas no pool de runtime. |
| `crates/dbt-adapter/src/connection.rs`, `AdapterConnectionFactory`, `ConnectionGuard` | O módulo contém factory/guard, cache de conexão local à thread, fechamento/reciclagem e testes de ciclo de vida. |
| `crates/dbt-adapter/src/connection.rs`, `open_transaction`, `clear_open_transaction` | Transação aberta é tratada como estado explícito de conexão. |

P02 não executou nenhum banco. Portanto, os detalhes de isolamento, retry, cancelamento efetivo e semântica por adapter continuam observações de código, não validação comportamental em ambiente real.

## Materializações, testes e transações

```mermaid
flowchart LR
    NODE[Nó renderizado] --> H1[Hooks pré]
    H1 --> M[Materialização por tipo]
    M --> TX[Encerrar transação do nó]
    TX --> H2[Hooks pós]
    M --> RES[Resultado / resposta]
```

| Evidência | Invariante / caso extremo observado |
|---|---|
| `crates/dbt-tasks-sa/src/materialize.rs`: `materialize_model`, `materialize_seed`, `materialize_snapshot`, `materialize_test` | Existem caminhos distintos de materialização para modelo, seed, snapshot e teste. |
| `execute_node_hooks`, `end_node_transaction` no mesmo arquivo | Hooks e término de transação são operações explícitas no fluxo de materialização. |
| Testes em `materialize.rs` | Cobrem terminadores SQL, múltiplas instruções, separação de hooks/transações e comparações de valores complexos/nulos/ordem. |
| `crates/dbt-state/src/materialization.rs`: `is_view`, `is_table`, `is_submittable` | Materialização vazia normaliza para view; `ephemeral` e `semantic_view` não são submetíveis; tipos desconhecidos podem ser tratados como customizados nesse contexto. |

Implicação para DataBuildra: a política inicial create-only de tabelas e transação por materialização é uma decisão do starter, não paridade. P03/P14 deverão definir contratos próprios de promoção, rollback, hooks e locks.

## Estado, hashes e metadados

```mermaid
flowchart LR
    SRC[SQL, config, macros, vars, env] --> HASH[node_state_hashes]
    HASH --> CHANGE[Estado/mudança incremental]
    CHANGE --> PLAN[Seleção e schedule]
    RUN[Resultados] --> META[Manifesto e metadados]
```

| Evidência | Comportamento observado |
|---|---|
| `crates/dbt-state/src/hash.rs`, `node_state_hashes` | O módulo calcula hashes de corpo, configuração, macros, contrato, representação de referência e variáveis de runtime. |
| Testes em `hash.rs` | Cobrem determinismo, var/env, dependências transitivas de macro, configuração e ciclos de variáveis. |
| `crates/dbt-main/src/driver.rs`, `write_metadata` | Manifesto é construído a partir de resultados/estado resolvido e remetido à camada de metadados quando habilitada. |

Não foi feita análise de schema de artefatos ou compatibilidade JSON nesta etapa; ela depende de contratos de P03 e do trabalho diferencial de P28.

## Limites, riscos e decisões para DataBuildra

1. A referência observada é heterogênea (Rust e Python) e sem commit Git local; seus nomes e caminhos não substituem evidência diferencial.
2. Os diagramas mostram relações observadas, não uma prescrição de classes/projetos C#. DataBuildra manterá `Core` isolado, interfaces de adapter e execução própria.
3. Renders que podem acessar banco, hooks, cache remoto e adapters múltiplos exigem decisão de segurança explícita; não devem ser incorporados por semelhança de comportamento.
4. Os limites do starter — compilação offline, parser nativo reduzido, SQL Server inicial e executor sequencial — seguem vigentes até especificação/testes próprios.
5. P03 deve converter apenas requisitos escolhidos em contratos, invariantes, fixtures e critérios de aceite; P02 não criou API ou funcionalidade.

## Reprodutibilidade

Foram usados apenas comandos de leitura (`rg --files`, `rg -n` e `Get-Content`) sobre `../dbt-main`. Evidências principais: `crates/dbt-main/src/driver.rs`, `crates/dbt-main/src/compilation.rs`, `crates/dbt-loader/src/loader.rs`, `crates/dbt-parser/src/resolver.rs`, `crates/dbt-tasks-sa/src/{compilation_pipeline,node_run,materialize}.rs`, `crates/dbt-dag/src/schedule.rs`, `crates/dbt-adapter/src/connection.rs` e `crates/dbt-state/src/{hash,materialization}.rs`. Nenhum comando foi executado dentro da referência e nenhum arquivo dela foi alterado.
