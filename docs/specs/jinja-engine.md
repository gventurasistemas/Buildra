# Especificação técnica — DataBuildra.Jinja

Versão: 0.1.0-draft. Estado: P28.04 arquitetado; execução começa em P28.05.

## Objetivo e fronteira

`DataBuildra.Jinja` é um motor de linguagem genérico, independente, C#/.NET 10. Ele não referencia `DataBuildra.Compiler`, Core, adapters, SQL, dbt, arquivos, rede ou processos. Recebe texto, contexto e opções; em etapas posteriores compilará para uma representação intermediária própria e executará sob limites definidos.

O compilador nativo já existente não é alterado nesta etapa. Integração de `ref`, `source`, `this`, `target`, `execute`, `var`, `env_var`, `config`, relações e adapters pertence exclusivamente a `DataBuildra.Jinja.Dbt` (P28.16+). Nenhum comportamento dbt é exposto pelo núcleo genérico.

## Projetos e referências

| Projeto | Papel | Referências de projeto permitidas |
|---|---|---|
| `src/DataBuildra.Jinja` | contratos e futura implementação genérica | nenhuma |
| `tests/DataBuildra.Jinja.Tests` | unidade, propriedade e segurança | somente `DataBuildra.Jinja` |
| `tests/DataBuildra.Jinja.CompatibilityTests` | casos diferenciais e matriz de comportamento | somente `DataBuildra.Jinja`; ferramentas de referência são externas a runtime |
| `benchmarks/DataBuildra.Jinja.Benchmarks` | base para medições P28.15 | somente `DataBuildra.Jinja` |

As setas apontam dos consumidores para o núcleo, portanto não há ciclo. O projeto de benchmark está presente sem dependência de benchmark runtime nesta etapa; P28.15 adicionará BenchmarkDotNet exclusivamente a ele depois de definir workloads executáveis.

## API inicial

| Contrato | Invariantes atuais |
|---|---|
| `JinjaSyntax` | seis delimitadores não vazios e distintos; padrão `{{ }}`, `{% %}`, `{# #}`. |
| `JinjaExecutionLimits` | limites positivos de instruções, chamada, aninhamento de templates, fonte e saída. |
| `JinjaEnvironmentOptions` | configura sintaxe e limites, ambos imutáveis. |
| `JinjaEnvironment` | registro imutável de extensões; nomes são únicos ordinalmente e não executam código. |
| `JinjaExtensionDescriptor` | extensão tipada como filtro, função ou teste, com nome seguro. |
| `JinjaSourceSpan` e `JinjaDiagnostic` | diagnósticos estruturados têm código/mensagem e span opcional independente do compilador legado. |
| `IJinjaTemplateLoader` / `JinjaTemplateSource` | fronteira assíncrona para P28.13; a implementação futura deve fazer allowlist e rejeitar traversal/ciclos. |

Não há `Render` nesta versão: oferecer saída antes de lexer, parser, AST, bytecode e VM seria uma simulação, não uma implementação. As APIs serão estendidas de modo compatível nas etapas do motor.

## Pipeline e estratégia de bytecode/VM

```text
JinjaTemplateSource + JinjaEnvironment
             │
             ▼
  Lexer (tokens + JinjaSourceSpan)                 P28.05
             │
             ▼
  Parser (AST tipada + diagnostics)                P28.06–P28.07
             │
             ▼
  Compiler (constantes, instruções, saltos,
            mapas de origem e verificador de pilha) P28.08
             │
             ▼
  VM (frames, escopos, valores, saída,
      CancellationToken e orçamentos)              P28.09–P28.14
```

A representação intermediária será própria, determinística e serializável apenas internamente: tabela de constantes, opcodes explícitos, destinos de salto validados, mapa instrução→span e profundidade máxima de pilha calculada. Não será transcrição das instruções MiniJinja/Rust. A VM usa pilha por frame e escopos encadeados, conta instruções contra `MaxInstructions`, valida profundidade de chamada/template, para em cancelamento e limita caracteres emitidos. Erro, cancelamento e limite excedido retornam diagnóstico tipado; nunca saída parcial como sucesso.

### Evidência P28.08 — IR/bytecode

`JinjaBytecodeCompiler` compila texto, constantes, nomes, atribuição, operadores suportados e `if` em `JinjaInstruction`, tabela de constantes e source map paralelo. `JinjaBytecodeVerifier` percorre o fluxo e rejeita alvo externo, underflow e junções com profundidades incompatíveis. A instrução `Halt` encerra cada programa. O compilador falha explicitamente para ASTs ainda reservadas a etapas futuras, em vez de produzir bytecode parcial como sucesso.

### Evidência P28.09 — VM

`JinjaVirtualMachine.ExecuteAsync` verifica bytecode antes de executar e mantém pilha e dicionário de escopo local. Ela materializa texto, constantes, nomes, atribuição, operadores e saltos; retorna saída e diagnósticos tipados em vez de simular sucesso. `CancellationToken`, `MaxInstructions` e `MaxOutputCharacters` são aplicados durante a execução. Loops, filtros, macros e loaders continuam reservados às etapas seguintes.

