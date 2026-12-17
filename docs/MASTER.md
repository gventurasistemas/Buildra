# DataBuildra — Documento mestre

> Atualização P28.30 (14/12/2026): a proposta técnica de release 0.2.0 foi
> aprovada somente para o escopo evidenciado (dbt OSS 2.0.11 + DuckDB e os
> contratos nativos testados). Consulte `docs/RELEASE_AUDIT_P28.md`; não houve
> publicação, push nem alegação de equivalência para PostgreSQL ou SQL Server.
>
> Atualização P28-HF.01 (14/12/2026): a auditoria complementar P28-HF.01–12
> está autorizada para revalidar integração, segurança e compatibilidade. A
> aprovação P28.30 é histórica e limitada; não substitui os portões HF.
>
> Atualização P35 (14/12/2026): após P28-HF.12, foi autorizada exclusivamente
> a execução sequencial de P35 — Recursos avançados. P36–P40 continuam
> suspensos.
>
> Aceite P35 (15/12/2026): build Release sem avisos/erros e regressão
> configurada 333/333 aprovados. P35 foi concluído; P36–P40 permanecem
> suspensos, sem avanço automático. P35 e P36 foram concluídos; P37 é a única
> etapa agora autorizada. P37, P38, P39 e P40 foram concluídos; a auditoria
> registrou NO-GO para publicação pública.
>
> Autorização P41 v2 (15/12/2026): a execução sequencial P41.00–P41.39 foi
> autorizada, substituindo a proposta anterior de 18 etapas. P41 começa por
> reconciliação e baseline; P42+ continuam não autorizadas. Esta autorização
> não altera o NO-GO histórico nem autoriza publicação, push, tags ou produção.

Versão 1.0 do plano | 09/12/2026

## 01 — Visão, princípios e escopo

## Missão
Criar um motor de transformação ELT SQL-first, extensível e independente, escrito em C#/.NET 10. O SQL é executado no banco de destino; o motor gerencia projetos, compila templates, constrói DAGs, planeja, executa, testa, documenta e registra estado. A plataforma web usa o mesmo motor, sem duplicar regras.
## Requisitos de produto
- P0: CLI, SDK, projeto YAML, compilador, DAG, seleção, SQL Server, views/tabelas/ephemeral, testes, execução paralela, artefatos e exemplos.
- P1: incremental, snapshots SCD2, seeds CSV, macros, freshness, packages, estado/defer, retry, docs, lineage, PostgreSQL e DuckDB.
- P2: API, worker, scheduler, Angular, controle de acesso, auditoria, deploy Docker, Azure DevOps e GitHub Actions; compatibilidade progressiva com dbt OSS.
- P3: lineage por coluna, análise semântica, contratos, versionamento, exposições, métricas, adapters adicionais e extensões C# controladas.
## Princípios e limites
100% do código próprio publicado sob Apache-2.0, inclusive interface, scheduler e extensões oficiais; sem recursos essenciais pagos, login cloud obrigatório ou telemetria externa padrão. Serviços de terceiros podem cobrar uso. Não recriar um banco de dados, ferramenta de ingestão universal, BI ou serviço comercial do dbt. Seeds são uma exceção de carga local. Não prometer paridade universal: somente funcionalidades verificadas na matriz de compatibilidade. Priorizar SQL Server; PostgreSQL e DuckDB são alvos oficiais seguintes. Outros bancos entram após contratos e testes próprios.
## Critério de sucesso
Usuário instala CLI, configura conexão por ambiente, constrói modelos dependentes, roda testes, atualiza incremental, consulta histórico e lineage localmente; a mesma execução pode ser disparada por CI ou UI. Sem Python/Rust obrigatórios no runtime do motor (permitidos em ferramentas de comparação isoladas).

## 02 — Nome, licença e propriedade intelectual

## Resultado preliminar — 09/12/2026
Busca pública exata por DataBuildra e consultas indexadas para GitHub/NuGet não apresentaram homônimo evidente; não constituem prova de ausência. Consultas diretas ao GitHub, NuGet e RDAP .com não foram verificáveis; INPI/WIPO não forneceram resultado de busca nominal confirmado. Não foi feita reserva de domínio, pacote, organização ou pedido de marca.
## Gate de publicação
Pesquisar DataBuildra, Data Buildra, DataBuild, Buildra e variantes fonéticas nas bases INPI, WIPO, USPTO e EUIPO/TMview; avaliar classes de Nice 9 e 42 conforme produtos/serviços reais. Conferir titulares, território, status e similaridade. Verificar GitHub, NuGet, .com/.dev/.org e Registro.br em consulta direta; guardar evidências datadas em docs/legal/name-search.md. Se houver conflito relevante, suspender branding e procurar parecer jurídico. Não confundir nome de repositório com direito de marca. [4–7]
## Política de código e marca
Apache-2.0 é proposta para todo código próprio, com concessão de patentes nos termos da licença. Incluir LICENSE integral, NOTICE quando aplicável, THIRD-PARTY-NOTICES, SPDX e SBOM. Verificar licença de cada arquivo/dependência, inclusive fixtures e documentação. O repositório público dbt contém v2 Rust em main e v1 Python em 1.latest; distribuições comerciais podem ter outras condições. [1–3]
DataBuildra não é produto oficial, parceiro ou endossado por dbt Labs. Não usar logotipos, nome dbt no branding ou alegações não comprovadas. Não incorporar código proprietário, contornar restrições ou reproduzir segredos. Se reutilizar trecho Apache, registrar origem/commit, copyright, alterações e avisos pertinentes; preferir reimplementação independente. Open source não elimina risco de marca ou patente; esta é triagem técnica, não parecer jurídico.

## 03 — Método REA + SDD + TDD

