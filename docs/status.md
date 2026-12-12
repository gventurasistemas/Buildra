# DataBuildra — status oficial do progresso

Atualizado em 12/12/2026. Esta é a fonte oficial do estado das etapas P01–P40 e da decomposição sequencial P28.00–P28.30. Os documentos `docs/PROMPTS.md` e a seção 17 de `docs/MASTER.md` preservam os mesmos quarenta prompts originais, com os mesmos títulos e critérios de aceite. O estado vigente de cada etapa está na tabela ao final deste documento.

## Convenções

- **Pendente**: ainda não iniciada ou há código pré-existente que não satisfaz o aceite da etapa.
- **Em andamento**: trabalho explicitamente iniciado para a etapa, com evidência registrada.
- **Bloqueado**: não é possível avançar por uma dependência externa; o motivo deve constar nesta página.
- **Concluído**: todos os critérios de aceite foram comprovados por evidências e testes reais.
- **Suspenso**: etapa deliberadamente fora da autorização vigente; não pode ser iniciada para contornar bloqueios.
- A implementação inicial é um *starter*, não uma conclusão antecipada de P05–P18. Código presente somente conta como evidência para inspeção posterior.

## Trilha P28 — execução sequencial autorizada

- A autorização cobre exclusivamente P28.00–P28.30, uma etapa ativa por vez, em ordem estrita. O P28 original permanece **Em andamento** até P28.30 ser aprovado com todas as evidências exigidas.
- `docs/PROMPTS_P28.md` e `docs/DataBuildra_Prompts_P28_Codex.pdf` são preservados como especificação complementar. A extração e a renderização visual das 15 páginas do PDF foram concluídas nesta etapa; o Markdown é o equivalente operacional textual.
- `../dbt-main` continua sendo a referência de código local em modo somente leitura: declara workspace 2.0.11, mas não possui `.git` e diverge da tag oficial. P28.02-HF01 recuperou separadamente o binário oficial dbt OSS 2.0.11 e seu commit fixado para testes diferenciais externos; versões, hashes e limites estão em `docs/REFERENCE_ENVIRONMENT.md`. A recuperação não introduz dbt/Python/Rust no runtime do produto.
- P35–P40 estão **Suspensos** por esta autorização. Nenhuma falha de P28 pode ser resolvida iniciando essas etapas.

## Execução P28.00 — Reorganização documental

**Estado: Concluído (P28.00-HF01).** A documentação de controle foi sincronizada sem alteração funcional fora da exceção autorizada: `AGENTS.md` agora registra a autorização sequencial e o protocolo de bloqueio; `docs/MASTER.md` delimita a trilha complementar; `docs/PROMPTS_P28.md` e o PDF original foram preservados; e esta tabela passa a registrar P28.00–P28.30. O histórico P01–P27 e P29–P34 permanece intacto.

**Especificação e aceite.** A etapa exige somente documentação, mas `AGENTS.md` também exige `dotnet build` e `dotnet test` de baseline quando a solução existe. Em 12/12/2026 foi executado `dotnet build DataBuildra.slnx --configuration Release --warnaserror`; a restauração passou, mas a compilação falhou com 12 erros em `tests/DataBuildra.Tests/AdvancedFeaturesTests.cs`: o assembly `DataBuildra.Advanced` existe apenas como projeto vazio, enquanto os testes referenciam `DataBuildra.Advanced.ResourceAccess`, `JoinCardinality` e `SemanticModelDefinition`, inexistentes. Por consequência, `dotnet test` não foi iniciado.

**P28.00-HF01 autorizado.** A autorização extraordinária de 12/12/2026 permite antecipar exclusivamente o subconjunto real de P35 necessário para recuperar o baseline, sem reduzir testes ou encerrar P35. A investigação prévia não encontrou `.git`, arquivo removido recuperável, definição dos símbolos em outro módulo ou fonte em `DataBuildra.Advanced`: há somente o `.csproj`, enquanto os símbolos aparecem em `AdvancedFeaturesTests.cs`. A especificação, TDD e resultados deste hotfix serão mantidos em `docs/BASELINE_RECOVERY.md`.

**Resultado HF01.** Foram antecipados somente contratos de modelo/versão, política access, exposição, métrica parametrizada com bloqueio de fan-out, procedure tipada opt-in e extensão isolada por processo com hash/allowlist/timeout. Após uma falha TDD que corrigiu a regra de `protected` para pacote (mantendo `private` em pacote+grupo), `AdvancedFeaturesTests` passou 15/15. `dotnet restore DataBuildra.slnx`, build Release com `--warnaserror`, teste Release 149/149 e `scripts/validate.ps1` passaram. P35 não foi concluída; o inventário completo, arquivos e limites estão em `docs/BASELINE_RECOVERY.md`.

## Execução P28.02-HF01 — reference environment recovery

**Estado: Concluído.** A release oficial `dbt-labs/dbt` `v2.0.11` foi identificada no commit `32b858a762d6d41c4b254f837fc926587a14c8a2`, clonada separadamente e executada pelo binário Windows oficial cujo ZIP foi validado contra SHA-256 publicado. A investigação demonstrou que `../dbt-main` não corresponde à árvore da tag apesar de declarar a mesma versão; ela não foi modificada. O ambiente completo, hashes, comandos, divergências e limites estão em `docs/REFERENCE_ENVIRONMENT.md`.

O `ReferenceRunner` foi transformado em executor real por configuração externa: executa `parse`, `compile`, `run`, `build` e `test`, lê `manifest.json` e consulta a relação DuckDB descartável para SQL, schema e dados. `ConfiguredReferenceRunnerPerformsRealSqlSchemaAndDataComparison` passou 4/4 com o binário oficial: um modelo mínimo comparou SQL normalizado, duas colunas e uma linha contra a compilação nativa. O cenário é limitado e não declara paridade ampla. P35–P40 continuam suspensos.

## Execução P28.03 — engenharia reversa do MiniJinja

**Estado: Concluído.** A investigação estática foi registrada em `docs/rea/JINJA.md`, com proveniência, licença, mapa de fluxo (ambiente/template, lexer, parser/AST, codegen, VM, valores e extensibilidade), símbolos e casos de teste rastreáveis sob `../dbt-main/crates/dbt-jinja`. O documento também separa o núcleo genérico MiniJinja dos crates dbt específicos `dbt-jinja-ctx`, `dbt-jinja-vars` e `dbt-jinja-utils`; `execute`, `ref`, `source`, `config`, `var` e `env_var` foram explicitamente adiados à camada `DataBuildra.Jinja.Dbt` da P28.16.

