# P41.03 — CompilationSession compartilhada

`CompilationSession` recebe um `Project`, adapter, relações deferidas e opções
Jinja imutáveis. O plano é materializado sob demanda por uma única
`Lazy<IReadOnlyList<CompiledModel>>`; leituras posteriores devolvem a mesma
instância e `CompileCount` fornece evidência observável para testes.

A sessão contém somente preparação e renderização de compilação. Sessões de
banco, `run_query`, materialização e outros efeitos não são armazenados nela.

`CompilationSessionTests.PlanIsCompiledOnceAndPreservesSqlAndDependencies`
passou 1/1. O teste confirma identidade do plano, contador igual a um, SQL
quoted e dependência `ref()` preservada. O build Release com `--warnaserror`
passou com zero avisos e erros. O CLI agora cria uma sessão única antes de
ordenar o plano para os comandos offline.

`ModelCompiler.CompileRuntimeAsync` ainda abre a sessão do adapter e realiza
somente a renderização runtime dependente do catálogo físico. O plano global
preparado é recebido pelo CLI e pelo scheduler de build; efeitos de banco não
são cacheados. A escala e os limites permanecem os benchmarks de P41.02.

P41.03 está concluído dentro deste contrato. A contagem observável da sessão
é um por comando, e o teste preserva SQL e dependências.