## Workspace sugerido
```text
DBT/
  DataBuildra/              # repositório próprio, único publicável
  dbt-main/                 # referência local somente leitura; fora do repositório próprio
```
```bash
git clone https://github.com/dbt-labs/dbt.git dbt-main
```
Consulte `../dbt-main` apenas quando necessário e fixe/registre o commit antes da análise (`git rev-parse HEAD`, quando os metadados Git estiverem disponíveis). Inventarie licença, versão e status da fonte. Não modifique nem copie a referência para o Git público. Se ela estiver indisponível ou sem metadados de commit, registre o bloqueio e continue somente com documentação e comportamentos confirmados.
## Processo por módulo
1. REA: identificar arquivos, símbolos, caminhos de execução, entradas/saídas, falhas e testes; registrar fatos, hipóteses e lacunas em docs/rea/.
2. SDD: definir contrato observável, invariantes, casos extremos, formato de dados e critérios de aceite em docs/specs/.
3. TDD: criar testes de contrato e fixtures sintéticas; implementar em C# idiomático; refatorar e validar.
4. Differential testing: executar a mesma fixture no dbt OSS fixado e DataBuildra em schemas descartáveis separados; comparar resultados normalizados, DAG, erros, SQL quando pertinente e semântica dos artefatos.
5. Atualizar docs/compatibility.md, docs/status.md e ADRs. Não usar porcentagem de paridade sem denominador e suite publicada.
## Trilha de evidência
Cada descoberta REA informa versão/commit, arquivo/símbolo, comportamento, evidência (teste ou execução), confiança, restrições de licença e teste DataBuildra relacionado. REA é metodologia de investigação do código aberto, não dependência runtime nem ferramenta cuja instalação se presume.

## 04 — Arquitetura lógica e dependências

## Fluxo do motor
```text
CLI / SDK                 Web Angular
    |                         |
    |                     API / Worker / Scheduler
    +-----------+-------------+
                v
         Engine / Use cases
                |
   Loader -> Compiler -> DAG -> Planner
                |               |
                +-------> Executor -> Adapters -> Banco
                            |
       Quality / State / Lineage / Artifacts
```
## Limites de módulo
Core: tipos imutáveis, identidade, diagnósticos, contratos e políticas puras. Loader: leitura e validação. Templates/Compiler: AST, contexto e SQL final. Graph: DAG, seleção e ciclos. Planner: plano imutável e materializações. Engine: casos de uso e execução; Quality: regras de teste. State: manifests/cache; Lineage: relações e metadados. Adapters.Abstractions: contratos de infraestrutura; providers implementam dialetos. Host/CLI/API/Worker apenas compõem dependências e traduzem resultados.
## Regras
Core não referencia infraestrutura, CLI ou web; componentes puros não abrem conexões. Engine depende de interfaces, adapters concretos entram via DI. Usar composição, SOLID sem abstração especulativa, nullable, async I/O, CancellationToken, TimeProvider, resultados tipados, logging estruturado. Sem EF; ADO.NET e Dapper quando agregarem valor. Migrations SQL versionadas para metadados, sem procedures obrigatórias em todos os bancos. SQL dinâmico do projeto é código confiável, não entrada pública indiscriminada.
## Stack inicial
.NET 10, System.CommandLine, YamlDotNet, Scriban (dialeto nativo, não presumir Jinja), ScriptDom para T-SQL, Microsoft.Data.SqlClient, Npgsql, DuckDB.NET (validar licenças e binários), SQLite para estado local, xUnit, Testcontainers, OpenTelemetry, ASP.NET Core, Angular estável compatível, PostgreSQL para metadados web. Fixar versões e revisar dependências no bootstrap.

## 05 — Estrutura do repositório e contratos

```text
DataBuildra/
  AGENTS.md  README.md  LICENSE  NOTICE
  CONTRIBUTING.md  SECURITY.md  GOVERNANCE.md
  Directory.Build.props  Directory.Packages.props
  global.json  DataBuildra.slnx  .editorconfig
  src/
    DataBuildra.Core / Loader / Templates / Compiler
    DataBuildra.Graph / Planner / Engine / Quality
    DataBuildra.State / Lineage / Artifacts
    DataBuildra.Adapters.Abstractions
    DataBuildra.Adapters.SqlServer / PostgreSql / DuckDb
    DataBuildra.Sdk / Cli / Api / Worker
    DataBuildra.Web/        # Angular
  tests/                   # Unit, Contract, Integration, E2E, Differential
  benchmarks/  examples/  docker/  .github/workflows/
  docs/rea/  docs/specs/  docs/adr/  docs/legal/
  docs/status.md  docs/compatibility.md
```
## Contratos conceituais
IProjectLoader.LoadAsync -> ProjectDefinition; IModelCompiler.CompileAsync -> CompiledNode; IDependencyGraph -> Graph/Selection; IExecutionPlanner.Plan -> ExecutionPlan; IEngine.RunAsync -> RunResult; IArtifactStore.WriteAsync -> artefatos atômicos; IStateStore -> manifest/versionamento; IAdapterFactory -> provider de sessão. Tipos compartilhados incluem NodeId, RelationName, SourceLocation, Diagnostic, RunContext, NodeResult e AdapterCapabilities.
## Contrato do adapter
Sessão async descartável com Execute, Query, introspecção e transações quando disponíveis; operações QuoteIdentifier, RenderRelation, Create/ReplaceView, Create/SwapTable, Incremental, Seed, Snapshot e locks conforme capacidades. Separar renderização SQL de I/O. Negociar capacidades antes do plano; estratégia não suportada falha explicitamente, nunca simular sucesso. Contratos de extensão com versão semântica; interfaces públicas pequenas e cobertura por suite comum.

## 06 — Projeto do usuário e configuração