Não houve código de produto, cópia de código Rust, alteração da referência ou nova dependência runtime. A cópia local continua divergente da release oficial; essa limitação foi preservada no mapa. A validação documental passou; `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/0 erros e os testes passaram 149/149 nativos e 4/4 de compatibilidade.

## Execução P28.04 — arquitetura do DataBuildra.Jinja

**Estado: Concluído.** Foram criados e incluídos em `DataBuildra.slnx` os projetos `DataBuildra.Jinja`, `DataBuildra.Jinja.Tests`, `DataBuildra.Jinja.CompatibilityTests` e `DataBuildra.Jinja.Benchmarks`. O núcleo não tem referências de projeto; os três consumidores referenciam somente o núcleo. `JinjaContracts.cs` implementa contratos imutáveis de sintaxe, limites, ambiente, extensões declarativas, diagnósticos/spans e fronteira de loader, sem renderizador parcial ou dependência de SQL/dbt/adapters.

O SDD está em `docs/specs/jinja-engine.md` e a decisão de isolamento em `docs/adr/0004-independent-jinja-engine.md`. O primeiro ciclo TDD revelou a ausência esperada dos contratos após corrigir uma importação `Xunit` no teste; após a implementação, os smoke tests passaram 3/3 e o teste de fronteira do assembly passou 1/1. `dotnet restore DataBuildra.slnx`, build Release com `--warnaserror` e a suite completa passaram: 149/149 testes nativos, 4/4 de harness, 3/3 de Jinja e 1/1 de compatibilidade Jinja (157 no total). Lexer, parser, valores, bytecode, VM, loader e extensão dbt não foram antecipados.

## Execução P28.05 — lexer e tokenização

**Estado: Concluído.** `JinjaLexer` produz `JinjaLexResult` imutável com tokens de texto, variável, statement, comentário, identificador, string literal, número inteiro/float, operador, pontuação e EOF. Cada token e diagnóstico transporta `JinjaSourceSpan`; delimitadores não fechados, strings não fechadas, caracteres inválidos e tamanho máximo de fonte resultam em diagnóstico e não em sucesso. O lexer aplica `{{-`/`{%-` e `-}}`/`-%}` aos tokens de texto, preservando os flags de trim.

TDD: o teste inicialmente não compilou pela ausência esperada de `JinjaLexer`/tipos de token. A primeira execução após implementação revelou uma conversão inválida de builder e avisos CA1720 nos nomes de token; ambos foram corrigidos, sem suprimir warnings. `JinjaArchitectureTests` e `JinjaLexerTests` passaram 8/8. O teste diferencial configurável compilou o novo fixture externo `whitespace_comment.sql` no dbt OSS 2.0.11 e passou 2/2: `select 1 {# ignored lexical comment #} as id` resultou em `select 1  as id`, igual à projeção de texto do lexer após normalização. Essa evidência é restrita a comentário/whitespace, pois a CLI não expõe seu token stream interno.

O build Release com `--warnaserror` passou com 0 avisos/0 erros; a suite completa passou 149/149 testes nativos, 4/4 do harness, 8/8 de Jinja e 2/2 de compatibilidade Jinja (163 no total). O detalhe de comando/limite diferencial está em `docs/REFERENCE_ENVIRONMENT.md` e a especificação foi atualizada em `docs/specs/jinja-engine.md`.

## Referência externa e decisões vigentes

- A única referência externa local é `../dbt-main`, de leitura exclusiva. Ela não foi modificada nesta preparação.
- O código disponível em `../dbt-main` confirma um workspace Cargo/Rust: `Cargo.toml` declara edição 2024 e versão de workspace 2.0.11. Também há `pyproject.toml` para o pacote `dbt-core`, que declara `requires-python >=3.9`. Isso descreve a referência, não introduz Python, Rust ou dbt no runtime de DataBuildra.
- O diretório não disponibiliza metadados `.git` neste ambiente; portanto, não há commit verificável a registrar. P01 deve documentar esse bloqueio ou trabalhar com uma referência que forneça commit fixado.
- Não há diretórios ativos `references/`, `dbt-v1` ou `dbt-v2` na documentação do projeto. Quando a referência for necessária, usar somente `../dbt-main`.
- Motor próprio: C#/.NET 10, ADO.NET/Dapper quando necessário, sem Entity Framework e sem dependência de Python, Rust ou dbt no runtime. SQL, YAML e JSON têm uso restrito às suas finalidades. O frontend futuro será Angular/TypeScript.

## Implementação existente e evidência comum

O starter contém os projetos `Core`, `Loader`, `Compiler`, `Graph`, `Adapters.Abstractions`, `Adapters.SqlServer`, `Engine`, `Cli` e `DataBuildra.Tests`. `Core` não tem dependências de projeto; Loader, Compiler e Graph dependem de Core; Engine depende de Core, Graph e abstrações de adapter; o provider SQL Server depende de Core e abstrações; a CLI é a composição atual.

Dependências diretas atuais: YamlDotNet 18.1.0, Microsoft.Data.SqlClient 7.1.2, Microsoft.NET.Test.Sdk 17.14.1, xUnit 2.9.3 e o runner xUnit. Não foram encontrados Python, Rust ou dbt em fontes, projetos, solução ou no arquivo de assets de runtime da CLI.

O starter implementa apenas um subconjunto nativo: YAML limitado, `ref`/`source` literais, DAG de modelos, views SQL Server, tabelas `SELECT INTO` create-only, testes `not_null`/`unique`, execução sequencial e CLI limitada. Não é Jinja nem parser SQL geral, não é compatível com dbt e não é pronto para produção.

## Validação do starter — 09/12/2026

Escopo: validação de bootstrap; não é P01 e não altera o status de nenhuma etapa.

| Comando/teste | Resultado |
|---|---|
| `dotnet restore DataBuildra.slnx` | Aprovado; nove projetos restaurados. |
| `dotnet build DataBuildra.slnx --no-restore` | Aprovado; 0 avisos e 0 erros. |
| `dotnet test DataBuildra.slnx --no-restore --no-build` | Aprovado; 14/14 testes. |
| `powershell -ExecutionPolicy Bypass -File scripts/validate.ps1` | Aprovado; restore/build/test e smoke tests de compile/plan. |
| CLI `compile`, `plan`, `lineage`, `parse`, `--version` e `--help` em `examples/sales` | Aprovados; três modelos compilados, ordem estável e Mermaid de modelos emitido. |
| Suite SQL Server real, Docker e CI | Não executados; não foi fornecido banco SQL Server descartável nem ambiente de pipeline. |

Nenhum código de produção ou teste foi alterado durante a validação: não foi encontrado erro de bootstrap ou regressão. Os comandos geraram somente `bin/`, `obj/` e `examples/sales/target/`, todos ignorados pelo Git.

## Execução P01 — Inventário REA

Resultado: concluído. O inventário rastreável está em [P01-inventory.md](rea/P01-inventory.md). Foram examinados exclusivamente metadados e inventários de caminhos sob `../dbt-main` em modo leitura. A cópia observada expõe um workspace Cargo/Rust 2.0.11, uma licença Apache-2.0 e fontes/testes Rust e Python; a referência dbt v1 e o commit Git fixado não estão disponíveis neste ambiente. O documento registra hashes SHA-256 para identificar esta cópia, 91 crates com manifesto e inventário de caminhos de teste.

Comandos de evidência: leitura de `Cargo.toml`, `pyproject.toml` e `LICENSE`; `Get-FileHash -Algorithm SHA256`; enumeração de manifestos `crates/*/Cargo.toml`; e `rg --files` para arquivos Rust, Python e caminhos de teste. Não foi executado build/test da referência e não houve mudança nela. A verificação documental confirmou as seções obrigatórias do inventário, 40 linhas de prompts e P01 concluído. Para prevenir regressão no repositório próprio, `dotnet build DataBuildra.slnx --no-restore` passou com 0 avisos/erros e `dotnet test DataBuildra.slnx --no-restore --no-build` passou com 14/14 testes. Não houve alteração de código DataBuildra.

Decisão: manter `../dbt-main` como única referência local, somente leitura. P02 deve limitar-se a fluxos e símbolos apoiados em evidências; P28 exigirá uma referência com commit fixado e, se a comparação v1 for necessária, uma fonte v1 autorizada.

## Execução P02 — Arquitetura REA

Resultado: concluído. O mapa rastreável está em [P02-architecture.md](rea/P02-architecture.md). Ele registra diagramas e evidências de parse/load/resolução, compilação/templates, DAG/seleção/schedule, execução/adapters/cancelamento, materializações/transações e estado/metadados. Cada afirmação importante aponta para arquivo e símbolo da referência; os limites entre observação de código e comportamento validado estão explícitos.

Comandos de evidência: `rg --files`, `rg -n` e `Get-Content` em módulos selecionados sob `../dbt-main`. Não foi executado build/test da referência nem qualquer banco. Não houve alteração de código DataBuildra. A verificação documental de P02 confirmou seções, diagramas, fluxos e ligação ao inventário P01. Para prevenir regressão, `dotnet build DataBuildra.slnx --no-restore` passou com 0 avisos/erros e `dotnet test DataBuildra.slnx --no-restore --no-build` passou com 14/14 testes.

Decisão: os padrões observados serão insumos de especificação, não contratos copiados. P03 definirá contratos nativos C# e fixtures; não há alegação de compatibilidade.

## Execução P03 — Especificações

Resultado: concluído. Foram criados cinco documentos de especificação em `docs/specs/` para Core/Loader/Compiler/Graph/Planner, Engine/Adapters/Quality, State/Artifacts/Lineage, hosts/plataforma e fixtures/aceitação. Eles definem contratos nativos, requisitos de segurança, invariantes, limites do starter e critérios por etapa, sem declarar recursos como implementados.

Foram aceitos os ADRs 0002 (contratos nativos e fronteira de compatibilidade) e 0003 (compilação offline separada de execução). `docs/compatibility.md` agora possui a matriz inicial versionada e marca todos os cenários como `not-tested`, incluindo a referência observável 2.0.11 e a lacuna de dbt v1/commit fixado. A documentação referencia P01/P02 e não introduz dependência runtime de Python, Rust ou dbt.

Validação concluída: a verificação documental confirmou os cinco specs indexados, ADRs 0002/0003, matriz com referência/estado `not-tested` e status P03/P04; `dotnet build DataBuildra.slnx --no-restore` passou com 0 avisos/erros; `dotnet test DataBuildra.slnx --no-restore --no-build` passou com 14/14 testes. Não houve alteração de código de produção/teste nesta etapa.

## Execução P04 — Legal e governança

Resultado: concluído. A licença Apache-2.0 e NOTICE existentes foram preservados e verificados; nenhum titular ou licença foi inventado. Foram criados `GOVERNANCE.md`, `CODE_OF_CONDUCT.md` e `docs/legal/license-inventory.md`; contribuição, segurança, notices de terceiros e gate de nome foram atualizados.

O inventário verificou metadados locais dos cinco pacotes NuGet diretos nas versões restauradas e registra expressões MIT/Apache-2.0 com caminhos de evidência. Dependências transitivas, SBOM, vulnerabilidades e distribuição continuam pendentes, sem alegação de auditoria completa. O gate de marca continua fechado: não houve consulta externa, reserva, registro ou aprovação para publicar branding.

Validação concluída: a verificação documental confirmou licença Apache-2.0, NOTICE, políticas, inventário dos cinco pacotes diretos e gate de marca fechado; `dotnet build DataBuildra.slnx --no-restore` passou com 0 avisos/erros; `dotnet test DataBuildra.slnx --no-restore --no-build` passou com 14/14 testes. Não houve alteração de código de produção/teste e `../dbt-main` não precisou ser consultado nesta etapa.

## Execução P05 — Bootstrap .NET

Resultado: concluído. A solução `DataBuildra.slnx` já continha oito projetos de produção e um projeto xUnit, alvo `net10.0`, nullable/implicit usings, versões centralizadas e CI Windows/Linux. P05 preservou essa estrutura e completou a lacuna de análise estática: `Directory.Build.props` habilita explicitamente os analisadores integrados do SDK, nível `latest-recommended` e code style no build; o CI Release usa `--warnaserror`.

Foram corrigidos nove diagnósticos de analyzer revelados pela configuração: métodos utilitários sem estado em Loader/Compiler agora são estáticos; parâmetros do adapter SQL Server correspondem à interface; expectativas constantes de testes são reutilizadas. Não houve mudança de comportamento de produto. Não foram adicionados runtimes, dependências NuGet ou referências a Python, Rust ou dbt.

Validação concluída: `dotnet restore DataBuildra.slnx` passou; `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test DataBuildra.slnx --configuration Release --no-restore --no-build` passou com 14/14; smoke tests Release de `compile` e `plan` em `examples/sales` passaram. CI remoto não foi executado nesta etapa.

## Execução P06 — Core e SDK

Resultado: concluído. Foi criado `src/DataBuildra.Sdk`, dependente somente de Core, e foram adicionados ao Core tipos imutáveis de identidade, localização, diagnóstico, contexto de execução, capabilities e DTOs de contrato. O SDK define as fronteiras `IProjectLoader`, `IModelCompiler`, `IDependencyGraph`, `IExecutionPlanner`, `IEngine`, `IArtifactStore`, `IStateStore` e `IAdapterFactory`; operações de I/O recebem `CancellationToken`.

Foram incluídos testes de invariantes para `NodeId`, `Diagnostic`, `SourceLocation`, `RunContext`, coleções imutáveis e assinatura de cancelamento. Durante a validação, o teste revelou que versões numéricas eram rejeitadas por validação de identificador SQL; `NodeId` passou a aceitar versão limitada a letras, dígitos, ponto, sublinhado e hífen, mantendo package/nome como identificadores seguros. As implementações starter não foram reescritas para as interfaces novas; isso é deliberadamente postergado às etapas de seus módulos.

Validação concluída: restore da solução atualizada passou; `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test DataBuildra.slnx --configuration Release --no-restore --no-build` passou com 19/19; smoke tests Release de `compile` e `plan` passaram. Não houve consulta adicional nem alteração em `../dbt-main`.

## Execução P07 — Loader e perfis

Resultado: concluído. `ProjectLoader` agora implementa `IProjectLoader.LoadAsync` e retorna `ProjectDefinition` sem conexão. A configuração nativa starter valida diretório raiz/modelos, symlinks diretos, tamanho de arquivo, `config_version`, IDs, relações, chaves YAML duplicadas e chaves de topo desconhecidas. A precedência implementada é `defaults` → pasta em `models` → `model_overrides`; global/CLI e `schema.yml` são limites documentados, não recursos simulados.

Perfis continuam a usar somente `connection_string_env`: o loader retorna o handle da variável, sem ler ou serializar o segredo. Testes adicionados cobrem carga via SDK, precedência, YAML duplicado/desconhecido, diretório ausente e não vazamento do valor de uma variável de ambiente. A tentativa inicial de usar uma API ausente do YamlDotNet foi substituída por validação explícita das chaves de topo; a proteção contra YAML alias bomb e race de workspace permanece pendente.

Validação concluída: restore após a nova referência Loader→SDK passou; `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test DataBuildra.slnx --configuration Release --no-restore --no-build` passou com 25/25; smoke tests Release de `compile` e `plan` passaram. `../dbt-main` não foi consultado porque P01–P03 já definiram a evidência necessária.

## Execução P08 — Templates nativos

Resultado: concluído. O expansor regex foi substituído por `NativeTemplateRenderer` com `TemplateContext`, `TemplateLimits` e `TemplateException` localizada. O subconjunto literal resolve `ref`, `source`, `var`, `env_var`, `this` e `target`; `config()` aceita somente argumentos nomeados e não muda materialização nesta etapa. `env_var()` exige allowlist injetada, e o fluxo padrão não libera nenhuma variável.

Foram adicionadas fixtures para referências/contexto, `var`, allowlist/default de ambiente, delimitadores inválidos, localização e limite. Durante a validação, testes starter que esperavam exatamente `BuildException` foram ajustados para aceitar sua nova subclasse `TemplateException`, preservando cobertura específica de localização. Macros, dispatch, Jinja amplo, referências dinâmicas e versões de modelo permanecem fora do escopo e falham explicitamente.

Validação concluída: `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test DataBuildra.slnx --configuration Release --no-restore --no-build` passou com 31/31; smoke tests Release de `compile` e `plan` passaram. `../dbt-main` não foi consultado nesta etapa porque a especificação P03 e a arquitetura P02 já delimitam o comportamento próprio.

## Execução P09 — Macros e SQL compiler

Resultado: concluído. Foram adicionados `MacroDefinition`, `MacroRegistry`, seleção por adapter com fallback, `dispatch()`, `arg()` local, expansão aninhada, rastreio de dependências de macro e limite de recursão. O compilador continua determinístico e offline; a renderização trabalha somente em memória e não instancia adapter/conexão.

Golden tests cobrem SQL adapter-específico (`ISNULL` versus fallback `COALESCE`), dispatch, dependências aninhadas e recursão. Arquivos de macros, namespaces/pacotes, argumentos não literais e Jinja amplo permanecem explicitamente não implementados. O smoke `compile` escreve apenas artefatos gerenciados em `target/`, não realiza DDL/DML ou conexão de banco.

Validação concluída: `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test DataBuildra.slnx --configuration Release --no-restore --no-build` passou com 33/33; smoke tests Release de `compile` e `plan` passaram. `../dbt-main` não precisou ser consultado além das evidências P01/P02.

## Execução P10 — DAG e ciclos

Resultado: concluído. `TypedDependencyGraph` implementa o contrato `IDependencyGraph` e produz `GraphDefinition` imutável com nós topologicamente ordenados e índices de `Parents`/`Children`. A API starter `DependencyGraph.Sort` foi preservada; `DependencyGraph.Build` agora também expõe `ModelGraph` com índices de pais e filhos. As arestas permanecem no sentido upstream → downstream, nomes duplicados e referências ausentes falham antes do plano, e ciclos incluem caminho legível.

Foram adicionados testes para um diamante com índices, caminho de ciclo, fonte externa não executável, contrato tipado e 100 DAGs pseudoaleatórios com seed fixa, verificando que toda dependência precede seu consumidor. Kahn usa uma fila ordenada por identificador, garantindo desempate estável. O escopo não inclui seleção, exclusão ou `ExecutionPlan`: esses recursos pertencem exclusivamente ao P11. `../dbt-main` não foi consultado, pois P02 e a especificação própria já delimitam o comportamento do grafo nativo.

Validação concluída: `dotnet restore` passou; `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 38/38; smoke tests Release de `compile` e `plan` em `examples/sales` passaram. Os smokes permanecem offline e não executaram DDL/DML nem conexão de banco.

## Execução P11 — Seleção e plano

Resultado: concluído. Foi criado `DataBuildra.Planner`, dependente apenas de Core e SDK. `NativeExecutionPlanner` recebe grafo, request de seleção e capabilities declaradas, produz `ExecutionPlan` imutável com índices internos fatiados e não recebe adapter, provider ou conexão. O contrato `IExecutionPlanner` agora inclui `SelectionRequest`; cada `CompiledNode` carrega path relativo, tags imutáveis e capabilities requeridas.

Selectors nativos suportam nome, `fqn:`, `path:`, `tag:`, `type:` e `package:`, com ancestrais (`+node`), descendentes (`node+`), interseção por vírgula e união entre selectors. A política de dependências é explícita: `IncludeTransitive` acrescenta dependências, enquanto `RequireExplicit` falha; exclusão explícita de dependência sempre falha. Testes são incluídos indiretamente quando todos os pais diretos estão selecionados. Capability ausente falha antes de qualquer execução.

Testes de contrato cobrem todas as formas de seleção, interseção, expansões, testes indiretos, plano reproduzível, índices, exclusão/dependência, capability, cancelamento e ausência de referência a assemblies de adapter. `../dbt-main` não foi consultado: P02 e as especificações próprias bastaram para o comportamento nativo, sem alegação de paridade.

Validação concluída: `dotnet restore` passou; `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 44/44; smoke tests Release de `compile` e `plan` em `examples/sales` passaram. Os smokes são offline, não executaram DDL/DML nem abriram conexão de banco.

## Execução P12 — Adapter SDK

Resultado: concluído. `DataBuildra.Adapters.Abstractions` agora contém o contrato público v1 para `IDataBuildraAdapter`, dialeto, sessão e transação async descartáveis. O contrato separa quoting/renderização de I/O e cobre comandos parametrizados, consultas, catálogo, commit/rollback, capabilities e cancelamento. DTOs de relação, coluna, catálogo, comando, parâmetro, resultado e linha são imutáveis; identificadores são validados antes de renderização.

Foi criada uma suite comum reutilizável e um `FakeAdapter` em memória que a executa de ponta a ponta: quote/relação, execução parametrizada, query, catálogo, commit, rollback, descarte e cancelamento. O contrato de adapter é versionado como 1.0. O adapter SQL Server starter/legado foi preservado: sessão SqlClient, TLS, introspecção e teste de contrato contra banco real pertencem exclusivamente ao P13.

Validação concluída: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 46/46; smoke tests Release de `compile` e `plan` em `examples/sales` passaram offline. `../dbt-main` não foi consultado: as especificações nativas e a arquitetura P02 bastaram, sem alegação de paridade ou integração real.

## Execução P13 — SQL Server

Resultado: concluído com bloqueio de integração registrado. `SqlServerAdapter` implementa `IDataBuildraAdapter` v1 e mantém a interface legacy do executor starter. O provider exige TLS (`Encrypt=True`) e valida certificado por padrão; a exceção local `trust_cert: true` é documentada abaixo. Ele declara somente capabilities efetivamente disponíveis, implementa quoting de SQL Server, comandos parametrizados, query, introspecção via `INFORMATION_SCHEMA` e transação por sessão com rollback seguro ao descarte de transação pendente.

Foram adicionados testes unitários de contrato/TLS: versão, capabilities, quote/relação e rejeição de conexão insegura ou inválida. A inspeção não invasiva do host identificou um serviço SQL Server local ativo, mas `sqlcmd` não está instalado e não há variável `DATABUILDRA_TEST_SQLSERVER_CONNECTION`, schema descartável nem autorização explícita para conectar ou executar DDL. Para preservar mínimo privilégio, nenhuma credencial implícita foi tentada e nenhuma instância foi alterada. Esse é o bloqueio verificável que atende a alternativa do aceite; não há alegação de integração real.

Validação concluída: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 50/50; `dotnet test --filter FullyQualifiedName~SqlServerAdapterTests` passou com 4/4; smoke tests Release de `compile` e `plan` em `examples/sales` passaram offline. `../dbt-main` não foi consultado pois não era necessário à implementação nativa.

## Execução P14 — Materializações básicas

Resultado: concluído com validação unitária e limite de integração herdado do P13. Foram implementadas views, tabelas por staging/swap e modelos `ephemeral`. O compilador injeta dependências ephemeral como CTEs em ordem e rejeita ciclos; o executor não tenta materializar esses nós. Para tabelas SQL Server, o script usa nome staging único por run, `sp_getapplock` transacional, criação do staging antes de qualquer rename, backup do alvo somente no momento da promoção, rollback no `CATCH` e limpeza apenas de staging gerenciado. O alvo anterior nunca é `DROP`ado pelo script.

Testes exercitam CTE e ciclo ephemeral, sequência segura de staging/backup/promoção, lock, rollback e ausência de drop do alvo. Isso prova o contrato de geração e a preservação modelada em falha; não prova DDL/rollback no SQL Server real porque o bloqueio de conexão descartável autorizada do P13 permanece. Não foram implementados incremental, seed, snapshot ou executor paralelo.

Validação concluída: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 54/54; `dotnet test --filter FullyQualifiedName~MaterializationTests` passou com 4/4; smoke tests Release de `compile` e `plan` em `examples/sales` passaram offline. `../dbt-main` não foi consultado, pois as especificações nativas bastaram.

## Atualização operacional TLS — 10/12/2026

Por autorização explícita do usuário, foi implementado o opt-in `trust_cert: true`, alinhado ao nome documentado pelo adapter dbt-sqlserver e limitado a `local_development: true` e a endpoint localhost/máquina atual. O padrão permanece seguro (`false`), e uma connection string com `TrustServerCertificate=True` não pode ignorar a política sem os dois flags de perfil. Build Release e 56 testes passaram. O perfil de exemplo foi alterado apenas durante o diagnóstico e restaurado antes do término.

Com o opt-in temporário `trust_cert: true`, autenticação integrada do Windows e `Encrypt=True`, o comando somente leitura `debug` conectou a `localhost\SQLEXPRESS02` e retornou `Connection OK`. Não foram executados DDL/DML, nem acessados objetos do usuário. A integração P13/P14 que exige schema descartável autorizado continua bloqueada; não declarar suite real executada.

## Execução P15 — Executor e DAG runtime

Resultado: concluído. O executor agora recebe `ExecutionOptions` e usa scheduler concorrente limitado por `MaxParallelism`, preservando a assinatura starter como wrapper sequencial. Estados foram ampliados para Pending/Ready/Running/Success/Failed/Skipped/Cancelled. Descendentes de falha, timeout ou skip são bloqueados; independentes continuam, salvo `FailFast`, que marca pendentes como skipped. Cancelamento externo chega ao adapter; timeout por nó gera falha terminal.

Retry é explicitamente seguro: apenas `CountFailuresAsync` pode repetir e somente quando o adapter classifica a exceção como transitória; materialização/DDL nunca é repetida automaticamente. Testes em adapter de memória validam concorrência limitada, falha/bloqueio, independência, fail-fast, timeout e retry; o teste starter de cancelamento pré-dispatch continua verde. Timeout global, telemetria/eventos, retries de DDL e execução distribuída permanecem fora do escopo.

Validação concluída: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 61/61; `dotnet test --filter FullyQualifiedName~ExecutionRuntimeTests` passou com 5/5; smoke tests Release de `compile` e `plan` em `examples/sales` passaram offline. `../dbt-main` não foi consultado, pois P02 e os contratos nativos foram suficientes.

## Execução P16 — Artefatos e logs

Resultado: concluído. Foi criado o projeto nativo `DataBuildra.Artifacts`, integrado à CLI. `compile` agora grava cada SQL em `target/compiled/` e emite `target/manifest.json` v1; `run`, `test` e `build` emitem `target/run_results.json` v1. O manifesto inclui projeto, versão do motor, nós, edges, configuração redigida, hashes SHA-256, adapter e capabilities. O resultado de execução inclui run ID, timestamps UTC, status, elapsed, diagnósticos e resultados por nó com `affected_rows` explícito como desconhecido quando não disponível.

As definições públicas estão em `schemas/manifest.schema.json` e `schemas/run_results.schema.json`; as fixtures correspondentes são validadas nos testes. `AtomicFileArtifactStore` rejeita caminhos absolutos/travessia e diretórios vinculados, escreve em arquivo temporário e substitui o destino no mesmo volume. Objetos JSON têm chaves sensíveis e valores semelhantes a connection strings redigidos. SQL compilado é deliberadamente texto, mas também passa pela escrita atômica; modelos não devem conter segredos. Não há alegação de compatibilidade com artefatos dbt, nem suporte a catálogo/freshness/lineage/state — essas etapas continuam pendentes.

Validação concluída: `dotnet restore` passou; `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 65/65; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~ArtifactTests` passou com 4/4; smoke Release `compile --project-dir examples/sales` passou e produziu manifesto v1 e 3 SQLs compilados. A busca de dependências nos `.csproj`, `Directory.Packages.props` e `.slnx` não encontrou Python, Rust ou dbt. `../dbt-main` não foi consultado: o contrato nativo definido no MASTER foi suficiente.

## Execução P17 — CLI MVP

Resultado: concluído. A CLI agora oferece `init`, `debug`, `parse`, `compile`, `plan`, `run`, `build`, `test`, `list`, `lineage` e `version`. Foram implementadas as flags `--project-dir`, `--profiles-dir`, `--target`, `--select`, `--exclude`, `--threads`, `--timeout`, `--fail-fast`, `--log-format` e `--apply`. Seleção suporta nome exato e expansões `+modelo`/`modelo+`; exclusão de dependência requerida falha explicitamente. `run`/`build` requerem `--apply`; uso/configuração inválidos retornam 2, falha da execução retorna 1 e SIGINT retorna 130. `--target` e `--profiles-dir` são encaminhados ao loader; o target `local` do exemplo é opt-in para certificado local não confiável.

Foram adicionados testes de processo para `init`, `parse`, `list` com seleção e o exit code de `run` sem `--apply`. O pacote da CLI foi criado e instalado com `dotnet tool install --tool-path` em diretório temporário do repositório; a ferramenta instalada executou `version`, `init` e `compile`. O smoke somente leitura `debug --project-dir examples/sales --target local --log-format json`, com autenticação integrada local e `Encrypt=True`, retornou `{"status":"ok","adapter":"sqlserver"}`. Não houve DDL/DML, criação de schema/tabela nem execução de `run`/`build` contra a instância SQL Server.

Validação concluída: `dotnet restore` passou; `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 67/67; a tool instalada concluiu `version`, `init` e `compile`; o debug SQL Server somente leitura passou. `../dbt-main` não foi consultado porque o escopo foi nativo e os contratos existentes foram suficientes. Persistem fora de escopo: seletor completo do P11 na CLI, `--vars`, full-refresh, seeds, snapshots, docs e comando clean.

## Execução P18 — Data quality

Resultado: concluído. Foram implementados testes genéricos `not_null`, `unique`, `accepted_values` e `relationships`, além de teste singular SQL que conta as linhas inválidas retornadas. YAML aceita `severity: warn|error`, valores aceitos, relação, SQL singular e `store_failures`. O resultado por nó agora diferencia `QualityOutcome.Violation` (dados inválidos) de `QualityOutcome.ExecutionError` (falha de consulta/persistência), e `Warning` não falha o build. Esse outcome é registrado no `run_results` nativo.

`store_failures` é duplo opt-in: o profile precisa declarar `allow_store_failures: true` e a CLI receber `--store-failures`. O adapter grava apenas `recorded_at_utc`, modelo, tipo do teste e contagem em `[databuildra_quality].[failure_counts]`, que precisa ter sido provisionada/permitida; nenhuma amostra de linha ou PII é persistida. O `setup.sql` do exemplo foi atualizado somente para preparar essa tabela em banco descartável, mas não foi executado nesta etapa.

Validação concluída: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore` passou com 72/72; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~QualityTests` passou com 5/5; smoke Release de `compile --select revenue` passou offline. Os testes cobrem fixture YAML, os quatro tipos genéricos, singular, warn, violação, falha de execução, opt-in e contagem sem amostras. Não houve teste de qualidade contra SQL Server real, DDL/DML ou dados do usuário; falta schema descartável autorizado com dados de falha para essa integração. `../dbt-main` não foi consultado porque a especificação nativa bastou.

## Execução P19 — Incremental

Resultado: concluído por contrato e testes unitários. Modelos incrementais aceitam `append`, `upsert` e `delete_insert`, com `unique_key` simples ou composta no YAML. Upsert/delete-insert rejeitam chave vazia. SQL Server gera staging único, `sp_getapplock`, transação, delete+insert para atualização e insert de novos dados; `MERGE` não é usado. A primeira execução cria a tabela, e exceções fazem rollback e limpam somente o staging gerenciado. `{{ is_incremental() }}` resolve para `0` em compile offline. `--full-refresh` exige `run`/`build` e o já obrigatório `--apply`, e troca a estratégia incremental pelo swap seguro de tabela.

Validação concluída: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~IncrementalTests` passou com 5/5; a suite completa passou com 77/77. Os testes comprovam geração transacional para as três estratégias, ausência de MERGE, exigência de chave, `is_incremental` offline, idempotência lógica e atualização de dado tardio. Não houve execução contra SQL Server real, portanto idempotência física, timeout, concorrência e schema drift permanecem sem evidência de integração por falta de schema descartável autorizado. `../dbt-main` não foi consultado, pois o contrato nativo do MASTER bastou.

## Execução P21 — Snapshots SCD2

Resultado: concluído por contrato e testes unitários. O motor puro suporta as estratégias `check` e `timestamp`, somente com clock/timestamps UTC, e mantém intervalos `valid_from_utc`/`valid_to_utc` e uma chave de versão determinística. Uma alteração encerra a versão ativa e abre outra; repetição é idempotente. Dado timestamp atrasado preserva a versão atual, e alteração com timestamp igual gera explicitamente uma substituição de duração zero. O histórico rejeita mais de uma versão ativa por chave. Hard delete é opt-in por política `ignore`, `invalidate` ou `tombstone`; o padrão não elimina histórico.

O loader aceita `snapshots` no YAML e o adapter SQL Server renderiza fechamento/inserção transacionais com `XACT_ABORT`, `TRY/CATCH` e rollback; `ApplySnapshotAsync` executa esse plano. A validação foi feita em memória e por contrato de SQL gerado: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~SnapshotTests` passou com 7/7; a suíte completa passou com 87/87. Não foi necessário consultar `../dbt-main`, pois os requisitos nativos do MASTER definem o escopo. Limitações registradas: não há comando `snapshot` na CLI, schema/DDL de histórico nem teste de rollback físico contra SQL Server; consequentemente, não há alegação de compatibilidade dbt ou de integração real.

## Execução P22 — Sources e freshness

Resultado: concluído por contrato e fixtures unitárias. Fontes agora retêm catálogo declarativo de colunas, owner e SLA por tabela. O SLA exige `loaded_at`, `warn_after_minutes`, `error_after_minutes` e UTC; o avaliador classifica fonte em `Fresh`, `Warn`, `Error` ou `Unavailable`, com diagnóstico explícito para timestamp nulo, futuro, timezone inválido e falha de acesso. A fonte permanece read-only: hooks YAML são rejeitados pelo loader, não interpretados nem executados.

O adapter SQL Server passou a renderizar e executar apenas `SELECT MAX([loaded_at])` para uma relação/coluna validadas; o contrato de catálogo do adapter permanece separado do catálogo declarado pelo projeto. O exemplo `sales` recebeu owner, colunas e política freshness de `raw.orders`. Validação: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~FreshnessTests` passou com 8/8; a suíte completa passou com 95/95. `../dbt-main` não foi consultado porque o contrato nativo do MASTER foi suficiente. Limitações: não há comando CLI `freshness`, artefato `freshness.json` nem execução/diagnóstico de conexão contra SQL Server real; portanto não há alegação de compatibilidade dbt.

## Execução P23 — Packages e extensões

Resultado: concluído por contrato, fixtures e smoke local. `packages.yml` aceita somente dependências locais allowlisted, com nome, versão fixa e path relativo sob o projeto. O resolvedor valida manifesto, namespace, dependências de versão exata, conflitos e ciclos; paths absolutos/traversal, reparse points, Git, registry remoto e scripts de instalação são bloqueados. `databuildra deps` calcula SHA-256 determinístico do conteúdo e grava `packages.lock.json` atômico. O exemplo `sales` inclui um pacote sintético local e seu lockfile gerado.

O SDK agora define contrato de plugin v1, descritor de compatibilidade e registry explícito de factories de adapter. Nenhuma assembly de pacote é descoberta, carregada ou executada pelo host — código C# arbitrário não é tratado como sandbox seguro. Validação: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~PackageResolverTests` passou com 5/5; a suíte completa passou com 100/100; smoke `dotnet run --project src/DataBuildra.Cli --configuration Release --no-build -- deps --project-dir examples/sales` passou e gerou lock com hash. `../dbt-main` não foi consultado: o contrato nativo bastou. Limites: não há suporte a registry/Git, resolução transitiva remota, instalação de plugin nem worker isolado para extensões C#.

## Execução P24 — Estado e recuperação

Resultado: concluído por contrato e testes locais. Foi criado `DataBuildra.State` com `SqliteStateStore`, migration SQL mínima e upsert de snapshots versionados. Os fingerprints SHA-256 incorporam SQL, adapter, versão do compilador e hashes transitivos dos pais; `Modified` invalida nó alterado e descendentes. A seleção de retry é determinística e inclui falha e descendentes, preservando um snapshot de configuração sem secrets.

Validação: `dotnet restore` passou após adicionar SQLite; a primeira restauração revelou a vulnerabilidade alta transitiva de `SQLitePCLRaw.lib.e_sqlite3` 2.1.11, corrigida por pin explícito 2.1.14 antes da validação final. `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~StateTests` passou com 2/2; a suíte completa passou com 102/102. `../dbt-main` não foi consultado, pois o contrato nativo bastou. Limitações: não há CLI `state:modified`/`retry`, defer com catálogo autorizado, histórico de runs completo, reconciliação pós-commit ou limpeza de relações físicas.

## Execução P25 — Docs e lineage

Resultado: concluído por geração offline e fixtures. `ArtifactBuilder` passou a produzir `lineage.json` com relações upstream/downstream explícitas, `catalog.json`, `freshness.json` e HTML estático em `docs/index.html`. A documentação aplica HTML encoding em dados do projeto; a fixture verifica que conteúdo semelhante a tag não é executável/renderizado como markup. O comando `databuildra docs --project-dir examples/sales` gera os quatro arquivos em `target/`; o comando `lineage` continua a oferecer Mermaid no stdout.

Validação: `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~DocumentationTests` passou com 1/1; a suíte completa passou com 103/103; smoke da CLI `docs` passou. `../dbt-main` não foi consultado, pois o comportamento nativo definido no MASTER bastou. Limitações: catálogo é declarativo, freshness não consulta banco nessa CLI, HTML não tem servidor e lineage por coluna/SQL inferido permanece fora do escopo.

## Execução P26 — PostgreSQL

Resultado: concluído por contrato e teste unitário. Foi criado `DataBuildra.Adapters.PostgreSql`, baseado em Npgsql e ADO.NET, com dialeto de quoting duplo, sessão async, parâmetros, transações e capabilities. O provider possui planos próprios para tabela, seed e snapshot, sem reutilizar SQL Server. A fixture valida quoting e a presença dos comandos PostgreSQL esperados.

Validação: `dotnet restore` passou após adicionar Npgsql; `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~PostgreSqlTests` passou com 1/1; a suíte completa passou com 104/104. Não havia instância PostgreSQL descartável autorizada, portanto não houve conexão, DDL/DML, suite comum contra banco real nem fixture física de seed/snapshot. `../dbt-main` não foi consultado: o contrato nativo bastou.

## Execução P27 — DuckDB

Resultado: concluído por contrato e fixture local. Foi criado `DataBuildra.Adapters.DuckDb` com dependência `DuckDB.NET.Data.Full`, dialeto próprio de aspas duplas, planos específicos para tabela, seed e snapshot e limite explícito de uma gravação concorrente. O contrato declara que promoção/swap e locks não são suportados. A fixture valida quoting e os planos, sem reutilização de SQL Server/PostgreSQL.

Validação: `dotnet restore` passou; `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~DuckDbTests` passou com 1/1; a suíte completa passou com 105/105. O host ainda não fornece path local para abrir sessão DuckDB, portanto não houve I/O, materialização física, seed ou snapshot executados. `../dbt-main` não foi consultado.

## Execução P28 — Compatibilidade dbt

Resultado: em andamento, sem implementação de compatibilidade declarada. Foi feita auditoria somente leitura de `../dbt-main`: a cópia contém workspace Cargo/Rust v2.0.11 e `pyproject.toml`, mas não possui `.git`/commit fixável, fonte v1 local nem CLI/runtime dbt instalado e executável. A busca encontrou componentes Rust que leem `dbt_project.yml`, mas isso é evidência arquitetural e não substitui a execução comparativa. Nenhum arquivo da referência foi modificado.

Consequentemente, não foi possível executar o harness diferencial, comparar DAG/SQL/erros/artefatos nem validar um importador contra dbt. A matriz permanece `not-tested`; não há alegação de subconjunto Jinja ou de compatibilidade. Para completar P28 será necessário fornecer uma referência dbt v1/v2 com commit fixado, runtime executável isolado e fixtures/schemas descartáveis autorizados. Não foram alterados código de produto ou testes nesta tentativa.

## Execução P29 — API e metadados

Resultado: concluído por contrato HTTP, migration SQL e testes locais. Foi criado o host `DataBuildra.Api` em ASP.NET Core/.NET 10, com OpenAPI em `/openapi/v1.json`, health check, CRUD inicial de projetos, criação idempotente de runs e evento SSE de status. O contrato está em `docs/specs/api-v1.md`.

Com `DATABUILDRA_API_CONNECTION_STRING`, o host usa `PostgresMetadataStore`, Npgsql e Dapper com comandos parametrizados. A migration versionada `src/DataBuildra.Api/Migrations/001_initial.sql` cria `databuildra_projects` e `databuildra_runs`, incluindo a restrição única da chave de idempotência. Sem essa configuração, há armazenamento em memória estritamente para desenvolvimento e testes HTTP; ele não é persistência de produção. Não há Entity Framework, Python, Rust ou dbt no runtime.

Validação real: `dotnet restore` passou; `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~ApiTests` passou com 3/3; a suíte completa passou com 108/108. Os testes exercitam OpenAPI, validação de payload, CRUD HTTP, idempotência de run, SSE, conteúdo da migration e redaction de uma string de conexão enviada como campo desconhecido. O pacote Dapper 2.1.100 foi fixado centralmente. `../dbt-main` não foi consultado: a etapa é nativa e o contrato do MASTER foi suficiente.

Limitações: não há PostgreSQL descartável autorizado neste ambiente, então a aplicação física da migration e I/O Dapper contra um servidor real não foram executados; a operação deve aplicar a migration antes de configurar a API com a connection string. A execução de run é apenas o registro de estado `queued`; worker, claim, lease, recuperação e cancelamento pertencem ao P30.

## Execução P30 — Worker persistente

Resultado: concluído por contrato, migration e testes de recuperação. Foi criado `DataBuildra.Worker` com `IRunQueue`, fila em memória para teste e `PostgresRunQueue` parametrizada com Dapper/Npgsql. Jobs têm chave de idempotência, claim atômico, lease, heartbeat, cancelamento e estados terminais. A migration `002_run_queue.sql` registra payload JSONB, owner/expiração do lease, intenção de cancelamento e índice de claim. O SQL de claim usa `FOR UPDATE SKIP LOCKED`.

O `PersistentWorker` recebe uma abstração de executor e `EngineRunExecutor` delega explicitamente ao `ExecutionEngine` existente após resolver os modelos e opções, sem duplicar a execução do motor. Os 5 testes P30 comprovam disputa concorrente (um único claim), recuperação após expiração de lease simulando crash, idempotência, heartbeat, cancelamento de job em fila e campos essenciais da migration.

Validação: `dotnet restore` passou; `dotnet build --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test --configuration Release --no-build --no-restore --filter FullyQualifiedName~WorkerTests` passou com 5/5; a suíte completa passou com 113/113. `../dbt-main` não foi consultado porque esta é uma infraestrutura nativa e o MASTER definiu o comportamento.

Limitações: não houve PostgreSQL descartável para executar a migration ou confirmar lock/lease em I/O real; não há host/serviço de longa duração, polling contínuo, endpoint HTTP de cancelamento ou integração do resolver de modelos com o armazenamento de projetos. Esses pontos exigem composição operacional posterior, sem invalidar os contratos testados desta etapa.

## Execução P31 — Scheduler

Resultado: concluído por contrato e testes de relógio. Foi criado `DataBuildra.Scheduler` com cron de cinco campos, timezone via `TimeZoneInfo`, misfire `Skip`/`FireOnce`, no-overlap, histórico e retry limitado. `SchedulerEngine` recebe `TimeProvider`; os dois testes usam relógio determinístico e cobrem cron/retry/histórico e misfire. Build Release passou com 0 avisos/erros; testes P31 passaram 2/2 e a suíte completa 115/115. `../dbt-main` não foi necessário.

Limitações: não há persistência de agenda/histórico, daemon de polling, suporte completo a expressões cron nem execução física em transições DST ambíguas; tais aspectos requerem integração operacional posterior.

## Execução P32 — Segurança e RBAC

Resultado: concluído por configuração e evidências locais. Foram adicionados guard de identidade, escopo de projeto, auditoria sem secrets, `EnvironmentSecretProvider` e JWT bearer/OIDC configurável por `Authentication:Oidc:Authority` e `Authentication:Oidc:Audience`. Testes HTTP provam 401 sem identidade e 403 para execução fora do escopo; build Release passou com 0 avisos/erros e testes API 4/4 passaram.

O usuário autorizou IdP descartável: foram criados `docker-compose.keycloak.yml` e realm sintético. `docker compose ... config` passou. Após iniciar Docker Desktop, o Keycloak foi iniciado em `http://localhost:8180`; metadata do realm e token por password grant do usuário sintético foram obtidos com sucesso. A porta 8080 estava ocupada e a configuração foi movida para 8180. O container permanece local/descartável; não há credencial real no repositório.

## Registro de prompts

## Execução P33 — Angular

Resultado: concluído. O dashboard Angular consome contratos HTTP reais para projetos, runs, cancelamento, conexões, agenda, DAG, testes e freshness. Os recursos de conexão e agenda no host API persistem em memória ou PostgreSQL/Dapper pelas migrations `002_dashboard_resources.sql` e `003_project_insights.sql`. A conexão armazena apenas `name`, `adapter` e uma referência de segredo em formato de variável de ambiente; não aceita nem devolve connection string, senha ou valor de secret. A agenda é validada pelo mesmo parser do Scheduler e pode solicitar manualmente um run idempotente por minuto UTC. A UI importa explicitamente artefatos reais de `target/`, e a API extrai DAG, freshness e resultados sem guardar/devolver o JSON bruto.

E2E integrado sem mocks: Keycloak local em `http://localhost:8180`, API em `http://localhost:5099` e Angular em `http://localhost:4300` foram executados simultaneamente. No navegador, o botão de entrada iniciou Authorization Code + PKCE, o usuário sintético autenticou no Keycloak, o callback removeu o código da URL e a UI passou ao estado autenticado. Pela própria UI foi criado/listado o projeto `e2e-sales` e carregado seu painel com DAG, runs, conexão, agenda, testes e freshness. O proxy Angular encaminhou `/api` à API e o interceptor enviou o Bearer. A API preserva `sub`/`realm_access` com `MapInboundClaims = false`; o teste `SignedBearerWithIssuerAudienceAndKeycloakRoleReachesProtectedRoute` cobre issuer, audience, assinatura e role Keycloak.

Persistência física: um container descartável `postgres:17-alpine` recebeu, com `ON_ERROR_STOP`, as migrations `001_initial.sql`, `002_dashboard_resources.sql` e `003_project_insights.sql`. O primeiro smoke revelou que Dapper não materializava diretamente `timestamptz` nos records públicos; `PostgresMetadataStore` passou a usar rows internos `DateTime` e conversão UTC explícita para `DateTimeOffset`. Após a correção, um token real do Keycloak criou e releu projeto, conexão, agenda, run, dois nós/uma aresta de DAG e freshness no PostgreSQL. O container foi removido ao final.

Validação final: `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore` passou 120/120; `npm run build` passou; `npm test -- --watch=false --browsers=ChromeHeadless` compilou e reportou `TOTAL: 1 SUCCESS` no Edge 158. O launcher registrou três falhas ao iniciar o processo headless e a sessão permaneceu aberta após o resultado, sendo interrompida manualmente; a asserção passou, mas o encerramento limpo desse runner local permanece uma limitação de infraestrutura. Não houve consulta a `../dbt-main`, pois P33 implementa contratos próprios da plataforma e não exigiu REA.

Comandos adicionais de integração: `docker compose -f docker-compose.keycloak.yml up -d --force-recreate`, `dotnet run --no-build --configuration Release --project src/DataBuildra.Api/DataBuildra.Api.csproj`, `npm start -- --host 127.0.0.1 --port 4300`, `docker run --rm ... postgres:17-alpine` e `psql -v ON_ERROR_STOP=1` para cada migration. Arquivos criados/modificados nesta conclusão: `src/DataBuildra.Api/Program.cs`, `src/DataBuildra.Api/MetadataStore.cs`, `tests/DataBuildra.Tests/ApiTests.cs`, `src/DataBuildra.Web/package.json`, `src/DataBuildra.Web/proxy.conf.json`, `docker/keycloak/databuildra-dev-realm.json`, `docs/specs/security-rbac.md`, `docs/specs/api-v1.md` e `docs/status.md`.

Limitações registradas, sem bloquear o aceite de P33: renovação automática do access token ainda não existe; o read-model de insights é escopado por projeto, não por revisão/run; e a agenda persistida ainda não é consumida por um daemon do `DataBuildra.Scheduler`. Esses itens pertencem ao endurecimento operacional posterior e não foram declarados como concluídos.

## Execução P34 — Lineage por coluna

Resultado: concluído. Foi criado o módulo puro `DataBuildra.Lineage`, sem I/O ou dependência de adapter, com lexer, AST e resolvedor conservador para o subconjunto documentado de SQL Server, PostgreSQL e DuckDB. Ele resolve aliases de relação/coluna, CTEs não recursivas, joins, referências qualificadas/não qualificadas e expansão de estrela por catálogo. Cópia direta é `Exact`, expressão inteiramente resolvida é `Derived` e ambiguidade ou sintaxe fora do subconjunto é `Unknown` sem origens. Limites explícitos: SQL de 1 MiB, 256 projeções, 64 fontes e 32 CTEs.

O `ArtifactBuilder` integra o resultado ao `lineage.json`: `column_edges` contém somente relações comprovadas e `column_unknowns` registra coluna/motivo separadamente. O schema público `schemas/lineage.schema.json` versiona esses campos. No smoke `examples/sales`, o comando `docs` gerou 3 nós, 2 arestas de tabela, 6 arestas de coluna e 1 unknown para `COUNT(*)`; nenhuma origem foi inventada para o aggregate sem coluna resolvível.

REA somente leitura: [P34-column-lineage.md](rea/P34-column-lineage.md) registra hashes e símbolos da cópia observada 2.0.11. A referência expõe contratos de aresta e erros de ambiguidade/plano não suportado, mas declara o provider concreto citado como indisponível no crate aberto. Não houve execução, cópia literal, tradução de algoritmo ou alegação de paridade; `.git` continua ausente e P28 não muda de estado.

TDD e validação: a primeira execução específica falhou 9/9 com `NotImplementedException`, comprovando o teste antes da implementação. Após implementar e ampliar as fixtures, `dotnet restore DataBuildra.slnx` passou; `dotnet build DataBuildra.slnx --configuration Release --no-restore --warnaserror` passou com 0 avisos/erros; testes P34 passaram 14/14; a suíte completa passou 134/134; e `dotnet run --project src/DataBuildra.Cli/DataBuildra.Cli.csproj --configuration Release --no-build -- docs --project-dir examples/sales` passou. O primeiro smoke, executado antes de um novo restore após alterar referências de projeto, falhou com `FileNotFoundException` por `.deps.json` desatualizado; restore/build corrigiram a composição e o smoke seguinte passou.

Arquivos criados: `src/DataBuildra.Lineage/DataBuildra.Lineage.csproj`, `src/DataBuildra.Lineage/ColumnLineage.cs`, `tests/DataBuildra.Tests/ColumnLineageTests.cs`, `schemas/lineage.schema.json`, `docs/specs/column-lineage.md` e `docs/rea/P34-column-lineage.md`. Arquivos modificados: `DataBuildra.slnx`, `src/DataBuildra.Artifacts/DataBuildra.Artifacts.csproj`, `src/DataBuildra.Artifacts/ArtifactStore.cs`, `tests/DataBuildra.Tests/DataBuildra.Tests.csproj`, `docs/specs/README.md`, `docs/specs/state-artifacts-lineage.md` e `docs/status.md`. Nenhum pacote NuGet ou runtime Python, Rust ou dbt foi adicionado.

Limitações: o subconjunto não analisa SQL dinâmico, DML, procedures, CTE recursiva, lateral/apply, set operations, subqueries, semântica de UDF ou tipos. Catálogo é fornecido pelo chamador e não é consultado no banco. Construções fora desse limite permanecem `Unknown`; não são tratadas como erro de compilação do modelo nem como lineage comprovado.

| ID | Descrição | Status | Dependências | Critério de aceite | Evidências / testes / pendências e decisões |
|---|---|---|---|---|---|
| P01 | Inventário REA | Concluído | Nenhuma | Inventário rastreável e lacunas registradas | Aceite atendido: [inventário P01](rea/P01-inventory.md) registra referência v2 observada, licença, hashes, módulos, testes e lacunas v1/commit. |
| P02 | Arquitetura REA | Concluído | P01 | Diagramas e fluxos com evidência | Aceite atendido: [mapa P02](rea/P02-architecture.md) contém diagramas, fluxos, símbolos, invariantes, casos extremos e limites de evidência. |
| P03 | Especificações | Concluído | P01, P02 | Contratos e critérios de aceite versionados | Aceite atendido: specs versionadas, fixtures, ADRs 0002/0003 e matriz inicial `not-tested` registrados. |
| P04 | Legal e governança | Concluído | P01, P03 | Sem licenças inventadas ou branding liberado | Aceite atendido: licença/NOTICE preservados, políticas e inventário com limites explícitos, gate de marca fechado. |
| P05 | Bootstrap .NET | Concluído | P03, P04 | Build e testes iniciais reais | Aceite atendido: solução .NET 10, CPM, analyzers, xUnit e CI básico verificados; build/test Release reais passaram. |
| P06 | Core e SDK | Concluído | P03, P05 | Contratos compilam e testes passam | Aceite atendido: Core imutável e SDK compilam; invariantes e `CancellationToken` cobertos por 5 novos testes. |
| P07 | Loader e perfis | Concluído | P03, P05, P06 | Projeto válido carrega; segredo não vaza | Aceite atendido: projeto nativo válido carrega pelo SDK e testes comprovam que o segredo não é lido/exposto. |
| P08 | Templates nativos | Concluído | P03, P06, P07 | Fixtures resolvem referências e rejeitam inválidos | Aceite atendido: fixtures resolvem contexto/referências e rejeitam sintaxe, allowlist e limites inválidos com localização. |
| P09 | Macros e SQL compiler | Concluído | P03, P08 | Golden tests e zero escrita no banco | Aceite atendido: golden tests de macro/dispatch passam e a compilação permanece offline, sem escrita no banco. |
| P10 | DAG e ciclos | Concluído | P03, P06, P09 | DAG diamante e ciclos validados | Aceite atendido: `TypedDependencyGraph`, índices imutáveis, ordenação estável, diamante, caminho de ciclo, fonte externa não executável e 100 DAGs aleatórios foram validados em 38 testes. |
| P11 | Seleção e plano | Concluído | P03, P10 | Seleções reproduzíveis e plano sem DDL | Aceite atendido: selectors determinísticos, políticas explícitas de dependência, plano imutável, capability checks e 44 testes validados sem adapter/DDL. |
| P12 | Adapter SDK | Concluído | P03, P06, P11 | Fake adapter e testes de contrato reais | Aceite atendido: contrato v1 de adapter/sessão/dialeto/transação/catálogo/capabilities, fake em memória e suite comum foram exercitados em 46 testes. |
| P13 | SQL Server | Concluído | P03, P12 | Suite de contrato com banco real ou bloqueio registrado | Aceite alternativo atendido: provider v1/TLS/sessão/introspecção/transação e 4 testes unitários; integração real bloqueada sem conexão descartável autorizada, registrada acima. |
| P14 | Materializações básicas | Concluído | P03, P09, P12, P13 | Sem perda da tabela anterior em falha testada | Aceite atendido por geração/teste: staging, lock, rollback, backup/promoção e ausência de drop do alvo; validação real de DDL permanece bloqueada conforme P13. |
| P15 | Executor e DAG runtime | Concluído | P03, P10, P11, P14 | Testes de concorrência e cancelamento | Aceite atendido: scheduler limitado, estados, bloqueio, fail-fast, timeout, cancelamento e retry seguro foram validados em 61 testes. |
| P16 | Artefatos e logs | Concluído | P03, P15 | Schemas e fixtures de artefatos validados | Aceite atendido: schemas v1 públicos, fixtures validadas, redaction e escrita atômica cobertas por 4 testes; smoke compile gerou manifesto e SQL. |
| P17 | CLI MVP | Concluído | P03, P07, P11, P15, P16 | CLI instalada/testada com fluxo SQL Server | Aceite atendido: tool empacotada/instalada e smoke `init`/`compile`; `debug` SQL Server somente leitura passou. DDL/DML continuam não executados. |
| P18 | Data quality | Concluído | P03, P14, P15 | Violações e falhas de execução distintas | Aceite atendido: outcome explícito, fixtures unitárias, severidade, singular e store failures duplo opt-in foram validados em 5 testes. |
| P19 | Incremental | Concluído | P03, P14, P15 | Idempotência, late data e falhas testadas | Aceite atendido por contrato: estratégias e falhas de renderização testadas; integração real de idempotência/late data continua explicitamente limitada. |
| P20 | Seeds CSV | Concluído | P03, P12, P15 | Repetição não duplica registros | Aceite atendido: `seed --apply` carregou `customers.csv` duas vezes no `DataBuildraDemo` descartável, com substituição transacional e 2 linhas por carga. |
| P21 | Snapshots SCD2 | Concluído | P03, P12, P15 | Histórico consistente nos cenários definidos | Aceite atendido por contrato: motor UTC SCD2, version key, idempotência, timestamp igual/atrasado, duplicidade ativa e deleções foram validados em 7 testes; plano SQL contém transação e rollback gerados. Integração física e CLI continuam fora da evidência. |
| P22 | Sources e freshness | Concluído | P03, P07, P12 | Fixtures de SLA, nulos e erros | Aceite atendido por 8 fixtures: SLA/futuro/nulo/erro de acesso, metadados YAML, quoting e política de hooks read-only. Acesso SQL Server físico e CLI/artefato permanecem pendentes. |
| P23 | Packages e extensões | Concluído | P03, P06, P07 | Resolução reproduzível e segura | Aceite atendido: lock SHA-256 determinístico, allowlist, namespace, conflitos, ciclo, traversal e registry SDK explícito foram validados em 5 testes e smoke CLI. Fontes remotas e execução de assemblies permanecem bloqueadas. |
| P24 | Estado e recuperação | Concluído | P03, P16, P19, P21, P23 | Cache invalida corretamente e retry rastreável | Aceite atendido por 2 testes SQLite/puro: snapshot persistente, invalidação transitiva e retry determinístico. Defer/reconciliação física continuam limitados. |
| P25 | Docs e lineage | Concluído | P03, P16, P22, P24 | Grafo correto e HTML sanitizado | Aceite atendido: artefatos lineage/catalog/freshness, HTML encoded e smoke CLI docs; 1 fixture prova sanitização. Catálogo físico permanece uma limitação; lineage por coluna foi entregue separadamente em P34. |
| P26 | PostgreSQL | Concluído | P03, P12, P14, P20, P21 | Contrato por banco com evidência | Aceite atendido por contrato/renderização Npgsql e 1 teste; integração real de materializações, seeds e snapshots permanece sem evidência. |
| P27 | DuckDB | Concluído | P03, P12, P14, P20, P21 | Contrato por banco e restrições documentadas | Aceite atendido por dialeto/planos e 1 fixture; limite single-writer documentado. Execução local real permanece pendente. |
| P28.00 | Reorganização documental | Concluído (HF01) | P28 original em andamento | Documentos sincronizados, baseline validado e exceção registrada | HF01 antecipou apenas o subconjunto P35 exercitado por `AdvancedFeaturesTests`; restore, build Release sem avisos, 149/149 testes e script de validação passaram. P35 continua suspensa. |
| P28.01 | Auditoria técnica e roadmap | Concluído | P28.00 | Inventário rastreável, roadmap, matriz e bloqueios | `COMPATIBILITY_AUDIT.md` e `COMPATIBILITY_ROADMAP.md` registram referência, lacunas, severidade, capacidades, soluções e aceites. Build Release sem avisos e 149/149 testes passaram; nenhum código de produto foi alterado nesta etapa. |
| P28.02 | Infraestrutura de testes diferenciais | Concluído (HF01) | P28.01 | Harness executável e referência real identificada | `ReferenceRunner` configurável executou dbt OSS 2.0.11 oficial (commit e ZIP SHA-256 em `REFERENCE_ENVIRONMENT.md`), capturou SQL/schema/linhas DuckDB e comparou cenário real; 4/4 testes do harness passaram com ambiente configurado. `../dbt-main` diverge da tag e permanece somente leitura. |
| P28.03 | Engenharia reversa do MiniJinja | Concluído | P28.02 | Mapa de arquivos/símbolos e casos verificáveis | `docs/rea/JINJA.md` registra MiniJinja 2.5.0, arquitetura, símbolos, suites e fronteira verificável entre o núcleo Jinja e extensões dbt; a cópia local divergente e a licença Apache-2.0 estão explícitas. |
| P28.04 | Arquitetura DataBuildra.Jinja | Concluído | P28.03 | Projetos acíclicos, contratos e smoke tests | Projetos `Jinja`, testes, compatibilidade e benchmark estão incluídos sem ciclos; contratos, ADR 0004, especificação e 4 smoke tests passaram. |
| P28.05 | Lexer e tokenização | Concluído | P28.04 | Tokens/whitespace positivos, negativos e diferenciais | `JinjaLexer` e 8 testes cobrem tokens/spans/trim/erros; dbt OSS 2.0.11 confirmou comentário/whitespace em fixture real configurável. |
| P28.06 | Parser e AST | Concluído | P28.05 | AST, precedência, profundidade e diagnósticos | AST tipada e parser Pratt cobrem precedência, chamadas, membro/índice, `if`/`elif`/`else`, `set`, `for`/`else`, localização, entradas inválidas e profundidade. O TDD corrigiu teste de igualdade estrutural de `ImmutableArray`; build Release 0/0 e 149+4+14+2 = 169 testes passaram. |
| P28.07 | Valores e tipos | Concluído | P28.06 | Semântica e incompatibilidades diferenciais | `JinjaValue` cobre undefined/none/bool/integral/float/text/list/map/objeto autorizado, truthiness, igualdade, comparação, concatenação/soma e erro de tipo. dbt OSS 2.0.11 confirmou `1 + 2` e booleano renderizado `True`; build 0/0 e 149+4+18+3=174 testes passaram. |
| P28.08 | Compilador de bytecode | Concluído | P28.07 | Integridade, pilha, saltos e determinismo | IR próprio com constantes, opcodes, source map, if/saltos remendados e verificador de alvo/pilha/junção; 3 testes cobrem determinismo, saltos e bytecode inválido. Build 0/0 e 149+4+21+3=177 testes passaram. |
| P28.09 | Máquina virtual | Concluído | P28.08 | Renderização, erros e cancelamento | VM executa pilha/nome/saída/saltos e operadores do bytecode, diagnósticos, CancellationToken e limite de instruções; 3 testes passam. Build 0/0 e 149+4+24+3=180 testes passaram. |
| P28.10 | Expressões e fluxo | Concluído | P28.09 | Resultados, escopos e loops equivalentes | `for/else`, restauração de escopo e short-circuit foram compilados/executados. A fixture dbt OSS `flow_semantics.sql` coincidiu com a VM; build 0/0 e 149+4+26+4=183 testes passaram. |
| P28.11 | Filtros, funções e testes | Concluído | P28.10 | Argumentos, tipos, encadeamento e erros | `JinjaBuiltins` usa registries imutáveis e extensíveis para filtros, funções e testes. O parser→bytecode→VM cobre encadeamento, argumentos e erros explícitos; os filtros prioritários, inclusive `map/select/reject`, têm testes. A fixture `filter_semantics.sql` confirmou `trim/lower/upper`, `range` e `join` contra dbt OSS 2.0.11. Build Release 0/0; 149+4+32+5 = 190 testes passaram, e a comparação configurada passou 5/5. |
| P28.12 | Macros Jinja | Concluído | P28.11 | Macros, escopo, argumentos e recursão | AST/opcodes/VM próprios cobrem declaração, posicionais/nomeados, defaults, escopo local, chamadas entre macros, recursão limitada e `call`/`caller`. Fixtures dbt OSS 2.0.11 confirmaram macros, escopo, recursão e argumento desconhecido; a divergência observada foi corrigida. Build 0/0; 149+4+37+8 = 198 testes passaram, e a comparação configurada passou 8/8. |
| P28.13 | Templates múltiplos e imports | Em andamento | P28.12 | Composição, ciclos, resolução e isolamento | Loader, include, herança simples e importação direta de macros por namespace/alias implementados. Atribuições de módulo importado são executadas pela VM em ordem e podem chamar macros do próprio módulo; falha de inicialização não é tratada como sucesso. Demais statements de inicialização e imports aninhados ainda são rejeitados. Testes específicos 62/62 Jinja Release. Pendem isolamento transitivo, demais ciclos, casos adicionais de herança, diferenciais e validação integral. |
| P28.14 | Segurança e robustez Jinja | Pendente | P28.13 | Sandbox, limites, negativos e fuzzing | Não iniciada. |
| P28.15 | Compatibilidade e performance Jinja | Pendente | P28.14 | Matriz diferencial e benchmarks reais | Não iniciada. |
| P28.16 | Camada DataBuildra.Jinja.Dbt | Pendente | P28.15 | Contextos, dependências, fases e secrets | Não iniciada. |
| P28.17 | Configuração inline e precedência | Pendente | P28.16 | Precedência, conflitos e materialização efetiva | Não iniciada. |
| P28.18 | Importação de projetos dbt | Pendente | P28.17 | Fixtures preservadas e diagnósticos explícitos | Não iniciada. |
| P28.19 | Macros e packages | Pendente | P28.18 | Dispatch, retorno, conflitos e isolamento | Não iniciada. |
| P28.20 | Substituição do compilador limitado | Pendente | P28.19 | E2E, CTEs, SQL válido/inválido e regressões | Não iniciada. |
| P28.21 | Incremental em runtime | Pendente | P28.20 | Cargas, atualização, full-refresh e offline | Não iniciada. |
| P28.22 | Arquitetura de adapters | Pendente | P28.21 | Registry, profile, quoting e regressão SQL Server | Não iniciada. |
| P28.23 | PostgreSQL e DuckDB operacionais | Pendente | P28.22 | Operações físicas descartáveis por adapter | Não iniciada. |
| P28.24 | Materializações e incrementais | Pendente | P28.23 | Estratégias físicas/diferenciais sem perdas | Não iniciada. |
| P28.25 | DAG, seletores e paralelismo | Pendente | P28.24 | Seleção parcial, runtime e determinismo | Não iniciada. |
| P28.26 | Seeds, snapshots e freshness | Pendente | P28.25 | Tipos, histórico, timestamps e SLAs físicos | Não iniciada. |
| P28.27 | Hooks, testes e build | Pendente | P28.26 | Fluxo build, hooks, falhas e transações | Não iniciada. |
| P28.28 | Artefatos, state e defer | Pendente | P28.27 | Round-trip, schemas, state e defer | Não iniciada. |
| P28.29 | Auditoria diferencial completa | Pendente | P28.28 | Cenários executados/equivalentes por adapter | Não iniciada. |
| P28.30 | Release de compatibilidade e benchmarks | Pendente | P28.29 | Auditoria e proposta 0.2.0 comprovada | Não iniciada. |
| P28 | Compatibilidade dbt | Em andamento | P01, P02, P03, P07, P09, P26, P27 | Resultados comparados, lacunas explícitas | Auditoria REA v2 realizada; bloqueiam o aceite: commit/runtime v2, fonte/runtime v1 e fixtures diferenciais executáveis. Matriz permanece `not-tested`. |
| P29 | API e metadados | Concluído | P03, P16, P24 | Testes HTTP, migrations e redaction | Aceite atendido: host API v1/OpenAPI, migrations PostgreSQL, repositório Dapper/Npgsql parametrizado, CRUD, run idempotente/SSE e testes HTTP/migration/redaction. As migrations 001–003 e o CRUD/read-model foram validados em PostgreSQL 17 descartável durante P33. |
| P30 | Worker persistente | Concluído | P03, P15, P24, P29 | Testes de crash, disputa e recuperação | Aceite atendido por 5 testes: disputa exclusiva, crash/lease expirado recuperável, idempotência, heartbeat e cancelamento; migration e implementação PostgreSQL Dapper presentes. I/O PostgreSQL real permanece sem infraestrutura descartável. |
| P31 | Scheduler | Concluído | P03, P30 | Agenda previsível e testes de relógio | Aceite atendido: cron/timezone, misfire, no-overlap, histórico/retry e 2 testes com TimeProvider; suíte total 115/115. |
| P32 | Segurança e RBAC | Concluído | P03, P07, P29, P30 | Acesso indevido bloqueado e auditado | RBAC/auditoria, testes 401/403, JWT/OIDC configurável e Keycloak descartável com metadata/token validados. |
| P33 | Angular | Concluído | P03, P25, P29, P30, P31, P32 | Fluxo real sem mocks em E2E integrado | Aceite atendido: browser → Keycloak PKCE → Angular → proxy → API Bearer comprovado; projeto criado/listado e painel real carregado. Migrations 001–003 e recursos do dashboard foram validados em PostgreSQL 17 descartável. Build sem avisos, 120/120 testes .NET, build Angular e 1/1 teste Angular passaram. Renewal, vínculo insight–run/revisão e daemon da agenda permanecem limitações explícitas. |
| P34 | Lineage por coluna | Concluído | P03, P09, P22, P25, P26, P27 | Casos ambíguos não inventam relações | Aceite atendido: lexer/AST e resolução de aliases, CTEs, joins e estrela nos três dialetos; `Exact`/`Derived`/`Unknown`; ambiguidades sem origem; schema/artefato integrado; 14/14 testes P34, 134/134 totais e smoke CLI aprovados. |
| P35 | Recursos avançados | Suspenso | P03, P06, P09, P22, P32 | Contratos e testes por recurso; isolamento validado | Suspenso pela autorização P28. A implementação ausente bloqueia o baseline porque `AdvancedFeaturesTests` a referencia; não iniciar sem autorização separada. |
| P36 | Observabilidade e performance | Suspenso | P03, P15, P29, P30 | Métricas reais e ambiente descrito | Suspenso pela autorização P28. |
| P37 | Docker e pipelines | Suspenso | P03, P05, P26, P27, P29, P30, P33, P36 | Builds e smoke tests verificados | Suspenso pela autorização P28. |
| P38 | Distribuição | Suspenso | P03, P17, P26, P27, P37 | Instalação em ambiente limpo ou bloqueio explícito | Suspenso pela autorização P28. |
| P39 | Documentação final | Suspenso | P03, P17, P25, P26, P27, P29, P33, P38 | Comandos documentados correspondem ao código | Suspenso pela autorização P28. |
| P40 | Auditoria de release | Suspenso | P01–P39 | Sem alegar conclusão sem evidência; publicação exige aprovação | Suspenso pela autorização P28. |

## Evidência de aceite P28.11

- Implementação: `src/DataBuildra.Jinja/JinjaBuiltins.cs`, `tests/DataBuildra.Jinja.Tests/JinjaBuiltinTests.cs`, `tests/DataBuildra.Jinja.CompatibilityTests/JinjaContractCompatibilityTests.cs` e a fixture externa descartável `reference-environments/fixtures/dbt_v2_0_11_minimal/models/filter_semantics.sql`.
- `dotnet test tests/DataBuildra.Jinja.Tests/DataBuildra.Jinja.Tests.csproj --configuration Release --no-restore`: aprovado, 32/32.
- Com `DATABUILDRA_DBT_REFERENCE_EXECUTABLE`, `DATABUILDRA_DBT_REFERENCE_FIXTURE` e `DATABUILDRA_DBT_REFERENCE_TARGET=dev`: `dotnet test tests/DataBuildra.Jinja.CompatibilityTests/DataBuildra.Jinja.CompatibilityTests.csproj --configuration Release --no-restore`: aprovado, 5/5, incluindo comparação real com dbt OSS 2.0.11.
- `dotnet build DataBuildra.slnx --configuration Release --warnaserror --no-restore`: aprovado, 0 avisos e 0 erros.
- `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore`: aprovado, 149 + 4 + 32 + 5 = 190 testes.
- `git diff --check`: aprovado; nenhum erro de whitespace. P35–P40 não foram iniciados.

## Evidência de aceite P28.12

- Implementação: `JinjaParser.cs`, `JinjaBytecode.cs`, `JinjaVirtualMachine.cs`, `JinjaMacroTests.cs`, `JinjaContractCompatibilityTests.cs` e fixtures externas descartáveis `macro_semantics.sql`, `macro_scope.sql`, `macro_recursion.sql` e `macro_invalid.sql`.
- REA somente leitura: `minijinja/src/compiler/{ast,parser,codegen,instructions}.rs` e `vm/context.rs`; contratos e limites documentados em `docs/rea/JINJA.md` e `docs/specs/jinja-engine.md`.
- `dotnet test tests/DataBuildra.Jinja.Tests/DataBuildra.Jinja.Tests.csproj --configuration Release --no-restore`: aprovado, 37/37.
- Com referência configurada: `dotnet test tests/DataBuildra.Jinja.CompatibilityTests/DataBuildra.Jinja.CompatibilityTests.csproj --configuration Release --no-restore`: aprovado, 8/8.
- `dotnet build DataBuildra.slnx --configuration Release --warnaserror --no-restore`: aprovado, 0 avisos e 0 erros.
- `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore`: aprovado, 149 + 4 + 37 + 8 = 198 testes. P35–P40 não foram iniciados.

## Próximo prompt

### Validação intermediária P28.13

`dotnet build DataBuildra.slnx --configuration Release --warnaserror --no-restore` passou com 0 avisos e 0 erros. `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore` relatou 149 + 4 + 57 + 8 testes aprovados; sem configuração da referência, os testes diferenciais condicionais não constituem execução diferencial real. O aceite de P28.13 permanece pendente pelos motivos acima.

**P28.13 — Templates múltiplos e imports** está em andamento. P28 continua em andamento; P35–P40 permanecem suspensos fora do subconjunto já registrado pelo HF01.