### Progresso P28.10 — fluxo

`for/else` agora usa frames de iterator no bytecode/VM e restaura a variável anterior ao fim do loop. `and` e `or` usam saltos que preservam o operando à esquerda, evitando resolver o ramo curto-circuitado. A comparação diferencial de loop/short-circuit com a referência executável ainda é pendência desta etapa; filtros, macros e loaders não foram iniciados.

### Progresso P28.11 — callables

`JinjaBuiltins` registra filtros, funções e testes por nome em dicionários imutáveis. `WithFilter`, `WithFunction` e `WithTest` retornam um novo registry, rejeitam nomes duplicados e preservam o registry anterior. `CallFilter` e `CallFunction` conectam filtros com pipe e chamadas a parser/bytecode/VM; nomes ausentes e argumentos incompatíveis retornam `JinjaValueException`. O subconjunto inclui `lower`, `upper`, `trim`, `length`, `default`, `replace`, `join`, `map`, `select`, `reject`, `int`, `float`, `list`, `sort`, `range`, `defined` e `none`. `map` só expõe membros de mapas ou de `IJinjaObject` explicitamente autorizado; membros ausentes são `undefined`.

### Progresso P28.12 — macros

`JinjaMacroNode` declara macro, parâmetros e defaults; `JinjaCallBlockNode` representa `{% call %}`. O compilador separa declarações do fluxo principal e emite `CallMacro` ou `CallCaller`; a VM cria um frame local por chamada, preservando o escopo chamador. Argumentos posicionais e nomeados são associados antes da execução; defaults literais e referências a parâmetros previamente associados são aceitos. Conforme a execução observada no dbt OSS 2.0.11, nome desconhecido e parâmetro obrigatório não informado tornam-se `undefined`, enquanto posicionais excedentes e nomes duplicados falham explicitamente. A recursão, inclusive entre macros declaradas, é limitada por `MaxCallDepth`; `caller()` não recebe argumentos e só existe dentro de um call block. Não há acesso a filesystem, ambiente, banco ou objetos CLR adicionais.

## Valores, extensibilidade e segurança

P28.07 definirá a união de valores (`undefined`, `none`, bool, inteiros, float, string, lista, dicionário, iterável e objeto explicitamente autorizado). O núcleo não fará reflection automática. Filtros, funções e testes serão bindings registrados e invocados somente pelo dispatcher da VM; cada binding receberá argumentos validados e contexto limitado. Não haverá acesso implícito a filesystem, ambiente, rede, processo, banco, tipos CLR internos ou serviços.

### Evidência P28.07 — valores

`JinjaValue` representa undefined, none, booleano, integral, floating point finito, texto, lista e mapa imutáveis e `IJinjaObject` explicitamente autorizado. Truthiness, igualdade numérica integral/float, comparação, soma numérica/concatenação e erros de tipos incompatíveis são contratos testados. Objetos CLR arbitrários são recusados. A fixture externa `value_semantics.sql` executada por dbt OSS 2.0.11 confirmou `1 + 2` e igualdade como `select 3 as whole_value, True as equality_value`; a primeira comparação revelou a capitalização booleana e corrigiu o motor nativo. Não há alegação diferencial para todos os tipos até a VM existir.

Loaders, objetos e extensões são pontos de confiança explícitos. P28.13 e P28.14 exigirão allowlists, proteção contra path traversal, limite de recursão, timeout/cancelamento, orçamento de instruções e testes adversariais/fuzzing. A sandbox reduz superfície, mas não promete isolamento de memória contra código arbitrário in-process; extensões não confiáveis não serão admitidas.

### Evidência P28.13 — composição de templates

`JinjaInMemoryTemplateLoader` aceita somente nomes normalizados da allowlist e rejeita traversal, caminhos absolutos e identidades inconsistentes de loaders externos. A VM executa `include`, `extends`/`block`, `import` e `from import`, propagando a pilha de composição para detectar ciclos e aplicar `MaxTemplateDepth`. Imports aninhados compartilham o detector de ciclo, mas recebem resoluções privadas por template: aliases internos idênticos de bibliotecas distintas não são observáveis fora do módulo que os declarou. A inicialização aceita macros, atribuições e novos imports; saída arbitrária e herança de um módulo importado continuam rejeitadas explicitamente, em vez de serem ignoradas.

Os testes nativos cobrem composição, resolução relativa, namespaces, isolamento do contexto chamador, isolamento transitivo de alias, ciclos include/import/extends, traversal e limite de profundidade. A tentativa executável com dbt OSS 2.0.11 não encontrou templates sob `macros/` nem `models/` para importação por SQL; assim, P28.13 não declara validação diferencial dessa capacidade.

### Progresso P28.14 — orçamento e entradas adversariais