```text
sales/
  databuildra.yml  profiles.yml  packages.yml
  models/staging/stg_orders.sql
  models/marts/revenue.sql  models/schema.yml
  tests/  macros/  seeds/  snapshots/  analyses/
  target/                  # ignorado pelo Git
```
```yaml
# databuildra.yml (contrato nativo proposto)
name: sales
config_version: 1
profile: warehouse
models:
  staging: {schema: staging, materialized: view}
  marts: {schema: analytics, materialized: table}
```
```yaml
# profiles.yml
warehouse:
  target: dev
  outputs:
    dev:
      adapter: sqlserver
      server: localhost
      database: Warehouse
      schema: dev
      user: ${DB_USER}
      password: ${DB_PASSWORD}
      threads: 4
      encrypt: true
      trust_cert: false
```
Precedência: defaults < configuração global < projeto < pasta < modelo < CLI para opções permitidas; alvo explícito antes do default. Secrets exclusivamente de env/secret provider, nunca expandidos em logs ou manifests. Validar chaves, duplicatas, tipos, paths, IDs, collation e relações conflitantes; mensagem com arquivo/linha. Rejeitar YAML tags arbitrárias, aliases excessivos e escapes do workspace; limites de tamanho e profundidade. Configuração nativa versionada; importador dbt separado e documentado.
## Modelo de identidade
NodeId estável por projeto/package, tipo e nome (e versão se houver); nome lógico independente de schema/alias físico. Normalizar caminhos, preservar casing conforme adapter, detectar duplicatas antes de executar. Perfis locais ignorados quando contêm dados sensíveis; fornecer profiles.example.yml.

## 07 — Loader, templates e compilador SQL

## Pipeline
Descoberta determinística -> parse de YAML e templates -> resolução de config/ref/source -> expansão de macros -> dependências -> validação e SQL compilado por dialeto. Registrar source spans e diagnósticos. Fase de descoberta não realiza DDL/DML; macros que consultam banco ficam proibidas em parse e compile offline. Não usar regex como parser geral de SQL ou Jinja.
```sql
-- models/staging/stg_orders.sql
SELECT id, customer_id, ordered_at, amount
FROM {{ source('raw', 'orders') }}
```
```sql
-- models/marts/revenue.sql
SELECT customer_id, SUM(amount) AS total
FROM {{ ref('stg_orders') }}
GROUP BY customer_id
```
## Funções e macros
ref(name[, version]), source(source, table), config(...), var(name[, default]), env_var (somente variáveis autorizadas), this, target e is_incremental(). Macros com argumentos, dispatch por adapter, namespaces, controle de escopo, recursão limitada e mensagens determinísticas. A sintaxe acima é uma meta; adaptar Scriban ou construir parser nativo, com testes. Não declarar compatibilidade Jinja ampla: implementar subconjunto documentado via camada de importação; rejeitar construções não suportadas. Referências dinâmicas exigem declaração explícita quando não resolvidas em parse.
## SQL e semântica
ScriptDom para análise T-SQL; parsers específicos em outros dialetos, interfaces de AST e capability flags. Validar SQL conforme materialização; suportar CTEs, quoting, aliases e tipos. Não reescrever SQL arbitrário sem parser. Compilar ephemeral como CTE em consumidores com nomes únicos e ordenação; detectar colisões. Análise semântica completa e lineage por coluna são fases posteriores; não afirmar que parser sintático resolve semântica.

## 08 — DAG, seleção e planejamento

## Grafo e estados
Aresta upstream -> downstream; fontes são nós externos, não executáveis. Testes, seeds, snapshots e modelos possuem tipos e arestas explícitas. Construir índice de pais/filhos; detectar ciclos com caminho legível; ordenação topológica Kahn O(V+E), desempate estável. Validar referências ausentes, ambiguous e duplicatas. O plano contém nodes, edges, estratégia, locks e SQL compilado; nenhuma mutação de banco no planejamento.
## Seleção
Aceitar seleção por nome/FQN, path, tag, tipo, package, upstream (+node), downstream (node+), interseção e exclusão; estado modificado em fase posterior. Definir precedência e semântica de seleção indireta de testes. Se dependência não selecionada existir no destino, permitir somente segundo política explícita; caso contrário, falhar ou incluir conforme flag documentada. Não usar glob não controlado fora do projeto.
## Executor
Fila de nós prontos e workers limitados por threads e adapter; usar Channel ou scheduler assíncrono. Estados Pending, Ready, Running, Success, Failed, Skipped, Cancelled; transições únicas e terminais. Ao falhar, marcar descendentes Skipped (motivo); independentes continuam salvo fail-fast. Testes bloqueantes impedem dependentes conforme build policy. Cancelamento interrompe novos dispatches, cancela I/O quando suportado, faz rollback e registra status. Timeout por comando e por run. Retry apenas erro transitório classificado e operação segura/idempotente; nunca repetir DDL ambíguo automaticamente. Locks por relação e por ambiente, isolamento entre runs, liberação em finally. Testar DAG diamante, ciclos, concorrência, falhas, cancelamento e race conditions.

## 09 — Materializações e consistência

## Contrato por tipo
- view: criar/alterar conforme dialeto; não apagar objeto incompatível sem consentimento; preservar permissões quando possível.
- table: materializar em relação intermediária única, validar, fazer swap/rename transacional quando suportado; manter anterior até commit; recuperação se swap não atômico.
- ephemeral: CTE, sem objeto físico. Não aceitar como destino de seed/snapshot.
- incremental: primeiro run cria tabela, seguintes usam estratégia append, upsert, delete+insert ou merge se suportada; full-refresh explícito.
## Incremental
unique_key simples/composta; política explícita para null e duplicata (falhar por padrão em upsert); watermark configurável, janela de lookback, filtros is_incremental(), tratamento de registros atrasados. Testar repetição, update, insert, no-op, duplicata, timeout e concorrência. Schema change: fail como padrão; append/sync somente se capacidades e autorização. Evitar MERGE SQL Server como único caminho; validar alternativa update+insert com transação e isolamento apropriados. Deleção não é implícita; requer estratégia definida.
## Garantias operacionais
Transações na unidade de materialização; não prometer atomicidade de DAG inteiro. Tabela temporária com nome seguro e run ID; não remover objetos não gerenciados. Se falha após commit e antes de persistir estado, reconciliar catálogo e marcar resultado indeterminado. Hooks pre/post e on-run devem ter política de transação documentada; desabilitar em contextos não confiáveis. --dry-run/compile sem escrita; full-refresh/drop requer flag, controle de ambiente e auditoria. Contratos de tipo, colunas e constraints validados antes da promoção quando suportados.

