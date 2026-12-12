# Especificações DataBuildra

Versão inicial: 0.1.0-draft, 09/12/2026. Estas especificações definem contratos nativos do DataBuildra; não são uma API pública implementada nem uma declaração de compatibilidade dbt.

| Documento | Escopo | Etapas consumidoras |
|---|---|---|
| [core-loader-compiler-graph.md](core-loader-compiler-graph.md) | Core, Loader, Templates, Compiler, Graph e Planner | P06–P11 |
| [engine-adapters-quality.md](engine-adapters-quality.md) | Engine, adapters, materializações e qualidade | P12–P22, P26–P27 |
| [state-artifacts-lineage.md](state-artifacts-lineage.md) | State, artefatos, lineage e compatibilidade | P16, P24–P25, P28 |
| [column-lineage.md](column-lineage.md) | AST SQL conservadora, aliases, CTEs, estrela, confiança e unknown | P34 |
| [hosts-platform.md](hosts-platform.md) | SDK, CLI, API, Worker, Scheduler, Web e distribuição | P17, P29–P40 |
| [fixtures-and-acceptance.md](fixtures-and-acceptance.md) | Fixtures, pirâmide de testes e critérios transversais | P05–P40 |
| [jinja-engine.md](jinja-engine.md) | Motor Jinja genérico, limites, extensibilidade e estratégia IR/VM | P28.04–P28.15 |

## Regras de contrato

- Implementações devem preservar independência de Core e separar lógica pura de I/O.
- Todo contrato público novo deve trazer teste unitário/contrato e diagnóstico tipado; toda integração de adapter usa schema descartável.
- SQL dinâmico de identificadores é renderizado pelo adapter; valores são parametrizados. Secrets não entram em diagnóstico, log ou artefato.
- Um requisito marcado **futuro** não pode ser tratado como implementado. Critérios de aceite pertencem à etapa indicada no `docs/status.md`.

As fontes arquiteturais são [P01](../rea/P01-inventory.md), [P02](../rea/P02-architecture.md) e `docs/MASTER.md`. Qualquer divergência deliberada exige ADR antes da implementação.
