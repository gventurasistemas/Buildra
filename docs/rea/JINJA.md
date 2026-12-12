# P28.03 — Mapa REA do MiniJinja e extensões dbt

## Escopo, proveniência e limites

Esta investigação é estática e usa exclusivamente `../dbt-main` em leitura. A cópia local declara workspace `2.0.11`, não contém `.git` e não é idêntica à tag oficial dbt OSS `v2.0.11`; os hashes e a comparação de árvores estão em `docs/REFERENCE_ENVIRONMENT.md`. Consequentemente, os caminhos e símbolos abaixo são evidência verificável desta cópia local, não uma afirmação de que ela seja a implementação exata da release executada pelo harness.

O subdiretório `crates/dbt-jinja/minijinja` declara o crate `minijinja` 2.5.0, edição Rust 2021 e licença Apache-2.0. Seus recursos incluem `loader`, `json`, `urlencode`, `custom_syntax` e `fuel`; a configuração padrão habilita, entre outros, `builtins` e `custom_syntax`. Não foi copiado código da referência para DataBuildra. O futuro motor será uma implementação C#/.NET 10 independente, guiada por contratos observáveis, testes próprios e comparações diferenciais onde a distribuição executável permitir.

## Arquitetura observada

| Camada | Arquivos e símbolos verificáveis | Fluxo/responsabilidade observada |
|---|---|---|
| Ambiente e templates | `minijinja/src/environment.rs`: `Environment`; `template.rs`: `TemplateConfig`, `Template`, `CompiledTemplate`; `expression.rs`: `Expression` | O ambiente reúne templates, globais, filtros, testes e opções; template e expressão são as fachadas de compilação/renderização. |
| Léxico e sintaxe | `compiler/lexer.rs`: `WhitespaceConfig`, `Tokenizer`, `StartMarker`, `tokenize`; `compiler/parser.rs`: `TokenStream`, `Parser`, `parse`, `parse_with_listeners`, `parse_expr`; `compiler/ast.rs`, `syntax.rs` | Texto é separado de marcadores; o lexer aplica configuração de whitespace e produz tokens; o parser produz AST e diagnósticos com spans. |
| Geração | `compiler/codegen.rs`: `CodeGenerationProfile`, `CodeGenerator`, `TypeConstraint`, `Variable`; `compiler/instructions.rs`, `compiler/meta.rs`, `compiler/cfg.rs`, `compiler/typecheck.rs` | A AST passa por geração de instruções, metadados, análise de fluxo/tipos e locais de origem. O perfil de geração indica que o motor não deve ser traduzido literalmente: DataBuildra terá seu próprio IR/bytecode. |
| Execução | `vm/mod.rs`: `Vm`; `vm/state.rs`, `vm/context.rs`, `vm/fuel.rs`, `vm/macro_object.rs`, `vm/loop_object.rs`, `vm/closure_object.rs` | A VM mantém frames/contextos, saída, loops, macros e orçamento de execução (`fuel`). |
| Valores | `value/mod.rs`: `ValueKind`, `Value`, `ValueIter`; `value/object.rs`, `value/ops.rs`, `value/argtypes.rs`, `value/deserialize.rs`, `value/serialize.rs` | Valor dinâmico, iteração, operações, objetos e conversão entre APIs são separados da VM. |
| Extensibilidade | `filters.rs`: `Filter`, `safe`, `escape`; `functions.rs`; `tests.rs`; `macros.rs`; `loader.rs`: `LoadedTemplateSource`, `safe_join`, `path_loader` | Filtros/funções/testes são registráveis; macros e carregamento são componentes distintos. O loader contém junção segura de caminhos, referência para os controles de traversal futuros. |

O fluxo inferido pelos módulos é: fonte de template → `Tokenizer`/parser → AST → `CodeGenerator`/instruções e metadados → `Vm`/frames e `Value` → saída ou erro localizado. É uma descrição arquitetural, não uma reprodução textual ou de implementação Rust.

## Casos de teste de origem verificável

| Área | Origem na cópia local | Casos representados | Aplicação nas etapas P28 |
|---|---|---|---|
| Lexer/whitespace | `minijinja/tests/test_lexer.rs`, `tests/lexer-inputs/basic.txt`, `whitespace.txt`, `raw.txt`, `lstrip-blocks.txt`, `trim-blocks.loop.txt` | texto, delimitadores, raw, comentários e controle de espaços | P28.05 cria testes C# positivos/negativos e diferenciais de tokenização. |
| Parser/AST | `tests/test_parser.rs`, `tests/parser-inputs/ops.txt`, `if_cond.txt`, `for_loop.txt`, `macros.txt`, `err_open_block.txt`, `err_invalid_var_assignment.txt` | precedência, blocos, loops, macros e diagnóstico inválido | P28.06 define AST tipada e localização de erro. |
| Renderização/VM | `tests/test_render.rs`, `test_vm.rs`, `tests/inputs/hello.txt`, `math.txt`, `loop.txt`, `set.txt`, `undefined.txt` | saída, operações, escopo, loop, atribuição e undefined | P28.07–P28.10. |
| Macros e composição | `tests/test_macros.rs`, `test_templates.rs`, `inputs/macro_basic.txt`, `macro_kwargs.txt`, `macro_recursive.txt`, `include.txt`, `extends.txt` | argumentos, recursão, imports, include e herança | P28.12–P28.13. |
| Valores, filtros e limites | `tests/test_value.rs`, `test_filters.rs`, `test_undefined.rs`, `test_fuel.rs`, `test_loader.rs`, `test_typecheck.rs` | tipos, undefined, filtros, orçamento, loader e validação | P28.07, P28.11 e P28.14. |