## 10 — Qualidade, seeds, snapshots e fontes

## Data quality
Testes genéricos not_null, unique, accepted_values, relationships; testes SQL singulares retornam linhas inválidas. YAML permite severity, warn_if/error_if, tags e parâmetros tipados; distinguir erro de execução de violação de dados. Por padrão armazenar contagens, não amostras de PII. Opcional store_failures em schema separado e autorização. Unit tests de modelos com fixtures sintéticas de inputs e resultados esperados; validar tipos, nulos e multiset, não ordem sem ORDER BY.
## Seeds CSV
CSV streaming, encoding UTF-8, quoting/escape, header, delimitador e schema explícito ou inferência limitada; validação de registros, transação/bulk load por adapter; hash do arquivo e estratégia replace segura. Não carregar arquivos externos ao workspace. Repetir seed não duplica dados.
## Snapshots
SCD Type 2 com unique_key, timestamp ou check columns, valid_from/to, chave de versão e relógio UTC; fechar versão anterior e inserir nova atomicamente, tratar deleção somente por política (ignore/invalidate/tombstone). Idempotência, timestamps iguais, dados atrasados, duplicatas e hard deletes em testes. Full-refresh não elimina histórico por padrão.
## Sources e freshness
YAML declara schema/tabela, colunas, loaded_at field, SLA warn/error e timezone. Consulta MAX(timestamp) com clock UTC; política para vazio/null/futuro e fonte inacessível. Exposições e owners relacionam consumidores externos; documentação não é evidência automática de acesso. Fonte externa read-only, nenhum comando de ingestão geral.

## 11 — Estado, artefatos, lineage e compatibilidade

## Artefatos nativos JSON versionados
manifest.json: schema_version, project_id, engine_version, nodes, edges, config/redacted, hashes, adapter, capabilities; run_results.json: run_id, timestamps UTC, status, elapsed, diagnostics, affected_rows quando conhecido; catalog.json: relações/colunas/tipos; freshness.json: status/limites; lineage.json: nodes/edges/confidence. target/compiled e target/run armazenam SQL somente se habilitado, sem secrets; write temp + atomic rename. JSON schemas públicos, exemplos e migração. [8–9]
## Estado e seleção incremental
Hash de SQL, YAML relevante, macro/transitive dependency, adapter/dialeto e versão do compilador; invalidar cache em mudança de contexto e evitar hashear secrets. Comparar manifesto anterior para state:modified; defer para relações verificadas em ambiente autorizado; retry recria seleção de falhas e dependentes sob snapshot de configuração. Manter run IDs e histórico local SQLite; servidor PostgreSQL com migrações SQL e retenção.
## Lineage e documentação
Grafo por tabela a partir de ref/source, edges SQL inferidas explicitamente rotuladas; downstream/upstream e impacto. Coluna: AST, resolução de alias/CTE/joins, schema/catalog, expansão de * e confidence; unknown para SQL dinâmico/ambíguo, nunca inventar edges. Docs estáticas HTML ou UI, descrição, owners, tests, freshness, dependências e SQL com autorização; sanitizar Markdown/HTML.
## Compatibilidade
Matriz por versão/commit dbt OSS v1 e v2, adapter, feature, cenário, status supported/partial/unsupported/not-tested e evidência. Importar dbt_project.yml, profiles, schema YAML e templates apenas para subconjunto; emitir diagnósticos por incompatibilidade. Export dbt artifacts somente com schema/versão testados, não renomear JSON nativo para fingir equivalência.

## 12 — CLI, SDK, packages e recursos avançados

## CLI proposta
```bash
databuildra init sales
databuildra debug --target dev
databuildra parse
databuildra compile --select +revenue
databuildra build --select +revenue --threads 4
databuildra test --select tag:critical
databuildra run --full-refresh
databuildra seed; databuildra snapshot
databuildra freshness; databuildra retry
databuildra docs generate; databuildra docs serve
databuildra deps; databuildra lineage; databuildra serve
```
Comandos também: list, plan, clean (somente paths gerenciados), import, show (limites e permissão), run-operation (macros aprovadas), version. Flags comuns: project-dir, profiles-dir, target, select/exclude, threads, timeout, log-format, fail-fast, vars. stdout para saída máquina, stderr para logs; exit 0 sucesso, 1 falha de execução/qualidade, 2 argumento/config inválidos, 130 cancelamento por SIGINT (documentar Windows). SDK async expõe parse/compile/plan/run e eventos sem chamar CLI subprocess.
## Packages e extensões
Registry local/Git allowlist, versão/commit fixado, lockfile com hash, resolver conflitos/ciclos, não executar scripts de instalação; path traversal e SSRF bloqueados. Adapters extensíveis via SDK versionado e registro explícito. Extensões C# e procedures somente opt-in, com parâmetros tipados e dependências explícitas; código C# arbitrário não é sandbox seguro in-process, executar fora do processo com identidade e limites próprios.
## Escopo avançado
Model versions, contracts, groups/access, exposures, métricas/semantic models com grain e regras de agregação declaradas. Definir SQL gerado e testes para joins, fan-out e filtros; não prometer paridade de camada semântica comercial. MCP opcional e read-only por padrão; nenhuma IA obrigatória.

## 13 — Plataforma web e execução operacional

