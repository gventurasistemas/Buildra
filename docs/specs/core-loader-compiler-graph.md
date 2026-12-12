# Contratos: Core, Loader, Templates, Compiler, Graph e Planner

Versão: 0.1.0-draft. Estado: especificado; implementação por P06–P11.

## Tipos e invariantes de Core

| Tipo/contrato | Requisito observável |
|---|---|
| `NodeId` | Identidade estável formada por package, tipo, nome e versão opcional; não depende de schema/alias físico. |
| `RelationName` | Nome lógico/qualificado renderizado somente pelo adapter; identificadores passam por validação e quoting do dialeto. |
| `SourceLocation` e `Diagnostic` | Todo erro de configuração/template deve transportar código, severidade, mensagem segura e arquivo/linha/coluna quando disponíveis. |
| `RunContext` | Carrega run ID, target, clock, cancelamento, limites e opções já validadas; não contém secrets serializáveis. |
| `NodeResult` | Possui estado terminal, tempos UTC, diagnóstico sanitizado e contagem de efeitos conhecida/opcional. |

Core é imutável e não referencia CLI, rede, filesystem ou providers concretos. I/O assíncrono aceita `CancellationToken`.

## Loader e configuração

`IProjectLoader.LoadAsync(projectRoot, options, cancellationToken)` retorna `ProjectDefinition` ou diagnósticos. A descoberta é determinística e não realiza DDL/DML.

Requisitos:

- aceitar somente paths normalizados dentro do workspace; rejeitar escapes, symlinks não permitidos, arquivos acima do limite e YAML inseguro;
- validar versão, chaves, tipos, duplicatas, IDs, paths e colisões de relações antes de executar;
- aplicar precedência `defaults < global < project < folder < model < CLI` apenas para chaves permitidas;
- carregar secrets de ambiente/provider por handle, sem expandi-los em logs, manifestos ou exceções;
- tratar `databuildra.yml`, `profiles.yml`, `packages.yml` e `schema.yml` como contratos nativos versionados. Importação dbt é futura e isolada.

## Templates e compilação

`IModelCompiler.CompileAsync(project, target, options, cancellationToken)` retorna `CompiledNode` ordenável, SQL por dialeto, dependências e diagnósticos.

- Parse/compile offline não abre conexão nem dispara macro que consulta banco.
- O subconjunto nativo futuro inclui `ref`, `source`, `config`, `var`, `env_var` autorizado, `this`, `target` e `is_incremental`; sintaxe não suportada falha de maneira determinística.
- Referências dinâmicas exigem declaração explícita. Não usar regex como parser SQL/Jinja geral; usar parser/AST adequado por dialeto.
- Compilação de `ephemeral` injeta CTEs com nomes únicos e detecta colisões.
- A implementação starter atual aceita apenas `ref`/`source` literais. Ela é evidência transitória, não contrato final.

## Grafo, seleção e plano

`IDependencyGraph.Build(nodes)` retorna grafo tipado; `IExecutionPlanner.Plan(graph, selection, capabilities)` retorna `ExecutionPlan` imutável sem escrever no banco.

Invariantes:

- aresta é sempre upstream → downstream; fontes são externas e nunca executáveis;
- relações de pai/filho são indexadas; referência ausente, ambígua ou duplicada falha antes do plano;
- ciclo informa caminho legível; ordenação topológica é O(V+E), com desempate estável;
- seleção suporta nome/FQN, path, tag, tipo, package, upstream/downstream, interseção e exclusão conforme etapa P11;
- adapter capabilities são negociadas no plano; estratégia indisponível é diagnóstico, jamais sucesso simulado.

## Aceite de implementação

- P06: imutabilidade e invariantes de identidade/diagnóstico testados.
- P07–P09: fixtures válidas/invalidas carregam/compilam sem banco e não vazam secret.
- P10: diamante, ciclo, relação ausente e ordenação estável testados, incluindo property tests.
- P11: plano é reproduzível e nenhuma chamada de adapter ocorre durante planejamento.

## Evidência P06 — 09/12/2026

`DataBuildra.Core` implementa `NodeId`, `SourceLocation`, `Diagnostic`, `RunContext`, `AdapterCapabilities` e os DTOs imutáveis de carga/compilação/grafo/plano/estado. `DataBuildra.Sdk` define os contratos async `IProjectLoader`, `IModelCompiler`, `IExecutionPlanner`, `IEngine`, `IArtifactStore`, `IStateStore` e `IAdapterFactory`; cada fronteira de I/O recebe `CancellationToken`. `IDependencyGraph` permanece síncrono e puro.

Os testes de invariantes cobrem ID estável, versão numérica válida, segmentos inválidos, localização/diagnóstico, UTC/paralelismo do contexto, presença de cancelamento nas interfaces e coleções `ImmutableArray`. As classes starter existentes não foram adaptadas a essas interfaces nesta etapa; essa integração é trabalho das etapas P07–P17 correspondentes.

## Evidência P07 — 09/12/2026

`ProjectLoader` implementa `IProjectLoader.LoadAsync` e produz `ProjectDefinition` sem abrir conexão. O formato starter valida chaves de topo de `databuildra.yml`, chaves duplicadas, versão de configuração, IDs, relações, paths de projeto/modelos e tamanho de arquivo. A precedência disponível é `defaults` → configuração de pasta em `models` → `model_overrides`; precedência global/CLI e `schema.yml` continuam fora do subconjunto starter.

