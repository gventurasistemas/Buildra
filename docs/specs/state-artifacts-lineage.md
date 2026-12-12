# Contratos: State, Artefatos, Lineage e Compatibilidade

Versão: 0.2.0. Estado: implementação parcial por P16, P24–P25 e P34; compatibilidade P28 permanece em andamento.

## Artefatos nativos

`IArtifactStore.WriteAsync(run, artifacts, cancellationToken)` grava em arquivo temporário e promove atomicamente. Artefatos JSON públicos e versionados: `manifest`, `run_results`, `catalog`, `freshness` e `lineage`.

- todo artefato possui `schema_version`, engine version, timestamps UTC e configuração redigida;
- SQL compilado é opt-in e nunca contém secret;
- erro de escrita não pode deixar JSON parcial apresentado como corrente;
- schemas JSON e exemplos são versionados junto da implementação;
- JSON nativo não recebe nome de artefato dbt para alegar compatibilidade.

## Estado e lineage

`IStateStore` preserva manifests, hashes, run IDs e histórico local. Hashes consideram SQL, YAML relevante, macros/dependências transitivas, dialeto e versão do compilador; nunca o valor de secret. `state:modified`, defer e retry trabalham contra snapshot de configuração e relações autorizadas.

## Evidência P24 — 10/12/2026

`DataBuildra.State` fornece `SqliteStateStore`, com schema SQLite local mínimo e upsert de snapshots serializados, sem secrets. `StatePlanner` calcula fingerprint SHA-256 de SQL, adapter, versão do compilador e fingerprints dos pais; portanto uma alteração upstream invalida descendentes. A seleção `Modified` compara snapshot anterior e o retry seleciona nós falhos e descendentes, em ordem estável. Fixtures validam persistência/substituição SQLite, invalidação transitiva e retry rastreável. Defer autorizado, reconciliação com catálogo e limpeza de relações gerenciadas ainda não foram implementados.

## Evidência P25 — 10/12/2026

`ArtifactBuilder` gera `lineage.json` com nós e arestas explícitas de dependência, `catalog.json` a partir do catálogo declarativo de fontes, `freshness.json` com políticas declaradas e `docs/index.html` estático. O HTML passa todos os nomes e relações por `HtmlEncode`; a fixture comprova que markup no nome do projeto não é emitido como tag. `databuildra docs --project-dir` grava esses quatro artefatos sob `target/`; `lineage` existente continua emitindo Mermaid no stdout. Catálogo físico, resultado de freshness em banco e lineage por coluna são etapas posteriores.

Lineage de tabela nasce de `ref`/`source`. Inferência SQL recebe rótulo de confiança; SQL dinâmico/ambíguo resulta `unknown`, não aresta inventada. Lineage por coluna exige AST, aliases, CTEs, joins e catálogo, sendo posterior a P25.

## Evidência P34 — 11/12/2026

`DataBuildra.Lineage` implementa lexer, AST e resolução offline para o subconjunto comum documentado de SQL Server, PostgreSQL e DuckDB. A análise resolve aliases, CTEs não recursivas, referências qualificadas/não qualificadas, joins e estrela com catálogo. Cópias diretas recebem confiança `Exact`, expressões totalmente resolvidas recebem `Derived` e qualquer ambiguidade/ausência de catálogo/sintaxe não suportada recebe `Unknown` sem origem.

`lineage.json` v1 mantém nós/arestas de tabela e acrescenta `column_edges` e `column_unknowns`, validados por `schemas/lineage.schema.json`. O smoke `sales` produziu seis arestas de coluna e um unknown para `COUNT(*)`; nenhuma aresta foi criada para esse caso. O contrato completo, limites e construções fora de escopo estão em [column-lineage.md](column-lineage.md).

## Compatibilidade

Compatibilidade é avaliada por cenário, adapter e referência fixada, em estados `supported`, `partial`, `unsupported` ou `not-tested`. A matriz vive em `docs/compatibility.md` e não permite porcentagem sem suite publicada.

Importadores de `dbt_project.yml`, profiles/schema YAML e templates, se implementados, são adaptadores de entrada com diagnósticos. Exportação de artefato dbt só é permitida após schema/versão/cenário testados. P28 requer teste diferencial em schemas descartáveis e referência com commit verificável.

## Aceite de implementação

P16 valida schemas, atomicidade e redaction. P24 valida invalidação/retry/reconciliação. P25 valida grafo/HTML sanitizado. P34 valida aliases/CTEs/estrela e garante unknown sem aresta inventada. P28 publica cenário, entrada, versão/commit, adapter, saída normalizada e lacuna para toda alegação de suporte.
