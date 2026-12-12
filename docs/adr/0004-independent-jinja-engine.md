# ADR 0004 — Motor Jinja independente e integração dbt separada

Status: aceito em 12/12/2026.

## Contexto

P28.03 identificou MiniJinja como núcleo genérico e os crates `dbt-jinja-ctx`, `dbt-jinja-vars` e `dbt-jinja-utils` como camada de contexto/fases dbt. O compilador legado DataBuildra contém um subconjunto próprio de templates e já é consumido por recursos existentes. Acoplar um novo parser Jinja diretamente nele misturaria linguagem, SQL, adapters e fases de execução, impedindo testes diferenciais e aumentando o risco de regressão.

## Decisão

Criar `DataBuildra.Jinja` como projeto C#/.NET 10 sem referência de projeto e sem dependência de SQL, dbt ou adapters. O núcleo expõe somente sintaxe, limites, ambiente, extensões declarativas, spans, diagnósticos e fronteira de loader. A execução só será publicada após lexer, parser, valores, bytecode e VM completos.

Uma camada futura `DataBuildra.Jinja.Dbt` consumirá o núcleo e encapsulará os contextos dbt, fases parse/compile/run, relações e integrações com adapters. O compilador existente permanece inalterado até essa integração possuir testes de compatibilidade e migração explícita.

## Consequências

- O produto não recebe runtime Python, Rust, dbt ou SQL por meio do novo núcleo.
- O assembly é reutilizável e pode ter testes/benchmarks sem banco.
- Não há renderer parcial ou fallback silencioso: funcionalidades ainda não implementadas não têm API de sucesso artificial.
- O custo é uma camada adicional e uma migração futura deliberada; P28.16+ terá de validar dependências e comportamento de fases.
- O bytecode e a VM serão próprios, orientados por contratos/observação, sem tradução literal do Rust de referência.
