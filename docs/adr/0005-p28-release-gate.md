# ADR 0005 — Portão técnico da release P28

Data: 14/12/2026

## Contexto

A trilha P28 introduziu o motor Jinja nativo, integração dbt, adapters e uma
auditoria diferencial limitada. A versão proposta 0.2.0 não pode transformar
evidência local em alegação ampla de compatibilidade.

## Decisão

Aprovar tecnicamente a proposta 0.2.0 somente quando o build Release sem
warnings, a suíte integral e os benchmarks reproduzíveis estiverem verdes. O
portão de 14/12/2026 registrou 302 testes aprovados e baselines com alocação
para Jinja, compilação SQL, DAG, execução in-memory e composição.

A aprovação limita-se a dbt OSS 2.0.11 com DuckDB e aos contratos nativos
efetivamente testados. PostgreSQL e SQL Server mantêm status de compatibilidade
diferencial não comprovado. A decisão não autoriza publicação, tag, push ou
início de P35–P40.

## Consequências

Qualquer ampliação de alegação de paridade requer novas fixtures diferenciais,
ambiente descartável e atualização da matriz de compatibilidade. A performance
medida é baseline ShortRun, não SLA de produção; otimizações futuras exigem
profiling e repetição do portão.
