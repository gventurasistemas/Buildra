# Contratos: Engine, Adapters, Materializações e Qualidade

Versão: 0.1.0-draft. Estado: especificado; implementação por P12–P22, P26 e P27.

## Adapter

`IAdapterFactory` cria uma sessão async descartável por contexto autorizado. `IAdapterSession` expõe execução parametrizada, consulta, introspecção, transação e cancelamento quando o provider suporta. Rendering de SQL é separado de I/O.

`AdapterCapabilities` declara, no mínimo, quoting, view replace, table promotion/swap, incremental strategies, seed, snapshot, locks, transação e cancelamento. O planner consulta capabilities antes de criar execução. Identificadores passam por `QuoteIdentifier`; valores nunca são interpolados.

Suite de contrato por adapter: quoting, renderização de relação, rollback/commit, introspecção, cancelamento, view/table, erros de capability e limpeza de fixture. SQL Server é o primeiro provider; PostgreSQL e DuckDB só entram após a suite comum.

## Engine

`IEngine.RunAsync(executionPlan, runContext, cancellationToken)` retorna `RunResult`. Estados permitidos: `Pending`, `Ready`, `Running`, `Success`, `Failed`, `Skipped`, `Cancelled`; transições são únicas e terminais.

- workers limitados por threads e capacidade de adapter;
- falha marca descendentes como `Skipped` com motivo; independentes continuam salvo `fail-fast`;
- cancelamento para novos dispatches, propaga token ao I/O, tenta rollback suportado e registra resultado;
- retry exige erro classificado transitório e operação idempotente; DDL ambíguo não é repetido;
- locks por relação/ambiente são liberados em `finally`.

O executor starter é sequencial; isso não satisfaz este contrato completo até P15.

## Materializações

| Tipo | Contrato nativo |
|---|---|
| view | Criar/alterar por dialeto sem apagar relação incompatível sem consentimento. |
| table | Criar relação temporária única, validar e promover/swap quando possível; preservar a anterior até commit. |
| ephemeral | CTE sem objeto físico; não aceita seed/snapshot como destino. |
| incremental | Primeiro run cria tabela; runs seguintes usam estratégia capability-aware; full refresh é explícito. |
| seed | Streaming CSV, schema validado, hash, substituição idempotente e transação/bulk load quando disponível. |
| snapshot | SCD2 UTC com política explícita de deleção, chave única e idempotência. |

Unidade de atomicidade é uma materialização; não prometer transação de DAG. Falha entre commit e persistência de estado é `indeterminate` até reconciliação. Hooks somente em projeto confiável, com política de transação documentada.

## Qualidade e fontes

Testes genéricos: `not_null`, `unique`, `accepted_values`, `relationships`. Testes singulares retornam linhas inválidas. Violação de dados e erro de execução são resultados distintos. Por padrão armazenar contagem, não PII; `store_failures` é opt-in autorizado.

### Evidência P18

`DataTest` declara severidade, valores aceitos, relação, SQL singular e pedido de persistência. O executor retorna `QualityOutcome`: `Violation` para dados inválidos, `ExecutionError` para erro ao consultar/persistir, `Warning` para violações de severidade warn e `Passed` para validação sem falhas. O resultado é incluído no artefato `run_results` por nó. Valores de `accepted_values` são parâmetros SQL; identificadores passam por quoting. `store_failures` só persiste a contagem em `[databuildra_quality].[failure_counts]`, requer o flag CLI e `allow_store_failures: true` no profile, e pressupõe schema/tabela provisionados e autorizados. Nenhuma linha inválida é persistida.

Sources são read-only e declaram relação, colunas, `loaded_at`, SLA e timezone. Freshness define comportamento para origem vazia, nula, futura ou inacessível. Nenhuma funcionalidade de ingestão geral é parte deste contrato.

## Aceite de implementação