Os nomes de casos são referências de rastreabilidade, não fixtures copiadas. As suites C# usarão entradas novas e expectativa derivada de comportamento executado quando o binário de referência expuser o recurso.

## Jinja genérico versus extensões dbt

O núcleo genérico é `crates/dbt-jinja/minijinja`: linguagem de template, parser, VM, valores, macros, filtros, loader e segurança de caminho. Ele não deve conhecer SQL, modelos, adapters ou perfis dbt. Esta fronteira será mantida em `DataBuildra.Jinja` (P28.04–P28.15).

As extensões específicas de dbt estão fora do núcleo:

| Crate/caminhos | Evidência | Semântica dbt observada | Destino planejado |
|---|---|---|---|
| `dbt-jinja-ctx` | `register.rs` (`register_globals_from_serialize`, `to_jinja_btreemap`); `objects/parse.rs` (`ParseExecute`); `objects/compile.rs` (`DummyConfig`); `core.rs`, `load.rs`, `resolve.rs`, `run.rs` | Contextos por fase e objetos de parse/compile/run | `DataBuildra.Jinja.Dbt` em P28.16, separado do motor genérico. |
| `dbt-jinja-vars` | `dbt_vars.rs` (`DbtVars`); `env_var.rs` (`env_var`, `env_var_with_lookup`); `configured_var.rs`, `var.rs` | `var` e ambiente configurado | P28.16; tratamento de segredo e precedência sob contrato explícito. |
| `dbt-jinja-utils` | `environment_builder.rs` (`JinjaEnvBuilder`, `MacroUnitsWrapper`); `phases/load`, `phases/parse`, `phases/compile`, `phases/run`; `node_resolver.rs`, `mangled_ref.rs` | Construção de ambiente, resolução de modelo, fases e dispatch/contexto de adapter | P28.16–P28.17 e P28.20+, por integração ELT; nunca acoplado ao núcleo. |

`ParseExecute` e `DummyConfig` são evidência de que o comportamento do template depende da fase dbt. Portanto, `execute`, `ref`, `source`, `this`, `target`, `config`, `var` e `env_var` não pertencem ao Jinja genérico e não serão antecipados nesta etapa.

## Contratos que orientam a implementação independente

- A API genérica deve aceitar fonte, contexto, opções e limites, retornando saída ou diagnóstico com localização; ela não abrirá conexões nem conhecerá SQL.
- O lexer e parser devem preservar linha/coluna e tratar explicitamente whitespace, delimitadores, profundidade e entrada inválida.
- Valores, objetos e chamadas precisam de política explícita de acesso; reflection, I/O, rede, processos e objetos internos não podem ser expostos por padrão.
- Execução deve ter `CancellationToken`, orçamento de instruções, profundidade e limite de saída. O `fuel` observado é evidência para o requisito, não uma API a copiar.
- Loader múltiplo precisa de allowlist e proteção contra path traversal/ciclos; `safe_join` é a evidência de origem para esse controle.
- Capacidades não demonstradas pela referência executável permanecem indisponíveis ou `not-tested`, não simuladas.

## Evidência e resultado P28.03

Comandos de investigação: `rg --files ../dbt-main/crates/dbt-jinja`, `rg --files` nos crates `dbt-jinja-ctx`, `dbt-jinja-vars` e `dbt-jinja-utils`, leitura dos quatro `Cargo.toml` e busca de declarações públicas nos módulos indicados. Nenhum arquivo sob `../dbt-main` foi alterado, nenhum código DataBuildra foi implementado nesta etapa e nenhum runtime Rust/Python foi adicionado.

O aceite de P28.03 fica atendido por este mapa de arquivos, símbolos e testes com caminhos verificáveis, além da fronteira explícita entre o Jinja genérico e os contextos dbt. A etapa seguinte deve começar com especificação/ADRs e testes de smoke antes do lexer ou qualquer extensão dbt.

## Evidência de comportamento P28.12 — macros

Leitura somente de `minijinja/src/compiler/ast.rs`, `compiler/parser.rs`, `compiler/codegen.rs`, `compiler/instructions.rs` e `vm/context.rs` confirmou nós distintos para macro e call block, instruções próprias de construção/chamada e limite de recursão no contexto. A implementação C# é independente: usa AST e opcodes próprios, sem copiar código Rust. O dbt OSS 2.0.11 executável confirmou por fixtures novas o resultado de parâmetros posicionais/nomeados/defaults, call block, escopo isolado, recursão finita e argumento nomeado não declarado. O último revelou um comportamento não presumido: a referência aceita o argumento e entrega `undefined` ao parâmetro ausente; o contrato nativo foi corrigido para esse resultado observável.