## API / UI
ASP.NET Core REST /api/v1: projects, connections (sem retornar secrets), models, graph, runs, run events, cancel, schedules, artifacts, tests, freshness, users/roles, audit. POST runs aceita idempotency key e configuração validada; retorna 202/run_id. GET paginado e filtrado. SSE para progresso com reconexão e autorização; OpenAPI e ProblemDetails. Nenhum endpoint executa SQL arbitrário para usuário não autorizado.
Angular: dashboard, projetos, editor/validação, DAG com busca, SQL compilado, histórico de runs e nodes, testes/freshness, conexões, agenda, logs sanitizados e permissões. Acessibilidade WCAG 2.1 AA como meta; navegação teclado, responsividade, estados loading/empty/error e testes E2E.
## Worker e scheduler
Worker .NET com fila persistente PostgreSQL, claim atômico (ex.: SKIP LOCKED), lease, heartbeat, recuperação de órfãos, attempts e idempotency key. Entrega at-least-once; não alegar exactly-once para efeitos no banco. Job referencia revisão imutável e ambiente. Cron com timezone IANA, política DST/misfire, no-overlap padrão, cancelamento e retry seguro. Um run não executa com credencial de outro. Separar API e worker em containers e compartilhar artefatos por volume controlado ou store autorizado.
## Auth e administração
Local single-user CLI sem servidor; web com OIDC (Entra ID/Keycloak como opções), RBAC Admin/Developer/Operator/Viewer, escopo por projeto/ambiente, autorização server-side em todas as rotas e eventos. Audit append-only lógico com ator, ação, alvo, resultado e UTC; retenção configurável. Não oferecer login padrão inseguro; dev-only mock auth explicitamente isolada.

## 14 — Segurança, observabilidade e desempenho

## Threat model e controles
Ativos: credenciais, dados de origem, modelos SQL, artefatos, identidade e CI. Separar projeto confiável de input externo; não tratar templates/macros arbitrários como sandbox. Mínimo privilégio: leitura raw e DDL/DML somente schemas gerenciados; conta web distinta do executor. TLS válido; secrets provider/env, rotação, redaction, não imprimir connection strings. Validação allowlist de identifiers e quoting por adapter; parâmetros para valores. Limites de arquivos/YAML/macros/SQL, timeouts, quota de concorrência, proteção path traversal/symlink, SSRF, XSS, CSRF conforme auth, CORS restrito e rate limiting. RBAC e isolamento projeto/ambiente testados. Sem telemetria externa default; dados sensíveis nunca em métricas.
## Observabilidade
Logs estruturados com run_id, node_id, adapter, duração, status e diagnóstico sanitizado. OpenTelemetry traces/metrics opcionais: queue depth, running nodes, latency, failure rate e freshness; cardinalidade limitada, sem SQL/PII por padrão. /health/live para processo e /health/ready para dependências essenciais; runbook de falhas, backups, restore e reconciliação.
## NFR e benchmark
Metas iniciais (a validar): parse/plan 1.000 nós em até 5 s, memória < 512 MiB para fixture de 10.000 nós simples; registrar CPU, RAM, OS, SDK, dataset e p50/p95 em execução repetível. DAG O(V+E); streaming CSV e catálogos paginados. Medir throughput por adapter, threads 1/4/8, cold/warm cache, custo de compilação separado do banco. Não garantir superioridade ao dbt sem benchmark equivalente. CI detecta regressões de >20% em ambiente controlado; falhas de medição registradas.

## 15 — Testes, aceitação e definição de pronto

## Pirâmide de testes
Unitários: YAML, templates, grafo, seleção, planner, estados e SQL generation; property-based para DAGs aleatórios e identificadores. Contrato: cada adapter passa suite comum (quoting, transações, materializações, introspecção, cancelamento). Integração: bancos reais em Testcontainers (SQL Server requer aceite EULA e host compatível; DuckDB local). E2E: CLI, SDK, API/worker/UI e deploy local. Diferenciais: dbt OSS fixado com adapter/version fixture; sem usar produção.
## Cenário canônico
Projeto sales: raw.orders/raw.customers, seeds sintéticos, stg views, ephemeral CTE, revenue table, teste unique/not_null/relationships, incremental com dados atrasados, snapshot com alteração e exclusão, freshness. Rodar build inicial, repetição, falha de teste, cancelamento, retry, alteração de macro e state:modified. Comparar resultados com tolerância decimal explícita, timezone, nulls, ordenação apenas quando garantida e multiset. Testes de rollback/promoção e limpeza de relações intermediárias.
## Gates por fase
MVP: instalação, init/debug/compile/build e fixtures SQL Server verdes; erro/cancelamento sem destruir tabela anterior. Motor: seeds, snapshots, incremental, macros, packages, estado, três adapters com contrato e matriz. Plataforma: fluxo UI/API, agenda, lease recovery, RBAC e isolamento. Release: docs, exemplos, SBOM, scan, instalação em ambiente limpo, rollback e versão marcada.
## Definition of done
Código real, sem TODO que simule funcionalidade; build/test executados e resultados registrados. Cobertura de ramos críticos (meta inicial >=80% no Core/Graph/Compiler/Planner, sem usar cobertura isoladamente). CI verde, contrato/documentação atualizados, dependências aprovadas, riscos explícitos, nada secreto, evidências em docs/status.md. Teste não executado = não verificado, jamais aprovado. Revisar diff e compatibilidade de APIs antes de commit humano.

## 16 — Distribuição, CI/CD e governança