P12–P15 exigem fake adapter + suite comum, concorrência, falha/cancelamento e preservação de tabela. P18–P22 exigem fixtures de violação/erro, CSV, SCD2 e SLA. Toda integração usa schemas descartáveis e nunca produção.

## Evidência P12 — 09/12/2026

`DataBuildra.Adapters.Abstractions` define o contrato público v1: `IDataBuildraAdapter`, `IAdapterDialect`, `IAdapterSession` e `IAdapterTransaction`. Ele separa rendering de I/O, expõe sessão async descartável, execução/consulta parametrizadas, catálogo por relação, transação com commit/rollback, capabilities e cancelamento. `AdapterRelation`, colunas, catálogo, comandos, parâmetros, resultados e linhas são imutáveis. Nomes de identificador são validados antes de quoting; parâmetros carregam valores separadamente do texto SQL.

`AdapterContractSuite` é uma suite comum reutilizável que exercita dialect, relação, execução parametrizada, query, catálogo, commit, rollback, descarte e cancelamento. Ela foi executada contra `FakeAdapter` em memória; portanto há evidência real de comportamento do contrato, mas não de I/O de banco. O adapter SQL Server starter legado foi preservado sem migração para o v1, pois TLS, sessão SqlClient, introspecção real e suite contra banco descartável são escopo do P13.

## Evidência P13 — 09/12/2026

`SqlServerAdapter` agora implementa o contrato v1 além da interface legacy necessária ao executor starter. Ele rejeita connection strings sem `Encrypt=True` (ou equivalente obrigatório/strict) e rejeita `TrustServerCertificate=True` salvo o opt-in local descrito abaixo. `SqlServerDialect` valida e renderiza identificadores com colchetes. A sessão SqlClient implementa comandos parametrizados, query com linhas imutáveis, introspecção em `INFORMATION_SCHEMA.TABLES`/`COLUMNS`, transação única por sessão e rollback automático ao descartar uma transação não concluída. As capabilities declaradas são somente transação, cancelamento e replace view; promotion, incremental, seed, snapshot e locks permanecem indisponíveis.

O build e os testes unitários de TLS, dialeto e capabilities passaram. A integração contra SQL Server não foi executada: o host possui serviço local ativo, mas não havia `DATABUILDRA_TEST_SQLSERVER_CONNECTION`, schema descartável ou autorização explícita para conexão/DDL; não foram tentadas credenciais implícitas nem modificada a instância. Portanto o bloqueio de infraestrutura satisfaz o aceite alternativo, mas não é evidência de I/O, TLS negociado ou introspecção contra banco real.

Atualização de 10/12/2026: a opção usa o nome `trust_cert`, como no adapter dbt-sqlserver. Ela é aceita somente com `local_development: true` e host `localhost`, ponto (`.`), `(local)` ou nome da máquina atual. O padrão continua `false`, e o valor da connection string não pode contornar esse guardrail. Um `debug` de somente leitura com autenticação integrada em `localhost\SQLEXPRESS02`, `Encrypt=True` e o opt-in explícito retornou `Connection OK`; não houve DDL, DML, catálogo ou suite de contrato real, portanto o bloqueio de schema descartável permanece.

## Evidência P14 — 09/12/2026

`Materialization.Ephemeral` é compilada como CTE: dependências ephemeral são injetadas em ordem, com nomes validados, sem referência à relação física. Modelos ephemeral não geram DDL e o executor legacy os considera concluídos sem chamar o adapter. Ciclos ephemeral falham antes da renderização.

Para tabelas SQL Server, `SqlServerMaterialization` gera um staging único por run ID, adquire `sp_getapplock` transacional, cria staging antes de renomear o alvo, renomeia o alvo anterior para backup somente depois disso e remove o backup após a promoção. O bloco `CATCH` faz rollback e tenta limpar apenas staging gerenciado. O script nunca emite `DROP TABLE` para o alvo original; isso preserva a tabela anterior se a criação/promoção falhar dentro da transação. Testes unitários verificam CTE, ciclo, sequência staging/rename, lock, rollback e ausência de drop do alvo. Ainda não há execução desse script em SQL Server real devido ao bloqueio P13.