O limite de instruções e o prazo de execução agora pertencem a uma única execução lógica, e não a cada frame de macro/import. `MaxExecutionTime` é 30 segundos por padrão e também limita awaits de loaders durante `RenderAsync`; expiração gera `JINJA4005`, enquanto cancelamento solicitado pelo chamador gera `JINJA4003`. A propagação de diagnóstico de chamadas aninhadas mantém esses códigos, sem convertê-los em erro genérico. O teste determinístico de 256 entradas adversariais verifica que lexer e parser retornam diagnósticos ou ASTs, nunca exceções não tratadas. A auditoria final de extensões e superfícies de objetos permanece pendente nesta etapa.

`JinjaValue` só aceita objetos CLR por `IJinjaObject`, cuja interface expõe valores Jinja, e o registry padrão não registra funções de filesystem, rede, ambiente ou processo. Extensões são uma superfície de confiança do host: o motor não tenta tornar delegates arbitrários seguros in-process. Coleções originadas de enumeráveis são limitadas a 100.000 itens; isso evita a materialização infinita, mas não é uma garantia contra o uso de memória já consumido pelo host ou por extensões confiáveis.

### Evidência P28.16 — integração dbt separada

`DataBuildra.Jinja.Dbt` é uma camada consumidora, sem dependência inversa do núcleo. Ela recebe relações, target, fase, vars, allowlist de environment e renderer de relações; registra as funções dbt no registry da execução e devolve SQL mais dependências observadas. `target` é um mapa imutável com `name` e `type`, e o acesso de membro do motor limita-se a mapas ou `IJinjaObject` autorizados. `env_var` não lê ambiente fora da allowlist e valores secretos não são registrados em diagnósticos.

### Evidência P28.17 — config e precedência

`{% config(...) %}` é um statement de expressão sem saída cujo caminho conserva nomes de argumentos até a função registrada na camada dbt. A resolução é feita fora do Jinja genérico por camadas imutáveis, da menor à maior precedência. O resultado validado atualiza o `Model` com relação/materialização/estratégia incremental antes da compilação. Chaves desconhecidas, estratégia incremental sem materialização incremental e upsert/delete-insert sem unique key são erros explícitos.

## Testes e compatibilidade

Os smoke tests P28.04 verificam sintaxe genérica padrão, limites, imutabilidade/duplicata do registro e ausência de dependências dbt/SQL no assembly. O projeto de compatibilidade nasce agora para P28.05–P28.15, quando cada fixture será comparada com a referência identificada em `docs/REFERENCE_ENVIRONMENT.md` ou marcada `not-tested` caso o executável não exponha a capacidade.

### Evidência P28.05 — lexer

`JinjaLexer.Tokenize` devolve `JinjaLexResult` não-throwing com tokens imutáveis, spans de linha/coluna/offset e diagnósticos `JINJA1000`–`JINJA1003`. O lexer reconhece texto, marcadores de variável/statement, comentários, identificadores, strings com escape, inteiros, floats, operadores e pontuação. `{{-`/`{%-` removem whitespace antes do marcador; `-}}`/`-%}` removem whitespace posterior, e os flags são preservados nos tokens delimitadores. Comentários emitem token próprio e não viram texto visível. Tag/string não fechada ou caractere inválido é erro, nunca stream bem-sucedido.

O caso diferencial real `whitespace_comment.sql` é mantido no fixture externo dbt OSS 2.0.11: `dbt compile --select whitespace_comment` gerou `select 1  as id`; a projeção dos tokens de texto do motor C# é idêntica após normalização. A CLI não expõe os tokens internos MiniJinja; por isso estrutura, tipos e spans são cobertos por fixtures C# inspiradas nos caminhos de origem registrados em `docs/rea/JINJA.md`, enquanto a comparação executável afirma somente a semântica observável de comentário/whitespace.

### Progresso P28.06 — parser e AST

`JinjaParser` e a AST discriminada implementam nós de template, texto, saída, `if`/`elif`/`else`, `set`, `for`/`else`, literais, nomes, unários, binários, membro, índice e chamada. O parser Pratt valida precedência, aninhamento, posição de diagnóstico e `MaxTemplateDepth`; não avalia expressão alguma. Listas/dicionários e semântica de valores pertencem à P28.07; bytecode, VM e execução seguem fora do parser.

Benchmarks futuros medirão compilação, renderização, cache, throughput e alocações em workloads pequenos, profundos e de macro. Cada resultado P28.15 deve registrar SO, CPU, RAM, SDK, configuração, fixture e cold/warm cache; não haverá alegação de desempenho sem medição real.

## Critérios P28.04

- Os quatro projetos estão na solução e o núcleo não possui referência de projeto.
- Os contratos públicos acima compilam e seus smoke tests verificam invariantes reais, não renderização fictícia.
- A fronteira Jinja genérico/dbt e o plano de bytecode/VM estão documentados.
- Lexer, parser, valores, bytecode executável, VM, macros, loader real e integração ELT permanecem pendentes nas etapas nomeadas.
