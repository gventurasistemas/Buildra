# ADR 0003 — Fronteira entre compilação offline e execução

Status: aceito em 09/12/2026.

## Decisão

Descoberta, parse, compilação offline, criação de DAG e planejamento não fazem DDL/DML nem abrem conexão. Qualquer recurso que precise de banco é explícito no plano/execução e depende de adapter autorizado. Templates/macros não são sandbox; o subconjunto inicial deve ser documentado e rejeitar construções não suportadas.

## Consequências

Isso preserva o comportamento seguro do starter para `compile`/`plan` e fornece uma fronteira testável para P07–P15. Recursos que exigem avaliação conectada devem ter opt-in, limites, diagnóstico e teste de integração antes de adoção.