## Evidência P15 — 10/12/2026

`ExecutionEngine` aceita `ExecutionOptions` imutável, preservando a API starter anterior como wrapper sequencial. O scheduler mantém nós pendentes/ativos/terminais, despacha somente dependências bem-sucedidas e limita workers por `MaxParallelism`. Falha, timeout ou skip de upstream bloqueiam descendentes; independentes seguem, exceto com `FailFast`, que impede novo dispatch e marca pendentes como skipped. Cancelamento externo é propagado ao adapter e interrompe o agendamento; timeout por nó é um erro terminal local.

`NodeStatus` agora distingue Pending, Ready, Running, Success, Failed, Skipped e Cancelled. Retry é deliberadamente limitado a `CountFailuresAsync` (consulta de qualidade) quando o adapter implementa `ITransientErrorClassifier`; materialização/DDL nunca recebe retry automático. Testes com adapter em memória cobrem limite de concorrência, falha/bloqueio, independência, fail-fast, timeout, retry transitório e cancelamento pré-dispatch. Não há timeout global de run, retry de DDL, métricas/eventos ou executor distribuído.

## Evidência P21 — 10/12/2026

`SnapshotEngine` implementa SCD2 como uma transformação pura de histórico: exige relógio e timestamps de origem em UTC, encerra a versão ativa e cria a seguinte com `valid_from_utc`/`valid_to_utc`, com chave de versão SHA-256 determinística. A estratégia `check` compara checksum; a estratégia `timestamp` preserva a versão atual quando chega dado atrasado. Timestamps iguais que alteram o checksum formam uma substituição de duração zero, comportamento explícito e testado. Mais de uma versão ativa para a mesma chave é rejeitada antes de alterar o histórico. Hard delete é configurável como `ignore`, `invalidate` ou `tombstone`; nenhum refresh remove histórico por padrão.

`SqlServerSnapshot` renderiza o fechamento e a inserção dentro de transação com `XACT_ABORT`, `TRY/CATCH` e rollback. `SqlServerAdapter.ApplySnapshotAsync` abre a conexão e executa o plano. O loader aceita a seção YAML `snapshots`, com estratégia, chave, coluna de atualização/check e política de deleção. Sete testes unitários cobrem check, timestamp, idempotência, timestamp igual, dado atrasado, duplicidade de versão ativa, as três políticas de deleção e o contrato de rollback renderizado. Ainda não há comando CLI de snapshot nem execução do plano em SQL Server real; portanto o rollback físico e a compatibilidade com dbt não foram verificados.

## Evidência P22 — 10/12/2026

Uma fonte mantém nome lógico, relação, catálogo declarativo de colunas, owner e política opcional de freshness. A política requer `loaded_at`, limiares `warn_after_minutes`/`error_after_minutes` e timezone `UTC`; `error_after` não pode preceder `warn_after`. `FreshnessEvaluator` é puro e avalia o maior timestamp contra um clock UTC: valor nulo e timestamp futuro são `Error`, um valor dentro do SLA é `Fresh`, entre os limiares é `Warn` e falha de acesso é `Unavailable`, sempre com diagnóstico sem SQL ou segredo.

No SQL Server, `GetFreshnessAsync` consulta apenas `MAX(loaded_at)` com relação e coluna validadas/quoted; `datetime` sem offset é interpretado como UTC, conforme a política de fonte. O adapter não executa hooks de fonte: YAML com `hooks` é rejeitado no loader, mantendo fontes externas somente leitura. O catálogo de banco continua exposto pelo contrato de introspecção do adapter; o catálogo declarado não é tratado como prova de acesso. Oito testes cobrem SLA, nulo, futuro, timezone inválido, fonte indisponível, YAML de metadados, quoting SQL e rejeição de hook. Não há CLI `freshness`, artefato `freshness.json` nem integração SQL Server real nesta etapa.