`profiles.yml` mantém apenas o nome da variável de ambiente de conexão no `Profile`; o loader não lê nem serializa o valor do segredo. Testes cobrem carga pelo SDK, precedência, YAML duplicado/desconhecido, perfil sem segredo e diretório ausente. Proteção contra race de workspace e alias bomb permanece pendente.

## Evidência P08 — 09/12/2026

`NativeTemplateRenderer` implementa o subconjunto literal `ref`, `source`, `config`, `var`, `env_var`, `this` e `target` com `TemplateContext` injetado. Ele registra dependências de `ref`, exige allowlist para `env_var`, aplica limites de quantidade/tamanho e produz `TemplateException` com `SourceLocation`. `config()` aceita apenas argumentos nomeados e ainda não modifica a configuração do modelo; macros, blocos, referências dinâmicas e versões de modelo falham explicitamente.

Fixtures cobrem resolução de referências, contexto, variável/default, allowlist de ambiente, delimitadores inválidos, localização e limite de expressões. O scanner não é lexer SQL/Jinja e o compilador starter continua restrito a SELECT; P09 é responsável por macros, dispatch e compilação SQL determinística.

## Evidência P09 — 09/12/2026

`MacroRegistry` registra definições nativas imutáveis por nome e adapter. A expansão seleciona primeiro a definição do adapter de contexto e depois o fallback padrão; `dispatch()` faz a mesma seleção explicitamente. Parâmetros de macro são literais, o corpo lê `arg()`, dependências de macros aninhadas são registradas e a profundidade padrão é 16. Duplicatas, aridade incorreta e recursão falham determinística e localizadamente.

Golden tests validam SQL adapter-específico, fallback/dispatch, dependências aninhadas e recursão. A renderização é em memória, não referencia adapters nem abre conexão; o smoke `compile` mantém a escrita apenas em artefatos locais `target/`, nunca no banco. Arquivos de macro, namespaces de pacote e dispatch mais amplo continuam fora do subconjunto P09.

## Evidência P10 — 09/12/2026

`TypedDependencyGraph` implementa `IDependencyGraph` e produz um `GraphDefinition` imutável, com nós já ordenados e índices `Parents`/`Children`. A implementação starter `DependencyGraph` mantém sua API de ordenação para os consumidores atuais, mas agora expõe `ModelGraph` com os mesmos índices. Em ambas, as arestas são `upstream → downstream`, referências ausentes e nós duplicados falham antes da ordenação, Kahn usa fila estável por identificador e ciclos informam um caminho legível.

Os testes cobrem diamante, índices de pai/filho, ciclo com caminho, rejeição de fonte executável, grafo tipado e 100 grafos acíclicos pseudoaleatórios com seed fixa. O grafo só valida e planeja em memória; ele não consulta adapter ou banco. Seleção, exclusão e construção de `ExecutionPlan` continuam explicitamente reservadas ao P11.

## Evidência P11 — 09/12/2026

`NativeExecutionPlanner` recebe somente `GraphDefinition`, `SelectionRequest` e `AdapterCapabilities`; não recebe adapter, conexão ou provider. Seus resultados são `ExecutionPlan` imutáveis, com nós na ordem topológica do grafo, índices internos fatiados e a lista de selectors aplicados. O planner valida cancelamento antes do trabalho e negocia cada `RequiredAdapterCapabilities` de um nó: capability ausente é erro, não sucesso simulado.

Selectors nativos aceitam nome, `fqn:`, `path:`, `tag:`, `type:` e `package:`. Um termo com `+` à esquerda inclui ancestrais; à direita, descendentes; vírgula é interseção e múltiplos selectors são união. `exclude` é aplicado antes da verificação das dependências. A política explícita `IncludeTransitive` inclui dependências necessárias, mas nunca desfaz uma exclusão explícita; `RequireExplicit` falha quando faltar dependência. Testes são incluídos indiretamente se todos os seus pais diretos forem selecionados e não tiverem sido excluídos. Paths são relativos/exatos, sem glob.

Os testes de contrato validam cada forma de seleção, interseção, expansão upstream/downstream, teste indireto, reprodutibilidade, índices fatiados, exclusão/dependência inválida, capability indisponível, cancelamento e ausência de referência do planner a assemblies de adapter. Integração de CLI para selectors e adapter SDK pertencem às etapas P12/P17.

## Evidência P23 — 10/12/2026

`packages.yml` é um contrato nativo local: cada pacote requer nome, versão fixa, path relativo e inclusão explícita em `allowlist`. O resolvedor aceita somente diretórios sob o projeto, sem paths absolutos, traversal ou reparse points; Git, registry remoto, URLs e scripts de instalação são recusados. Todo pacote possui `databuildra.package.json` com nome, namespace, versão e dependências de versão exata. Namespaces e nomes são únicos, dependências ausentes/conflitantes falham e a DFS detecta ciclos.

`databuildra deps` calcula SHA-256 determinístico de cada arquivo do pacote, em ordem estável, e grava `packages.lock.json` atômico com versão de formato, path relativo, namespace, versão e hash. O SDK oferece `PluginContract` v1, descritor compatível e `PluginRegistry` com registro explícito/único de factories de adapter. O host não descobre, carrega nem executa assemblies de pacote: C# arbitrário continua fora de processo e fora do escopo deste contrato. As fixtures cobrem lock reproduzível, allowlist, traversal, conflitos de namespace/versão, ciclo e registro de plugin.