## Pipeline e release
GitHub Actions: restore locked, build Release, format/analyzers, unit/contract/integration, npm ci/build/test, security scans, SBOM SPDX/CycloneDX, package smoke test e Docker build. Matrix Windows/Linux (macOS quando validado); jobs de banco conforme suporte. Dependências via central package management/lockfile, updates por PR; ações fixadas por SHA, permissões mínimas, OIDC/trusted publishing quando disponível, secrets só em ambiente protegido. Azure DevOps exemplo YAML reutiliza CLI e publica artifacts de run sem secrets; PR valida compile/test em schemas isolados. Produção com aprovação, ambiente e credenciais separados.
## Instalação e containers
Dotnet tool DataBuildra.Cli (comando databuildra), SDK/adapters NuGet, binários self-contained por RID validados e imagens OCI para CLI/API/worker/web. Docker Compose dev com PostgreSQL metadata e bancos de fixture opcionais; containers non-root, healthchecks, volumes, secrets e migrações controladas. Não embutir credenciais nem distribuir banco sob licença incompatível. Publicar tags SemVer, checksums, SBOM e changelog; release candidate antes de v1.0; rollback da versão com schema de metadata compatível/backup.
## Comunidade
README em inglês, documentação pt-BR opcional; CONTRIBUTING, Code of Conduct, SECURITY com reporte privado, GOVERNANCE, issue/PR templates, ADR/RFC, roadmap público. DCO sign-off proposto, revisão humana, duas aprovações para alteração sensível quando houver mantenedores. Nada de open-core: código oficial e recursos essenciais abertos; contribuições sob licença do projeto. Política de suporte e compatibilidade por versão. Não publicar NuGet, criar release, registrar marca ou fazer push sem autorização humana.

## 17 — Roadmap e protocolo para o Codex

## Trilha P41 v2 — controle vigente

`docs/PROMPTS_P41.md` é a especificação operacional vigente da trilha P41. A
tabela canônica, os bloqueios e a etapa ativa ficam em `docs/status.md`.
P41.00–P41.39 devem ser executadas em ordem, uma por vez, com evidências reais;
P42 e posteriores não estão autorizadas. O histórico P01–P40 e P28-HF não é
apagado nem reclassificado por esta autorização.

## Sequência de entregas
P01–05: análise REA, especificação, legal e bootstrap. P06–17: fundação, loader, compilador, grafo, planner, adapter SQL Server, execução e CLI MVP. P18–28: qualidade, incremental, snapshots, packages, estado, docs, PostgreSQL/DuckDB e compatibilidade. P29–36: API, worker, agenda, segurança, Angular, recursos avançados e benchmarks. P37–40: CI/CD, distribuição, docs e auditoria final.
## Operação
Criar repo DataBuildra vazio. Copiar MASTER.md para docs/MASTER.md e AGENTS.md para a raiz. Opcional: clonar referências fora do repo conforme capítulo 03. Usar Codex no diretório DataBuildra, selecionar GPT 5.6 se disponível; prompts são independentes da versão e não pressupõem um modo de raciocínio específico. Executar um prompt por vez e revisar resultado. Em sessão nova, AGENTS.md e docs/status.md dão continuidade; não depender do histórico do chat.
## Contrato de cada rodada
Ler AGENTS.md, MASTER e status; respeitar o escopo da etapa. Investigar quando necessário, criar spec/testes, implementar, executar validação aplicável e registrar arquivos alterados, comandos, resultados, pendências e próximo ID. Se houver falha relevante, corrigir antes de avançar; se ambiente bloquear execução, registrar condição e não marcar concluído. Manter commits pequenos após revisão humana. Não realizar publicação ou acesso a produção.
## Controle de progresso
Criar docs/status.md com tabela P01..P40: pendente/em andamento/bloqueado/validado, evidências, testes, riscos e próxima ação. Cada prompt abaixo tem aceite verificável. As etapas são lotes de trabalho, não garantia de implementação em 40 chamadas; módulos complexos podem exigir subdivisão sem alterar a sequência. Nenhum código do motor foi gerado ou validado neste documento.

## Trilha complementar P28 — compatibilidade e Jinja

O plano complementar preservado em `docs/PROMPTS_P28.md` e `docs/DataBuildra_Prompts_P28_Codex.pdf` detalha P28.00–P28.30. Ele não substitui os 40 prompts originais: mantém o P28 original em andamento até todos os seus portões adicionais serem aceitos e preserva o histórico P01–P27 e P29–P34. A autorização atual permite somente uma etapa P28 ativa por vez, em sequência estrita; P35–P40 ficam suspensos. O escopo obrigatório inclui um motor `DataBuildra.Jinja` nativo e desacoplado de SQL/dbt/adapters, integração posterior separada, testes diferenciais reais contra a referência local e validação física dos adapters. A falta de commit fixável, CLI/runtime de referência, fixtures ou banco descartável autorizado é bloqueio, não motivo para declarar compatibilidade.

P34 já foi aceito e é uma capacidade operacional disponível, não uma etapa a
ser reexecutada pela trilha P28-HF. O comando `databuildra docs --project-dir
<diretório>` gera `target/lineage.json`, incluindo `column_edges` comprovadas e
`column_unknowns` separados. Seu contrato, limites e resultados `Unknown` estão
em `docs/specs/column-lineage.md`; o consumo dessa saída não libera P35–P40 nem
autoriza mudança de escopo em P34.

## 18 — Referências

