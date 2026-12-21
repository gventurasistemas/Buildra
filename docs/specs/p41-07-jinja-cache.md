# P41.07 — cache Jinja integrado

`JinjaCompilationCache` foi integrado ao `DbtJinjaRenderer` para reutilizar
AST e bytecode imutáveis por conteúdo e nome do template. O cache é limitado,
concorrente e expõe `Hits`, `Misses` e `Count`; globals, builtins e escopos
continuam criados por execução.

A suíte `DataBuildra.Jinja.Tests` passou 76/76 em Release. Ainda falta adicionar
testes diretos de hits/misses/eviction e diferencial específico para imports e
macros antes do aceite.

Os testes diretos foram adicionados e a suíte passou 79/79 em Release, cobrindo
hit/miss, bytecode reutilizado, eviction por capacidade e parsing concorrente.

O diferencial configurado contra dbt OSS 2.0.11 (`JinjaContractCompatibilityTests`)
passou 8/8, cobrindo fluxo, filtros, valores, macros e escopo. A suíte
`MiniJinjaDifferentialTests` não foi considerada aceite: 6 casos requerem a
variável externa `DATABUILDRA_MINIJINJA_REFERENCE_EXECUTABLE`, ausente neste
ambiente.
