# P28.01 — Roadmap de compatibilidade

Este roadmap transforma as lacunas de `COMPATIBILITY_AUDIT.md` em portões sequenciais. Cada etapa requer build/test da solução, documentação de evidência e nenhum avanço com critério obrigatório pendente.

| Etapa | Resultado necessário | Critério de aceite operacional |
|---|---|---|
| P28.02 | Harness com runners/comparadores/relatório | Referência executável, fixture identificada e divergência proposital detectada. Sem runtime, bloquear. |
| P28.03 | REA MiniJinja | Mapa de fontes/símbolos/testes/licenças separado do contexto dbt. |
| P28.04 | Arquitetura Jinja | Projetos C# acíclicos, API/opções/diagnósticos/VM especificados e smoke verde. |
| P28.05–P28.09 | Núcleo Jinja | Lexer, AST, valores, bytecode e VM com limites, localização e testes determinísticos. |
| P28.10–P28.15 | Linguagem/segurança | Fluxo, filtros, macros, loader seguro, fuzzing, comparador e benchmarks reproduzíveis. |
| P28.16–P28.21 | Integração dbt | Contextos de fase, config/precedência, importação, packages, compilador e incremental runtime. |
| P28.22–P28.24 | Adapters/materializações | Registry/DI e operações físicas descartáveis em SQL Server/PostgreSQL/DuckDB. |
| P28.25–P28.28 | Engine e interoperabilidade | Seletores/runtime, dados/build, artefatos/state/defer com contratos e testes. |
| P28.29 | Auditoria diferencial | Todos os cenários aprovados executados em schemas isolados, por adapter/versão. |
| P28.30 | Go/no-go 0.2.0 | Auditoria, profiling/benchmarks e documentos finais; sem publicação. |

## Pré-requisitos externos rastreáveis

- Cópia dbt com commit ou hash imutável e CLI/runtime executável isolado;
- fixtures equivalentes e schemas/bancos descartáveis autorizados por adapter;
- para benchmarks diferenciais, ambiente e versão de SDK/CPU/SO registrados.

Até esses pré-requisitos existirem, a trilha não pode alegar paridade nem tratar testes não executados como aprovados.