- [[1] Repositório oficial e branches](https://github.com/dbt-labs/dbt)
- [[2] Licença do repositório](https://github.com/dbt-labs/dbt/blob/main/LICENSE)
- [[3] Política de marcas (15/05/2026) e FAQ de licenças](https://www.getdbt.com/dbt-assets/dbt-trademark-guidelines)
- [FAQ de licenças](https://www.getdbt.com/licenses-faq)
- [[4] INPI – busca de marcas](https://servicos.busca.inpi.gov.br/marcas/)
- [[5] WIPO – Global Brand Database](https://www.wipo.int/en/web/global-brand-database/index)
- [[6] ICANN – domínio](https://lookup.icann.org/)
- [[7] Processo de pesquisa de nomes (Apache Software Foundation)](https://www.apache.org/foundation/marks/naming.html)
- [GitHub – consulta direta (não verificável nesta pesquisa)](https://github.com/search?q=DataBuildra&type=repositories)
- [NuGet – consulta direta (não verificável nesta pesquisa)](https://www.nuget.org/packages?q=DataBuildra)
- [Registro.br](https://registro.br/)
- [USPTO](https://www.uspto.gov/trademarks/search)
- [TMview – orientação INPI](https://www.gov.br/inpi/pt-br/projetos-estrategicos/inpi-negocios/tmview/tmview-ferramenta-online-de-busca-de-marcas)
- [[8] Artefatos dbt](https://docs.getdbt.com/reference/artifacts/dbt-artifacts)
- [[9] Manifest e resultados](https://docs.getdbt.com/reference/artifacts/manifest-json)
- [Comando build](https://docs.getdbt.com/reference/commands/build)
- [Modelos incrementais](https://docs.getdbt.com/docs/build/incremental-models)

# DataBuildra — 40 prompts para Codex GPT 5.6

Copie `AGENTS.md` para a raiz e `MASTER.md` para `docs/MASTER.md`. Execute apenas um prompt por vez. Leia e siga as regras permanentes; valide o aceite antes de seguir.

## Fase A — Investigação e fundação

### P01 — Inventário REA

```text
P01. Inventarie as referências dbt v1/v2, commits, licenças, módulos e testes; grave evidências em docs/rea/ sem modificar originais. Siga AGENTS.md e registre o aceite.
```

Aceite: Inventário rastreável e lacunas registradas.

### P02 — Arquitetura REA

```text
P02. Mapeie fluxos parse/compile/run/build, DAG, adapters, materializações e estado; registre símbolos, invariantes e casos extremos. Siga AGENTS.md e registre o aceite.
```

Aceite: Diagramas e fluxos com evidência.

### P03 — Especificações

```text
P03. Crie specs e ADRs dos módulos do MASTER; defina contratos, requisitos, fixtures e matriz de compatibilidade inicial. Siga AGENTS.md e registre o aceite.
```

Aceite: Contratos e critérios de aceite versionados.

### P04 — Legal e governança

```text
P04. Crie LICENSE Apache-2.0, NOTICE aplicável, políticas de contribuição/segurança, inventário de licenças e gate de marca. Siga AGENTS.md e registre o aceite.
```

Aceite: Sem licenças inventadas ou branding liberado.

### P05 — Bootstrap .NET

```text
P05. Crie solução .NET 10, projetos iniciais, gerenciamento central de pacotes, analyzers, xUnit e CI básico; compile e teste. Siga AGENTS.md e registre o aceite.
```

Aceite: Build e testes iniciais reais.

## Fase B — Núcleo e compilação

### P06 — Core e SDK

```text
P06. Implemente tipos imutáveis, IDs, diagnostics, contratos Core/SDK, CancellationToken e testes de invariantes. Siga AGENTS.md e registre o aceite.
```

Aceite: Contratos compilam e testes passam.

### P07 — Loader e perfis

```text
P07. Implemente descoberta, YAML validado, precedência, profiles, secrets e proteção de paths; teste entradas inválidas. Siga AGENTS.md e registre o aceite.
```

Aceite: Projeto válido carrega; segredo não vaza.

### P08 — Templates nativos

```text
P08. Implemente parser e contexto de templates, ref/source/config/var/this/target; erros com localização e limites. Siga AGENTS.md e registre o aceite.
```

Aceite: Fixtures resolvem referências e rejeitam inválidos.

### P09 — Macros e SQL compiler

```text
P09. Implemente macros, dispatch, expansão, dependências e SQL compilado determinístico; mantenha compile offline. Siga AGENTS.md e registre o aceite.
```

Aceite: Golden tests e zero escrita no banco.

### P10 — DAG e ciclos

```text
P10. Implemente grafo tipado, ordenação topológica estável, detecção de ciclos, índices de pais/filhos e testes aleatórios. Siga AGENTS.md e registre o aceite.
```

Aceite: DAG diamante e ciclos validados.

## Fase C — Planejamento e MVP

### P11 — Seleção e plano

```text
P11. Implemente select/exclude, tags, paths, upstream/downstream, seleção de testes e plano imutável com capability checks. Siga AGENTS.md e registre o aceite.
```

Aceite: Seleções reproduzíveis e plano sem DDL.

### P12 — Adapter SDK

```text
P12. Implemente contratos de sessão, dialect, quoting, catálogo, transação, capabilities e suite comum de adapters. Siga AGENTS.md e registre o aceite.
```

Aceite: Fake adapter e testes de contrato reais.

### P13 — SQL Server

```text
P13. Implemente adapter SqlClient, conexão TLS, introspecção, quoting, comandos e transações; execute integração SQL Server. Siga AGENTS.md e registre o aceite.
```

Aceite: Suite de contrato com banco real ou bloqueio registrado.

### P14 — Materializações básicas

```text
P14. Implemente view/table/ephemeral, staging/swap seguro, CTEs, locks e rollback; teste falhas e preservação. Siga AGENTS.md e registre o aceite.
```

Aceite: Sem perda da tabela anterior em falha testada.

### P15 — Executor e DAG runtime

```text
P15. Implemente execução paralela limitada, estados, dependências bloqueadas, fail-fast, timeout, cancelamento e retry seguro. Siga AGENTS.md e registre o aceite.
```

Aceite: Testes de concorrência e cancelamento.

## Fase D — CLI e recursos de dados

### P16 — Artefatos e logs

```text
P16. Implemente manifest, run_results, SQL compilado, logs redigidos e schemas JSON versionados com escrita atômica. Siga AGENTS.md e registre o aceite.
```

Aceite: Schemas e fixtures de artefatos validados.

### P17 — CLI MVP

```text
P17. Implemente init/debug/parse/compile/plan/run/build/list/version, flags e exit codes; valide projeto sales de ponta a ponta. Siga AGENTS.md e registre o aceite.
```

Aceite: CLI instalada/testada com fluxo SQL Server.

### P18 — Data quality

```text
P18. Implemente testes genéricos e singulares, severidade, store_failures opt-in, unit fixtures e build com gates. Siga AGENTS.md e registre o aceite.
```

Aceite: Violações e falhas de execução distintas.

### P19 — Incremental

```text
P19. Implemente append/upsert/delete+insert, unique_key, is_incremental, schema changes e full-refresh seguro. Siga AGENTS.md e registre o aceite.
```

Aceite: Idempotência, late data e falhas testadas.

### P20 — Seeds CSV

```text
P20. Implemente CSV streaming, tipos, hash, transação e substituição segura; adicione comando seed e fixtures. Siga AGENTS.md e registre o aceite.
```

Aceite: Repetição não duplica registros.

## Fase E — Motor completo e estado

### P21 — Snapshots SCD2

```text
P21. Implemente snapshots timestamp/check, intervalos UTC, políticas de deleção e idempotência; teste histórico e rollback. Siga AGENTS.md e registre o aceite.
```

Aceite: Histórico consistente nos cenários definidos.

### P22 — Sources e freshness

```text
P22. Implemente metadados de fontes, SLA, freshness, catálogos, hooks controlados e diagnósticos. Siga AGENTS.md e registre o aceite.
```

Aceite: Fixtures de SLA, nulos e erros.

### P23 — Packages e extensões

```text
P23. Implemente deps com lockfile/hash, allowlist, namespaces e SDK de plugins; teste conflitos e path traversal. Siga AGENTS.md e registre o aceite.
```

Aceite: Resolução reproduzível e segura.

### P24 — Estado e recuperação

```text
P24. Implemente SQLite, hashes transitivos, cache, state:modified, defer, retry, reconciliação e limpeza segura. Siga AGENTS.md e registre o aceite.
```

Aceite: Cache invalida corretamente e retry rastreável.

### P25 — Docs e lineage

```text
P25. Implemente lineage por tabela, impacto, docs estáticas, catalog/freshness/lineage JSON e CLI docs/lineage. Siga AGENTS.md e registre o aceite.
```

Aceite: Grafo correto e HTML sanitizado.

## Fase F — Adapters, compatibilidade e API

### P26 — PostgreSQL

```text
P26. Implemente adapter Npgsql com estratégias próprias; execute suite comum e fixtures de materializações, seeds e snapshots. Siga AGENTS.md e registre o aceite.
```

Aceite: Contrato por banco com evidência.

### P27 — DuckDB

```text
P27. Implemente adapter DuckDB, limites de concorrência e dialeto; execute suite comum e fixtures locais. Siga AGENTS.md e registre o aceite.
```

Aceite: Contrato por banco e restrições documentadas.

### P28 — Compatibilidade dbt

```text
P28. Implemente importador e subconjunto Jinja; crie harness diferencial v1/v2, execute fixtures e atualize matriz por versão. Siga AGENTS.md e registre o aceite.
```

Aceite: Resultados comparados, lacunas explícitas.

### P29 — API e metadados

```text
P29. Implemente API v1/OpenAPI, persistência PostgreSQL via migrations SQL/Dapper, CRUD validado, runs e SSE. Siga AGENTS.md e registre o aceite.
```

Aceite: Testes HTTP, migrations e redaction.

### P30 — Worker persistente

```text
P30. Implemente fila, claim, lease, heartbeat, recuperação, idempotência e cancelamento usando o mesmo Engine. Siga AGENTS.md e registre o aceite.
```

Aceite: Testes de crash, disputa e recuperação.

## Fase G — Plataforma e capacidades avançadas

### P31 — Scheduler

```text
P31. Implemente cron/timezone, DST/misfire, no-overlap, histórico, políticas de retry e testes com TimeProvider. Siga AGENTS.md e registre o aceite.
```

Aceite: Agenda previsível e testes de relógio.

### P32 — Segurança e RBAC

```text
P32. Implemente OIDC, autorização por projeto/ambiente, auditoria, secrets provider e controles web; faça threat model e testes negativos. Siga AGENTS.md e registre o aceite.
```

Aceite: Acesso indevido bloqueado e auditado.

### P33 — Angular

```text
P33. Implemente UI de projetos, conexão, DAG, runs, testes, freshness, agenda e acesso; conecte à API e valide E2E. Siga AGENTS.md e registre o aceite.
```

Aceite: Fluxo real sem mocks em E2E integrado.

### P34 — Lineage por coluna

```text
P34. Implemente AST/dialetos e resolução de colunas, aliases, CTEs e estrela; registre confiança e unknown. Siga AGENTS.md e registre o aceite.
```

Aceite: Casos ambíguos não inventam relações.

### P35 — Recursos avançados

```text
P35. Implemente contratos, versões, access/groups, exposures, métricas básicas e extensões C#/procedures isoladas; documente limites. Siga AGENTS.md e registre o aceite.
```

Aceite: Contratos e testes por recurso; isolamento validado.

## Fase H — Qualidade e publicação

### P36 — Observabilidade e performance

```text
P36. Implemente OTel opt-in, healthchecks, benchmarks reproduzíveis, quotas e testes de carga; registre baseline. Siga AGENTS.md e registre o aceite.
```

Aceite: Métricas reais e ambiente descrito.

### P37 — Docker e pipelines

```text
P37. Crie Dockerfiles/Compose non-root, CI Windows/Linux, scans, SBOM e exemplo Azure DevOps com ambientes isolados. Siga AGENTS.md e registre o aceite.
```

Aceite: Builds e smoke tests verificados.

### P38 — Distribuição

```text
P38. Prepare dotnet tool, SDK/adapters NuGet, binários/OCI, SemVer, changelog, checksums e release dry-run; não publique. Siga AGENTS.md e registre o aceite.
```

Aceite: Instalação em ambiente limpo ou bloqueio explícito.

### P39 — Documentação final

```text
P39. Complete README inglês, quickstart, exemplos, referência CLI/API/config, guias de adapters, operações, migração e compatibilidade. Siga AGENTS.md e registre o aceite.
```

Aceite: Comandos documentados correspondem ao código.

### P40 — Auditoria de release

```text
P40. Audite requisitos P0–P3, licenças, marca, segurança, testes, instalação e matriz; corrija lacunas críticas e gere relatório go/no-go. Siga AGENTS.md e registre o aceite.
```

Aceite: Sem alegar conclusão sem evidência; publicação exige aprovação.

