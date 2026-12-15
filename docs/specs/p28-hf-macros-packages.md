# P28-HF.03 — macros e packages no fluxo dbt

## Investigação

Em 14/12/2026, a inspeção estática do fluxo real mostrou que
`DbtMacroRegistry` já fornece loader allowlisted e `adapter.dispatch()` para
testes isolados, enquanto `PackageResolver` valida somente packages locais
allowlisted. Contudo, `DbtProjectLoader` descarta `vars`, `macro-paths` e
packages após a importação, e `ModelCompiler` sempre cria um
`DbtJinjaContext` sem macros, variáveis ou allowlist de ambiente. Assim, um
modelo importado pela CLI não consegue chamar macro externa, `var()` nem
`env_var()` autorizado; não há evidência E2E para esse contrato.

## Contrato P28-HF.03

- A importação dbt continuará somente leitura: compilar, executar ou testar
  não cria lockfile nem modifica arquivos de entrada.
- Macros SQL são lidas exclusivamente de diretórios `macro-paths` permitidos
  sob o projeto e de packages locais previamente validados. Links, paths
  absolutos, traversal, arquivos não-SQL e conflito de namespace/nome falham.
- O projeto ocupa o namespace `project`; cada package usa o namespace fixado
  em seu manifesto. Macros de projeto são chamáveis diretamente e as de
  package por import allowlisted ou `adapter.dispatch`. A seleção específica do
  adapter prevalece sobre a genérica.
- As `vars` escalares importadas atravessam o compilador para `var()`. O
  acesso por `env_var()` continua bloqueado por padrão; uma allowlist explícita
  da CLI será necessária para expor uma variável, e seu valor não pode ser
  persistido em artefatos ou logs.

## Testes e aceite

Um projeto dbt temporário com macro de projeto, macro em package local,
`adapter.dispatch`, `var()` e `env_var()` permitido será executado pela CLI
contra DuckDB. O teste verificará SQL e resultado físico, ausência de lockfile
ou alteração de entradas, bloqueio de variável não allowlisted e rejeição de
package/macro fora da allowlist. A comparação com dbt OSS 2.0.11 será usada
para o subconjunto que a CLI oficial suporta, em bancos isolados.
