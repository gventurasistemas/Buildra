# DataBuildra — 40 prompts para Codex GPT 5.6

> Nota de execução P28.30 (14/12/2026): a proposta técnica 0.2.0 foi aprovada
> somente para o escopo comprovado. `docs/RELEASE_AUDIT_P28.md` registra as
> métricas, testes e limites; P36–P40 permanecem suspensos e nada foi publicado.
> A trilha corretiva P28-HF.01–12 é sequencial e reabre o portão técnico apenas
> para corrigir lacunas comprovadas. Após o seu aceite, P35 foi autorizado
> isoladamente; P36–P40 continuam suspensos.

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

Uso operacional aprovado após o aceite: `databuildra docs --project-dir
<diretório>` produz `target/lineage.json` com `column_edges` e
`column_unknowns`. Consultar `docs/specs/column-lineage.md` para o subconjunto
suportado; usar P34 não o reabre nem autoriza P35–P40.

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

