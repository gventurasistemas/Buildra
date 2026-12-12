# P28.01 — Auditoria técnica de compatibilidade

Data da auditoria: 12/12/2026. Escopo: inspeção estática de DataBuildra e de `../dbt-main`, exclusivamente leitura. Esta auditoria não prova execução de dbt nem compatibilidade.

## Referência e evidência REA

| Item | Evidência observada | Limite |
|---|---|---|
| Referência | `../dbt-main/Cargo.toml` declara workspace Rust, versão `2.0.11`; `LICENSE` é Apache-2.0. | Não há `.git`, commit fixável, binário ou CLI dbt executável local. |
| Jinja | `crates/dbt-jinja/minijinja/src` contém ambiente, compilador, VM, valores, filtros, macros e loader; existem crates `dbt-jinja-ctx`, `dbt-jinja-vars` e `dbt-jinja-utils`. | A análise detalhada é P28.03; nenhum código foi reutilizado. |
| Compilação e grafo | A referência contém `dbt-compilation`, `dbt-loader`, `dbt-dag`, `dbt-defer`, `dbt-state`, `dbt-freshness` e núcleos de adapter. | A cópia não permite executar os comportamentos nem comparar artefatos. |

As descobertas são evidência arquitetural estática, não observação de runtime. A ausência de commit/runtime é bloqueio para aceites diferenciais posteriores.

## Inventário de lacunas

| Severidade | Área | Evidência DataBuildra | Impacto | Solução/etapa | Aceite verificável |
|---|---|---|---|---|---|
| Crítica | Referência diferencial | Não há CLI/runtime dbt nem commit; `docs/compatibility.md` marca todos os cenários dbt `not-tested`. | Não é possível declarar equivalência. | P28.02, P28.15, P28.29 | Runner executa referência identificada por hash/versão e não simula resultados. |
| Crítica | Jinja | `NativeTemplateRenderer` em `src/DataBuildra.Compiler/ModelCompiler.cs` resolve chamadas literais, não lexer/parser/AST/VM Jinja; `is_incremental()` retorna `0`. | Macros, controle de fluxo, imports e semântica dbt não são compatíveis. | P28.03–P28.21 | Motor C# independente, testes de contrato e integração gradual aprovada. |
| Alta | Configuração/importação | `ProjectLoader` suporta YAML nativo limitado; não há leitura de `dbt_project.yml`, `schema.yml` ou profiles dbt. | Projetos dbt não podem ser importados com diagnóstico completo. | P28.17–P28.18 | Precedência central e fixtures imutáveis importadas. |
| Alta | Adapters/CLI | `DataBuildra.Cli/Program.cs` instancia `SqlServerAdapter` diretamente para seed/debug/run; PostgreSQL e DuckDB possuem projetos, mas não são selecionáveis por profile/CLI. | A promessa multi-adapter não é operacional ponta a ponta. | P28.22–P28.23 | Registry/DI e testes físicos descartáveis por adapter. |
| Alta | Materializações | SQL Server possui scripts/testes; PostgreSQL/DuckDB têm planos e sem I/O físico comprovado. | Incremental, promoção e rollback não têm paridade física. | P28.23–P28.24 | Estratégias testadas com dados/tipos em bancos descartáveis. |
| Alta | DAG/seleção | `NativeExecutionPlanner` é mais amplo que `CliSelection`, que só resolve nome e `+`; relação externa materializada e semântica dbt de união/interseção não estão integradas. | Seleção parcial pode ser incorreta no fluxo real. | P28.25 | Grafo/runtime/seletores determinísticos e seleção parcial válida. |
| Alta | Dados | Seeds são SQL Server na CLI; snapshots/freshness são principalmente contratos/geração. | Sem execução completa por adapter e sem semântica dbt validada. | P28.26–P28.27 | Tipos, histórico, SLA, hooks e build físico validado. |
| Média | Artefatos/state/defer | Artefatos nativos v1 e `SqliteStateStore` existem; não há schemas dbt importados/exportados, `state:modified` CLI ou defer operacional. | Sem interoperabilidade real de artefatos ou state. | P28.28 | Round-trip apenas de versões suportadas, rejeição de incompatíveis. |
| Média | Segurança Jinja | O renderer nativo tem allowlist de ambiente, mas não há sandbox/limites de VM, loader seguro ou fuzzing Jinja. | Templates complexos não têm proteção de recurso exigida. | P28.14 | Limites, cancelamento, negativos e fuzzing aprovados. |
| Média | Qualidade diferencial | Há 149 testes nativos após HF01, mas nenhum harness com comparadores de SQL/schema/linhas/erros. | Regressões de compatibilidade não são detectáveis. | P28.02, P28.29 | Comparadores com divergência proposital e relatório por cenário. |

## Matriz de capacidades por adapter

| Adapter | Estado atual observado | Escopo P28 obrigatório | Risco/bloqueio |
|---|---|---|---|
| SQL Server | Sessões ADO.NET, quoting, transação e planos; CLI instanciada diretamente; integração física limitada. | Registry/DI, materializações/incremental, hooks, seeds, snapshots, testes e rollback físico. | Falta schema descartável autorizado para a matriz completa. |
| PostgreSQL | Dialeto/sessão/projetos Npgsql e planos unitários. | Conexão/CLI/engine/catálogo/cancelamento/materializações reais. | Sem banco descartável e sem seleção por profile. |
| DuckDB | Dialeto e planos unitários; limite declarado de escritor único. | Sessão local, CLI/engine, transação/catálogo/cancelamento/materializações reais. | Sem I/O físico comprovado e sem seleção por profile. |

## Decisões

1. O motor Jinja deve permanecer um projeto C# genérico, sem SQL, dbt ou adapter; a camada dbt será separada em P28.16.
2. Nenhum status de compatibilidade muda para `supported` até execução real, normalizada e reproduzível contra uma referência identificada.
3. A falta do runtime da referência bloqueia P28.02 por seu próprio aceite. P28.03 só pode fazer engenharia reversa estática com a cópia e hashes disponíveis.
