# Ambiente de referência oficial do dbt OSS

## Prompt 1 — referência fixada e smoke reproduzível (21/12/2026)

Esta é a referência oficial usada exclusivamente por testes e investigação de
compatibilidade. Ela não é distribuída pelo DataBuildra, não é carregada pelo
produto em runtime e não usa `../dbt-main` como executável ou fonte de
verdade. A cópia local `../dbt-main` continua sendo apenas uma referência de
leitura, quando necessária.

| Item | Valor fixado |
|---|---|
| Projeto/release oficial | `dbt-labs/dbt` `v2.0.11` |
| Commit da release | `32b858a762d6d41c4b254f837fc926587a14c8a2` |
| Asset oficial Windows x64 | `dbt-core-2.0.11-x86_64-pc-windows-msvc.zip` |
| URL do asset | `https://github.com/dbt-labs/dbt/releases/download/v2.0.11/dbt-core-2.0.11-x86_64-pc-windows-msvc.zip` |
| SHA-256 do asset | `34e5455264913b5e1453b9a05f1c3fa580ce63d8ec2613a0fcdc487f2e524bcf` |
| Executável extraído | `dbt.exe` |
| SHA-256 do executável | `79fbca1e125ca12191e57e382e8fe1d188dbae3f593b703639c45441eab739bc` |
| Identidade executada | `dbt-oss 2.0.11` |
| Adapter/banco do smoke | DuckDB / arquivo temporário descartável |
| Fixture versionada | `tests/Fixtures/dbt-reference-smoke` |

### Preparação e verificação

Faça download do asset na URL acima para uma pasta local de ferramentas de
desenvolvimento, confira o SHA-256 e extraia-o. Não salve a distribuição no
repositório. No PowerShell, a verificação completa é:

```powershell
$archive = 'C:\reference-environments\dbt-core-2.0.11-x86_64-pc-windows-msvc.zip'
$exe = 'C:\reference-environments\dbt-core-2.0.11-x86_64-pc-windows-msvc\dbt-core-2.0.11-x86_64-pc-windows-msvc\dbt.exe'
New-Item -ItemType Directory -Force (Split-Path $archive) | Out-Null
Invoke-WebRequest 'https://github.com/dbt-labs/dbt/releases/download/v2.0.11/dbt-core-2.0.11-x86_64-pc-windows-msvc.zip' -OutFile $archive
(Get-FileHash $archive -Algorithm SHA256).Hash
Expand-Archive -LiteralPath $archive -DestinationPath (Split-Path $archive) -Force
.\scripts\verify-dbt-reference.ps1 -ArchivePath $archive -ExecutablePath $exe
```

`scripts/verify-dbt-reference.ps1` falha se o hash do ZIP, o hash do
executável, a versão, qualquer um dos comandos `parse`, `compile` ou `run`, o
SQL compilado, o resultado do modelo ou a imutabilidade da fixture divergirem.
Ele copia a fixture para um diretório temporário, executa o DuckDB naquele
diretório e o remove no final. A evidência derivada é escrita em
`target/reference-environment/smoke-result.json`, que não é versionada.

### Evidência desta execução

Em 21/12/2026, com o asset e executável acima, o smoke passou: `parse`,
`compile` e `run` retornaram código zero; o único modelo compilou para
`select 1 as id, 'reference' as name`; `run_results.json` registrou
`success`; os arquivos de entrada da fixture permaneceram inalterados. A
evidência estruturada produzida foi
`target/reference-environment/smoke-result.json`.

O build Release da solução passou com zero avisos e zero erros. Os testes
focados do projeto `DataBuildra.CompatibilityTests` passaram 3/3, sem
ignorados; eles cobrem comparação normalizada e a recusa explícita de fabricar
um resultado quando a referência não está configurada. Esses testes não são
alegação de paridade adicional.

### Limitações

- Isto fixa uma única referência (Windows x64, dbt OSS 2.0.11 e DuckDB); não
  afirma paridade de outros adapters, comandos ou versões.
- O download depende do GitHub estar acessível. A indisponibilidade de rede é
  falha de infraestrutura, não resultado positivo de compatibilidade.
- A execução do binário no ambiente atual exigiu sair do sandbox de arquivos;
  dentro dele o dbt reportou `Access denied` ao canonicalizar a fixture. O
  smoke não acessa produção nem altera `../dbt-main`.

## Histórico P28.02-HF01 — ambiente de referência

Data: 12/12/2026. Escopo: ferramentas isoladas de desenvolvimento/teste; nenhuma delas é dependência de runtime do DataBuildra. `../dbt-main` permaneceu sem alterações.

## Identidade

| Item | Evidência |
|---|---|
| Referência oficial | `dbt-labs/dbt`, release [`v2.0.11`](https://github.com/dbt-labs/dbt/releases/tag/v2.0.11) |
| Commit da release | `32b858a762d6d41c4b254f837fc926587a14c8a2` (tag anotada localmente como `9e3fd768721d49dbfd89ad4b332ecea88ba5ea85`) |
| Distribuição | `dbt-core-2.0.11-x86_64-pc-windows-msvc.zip`, 62.309.966 bytes |
| SHA-256 publicado/validado do ZIP | `34e5455264913b5e1453b9a05f1c3fa580ce63d8ec2613a0fcdc487f2e524bcf` |
| SHA-256 observado de `dbt.exe` | `79fbca1e125ca12191e57e382e8fe1d188dbae3f593b703639c45441eab739bc` |
| Executável | `E:\03-Projetos\DBT\reference-environments\dbt-core-2.0.11-windows-x64\dbt-core-2.0.11-x86_64-pc-windows-msvc\dbt.exe` |
| Versão executada | `dbt-oss 2.0.11` |

Foi feita cópia Git rasa, separada e em detached HEAD em `E:\03-Projetos\DBT\reference-environments\dbt-v2.0.11`; `git rev-parse HEAD` retornou o commit acima. A release é Apache-2.0 conforme a fonte oficial.

## Correspondência com `../dbt-main`

`../dbt-main` declara `workspace.package.version = "2.0.11"`, mas não é a árvore da tag oficial. Não há `.git` nela. Comparação SHA-256 de todos os arquivos não-.git: cópia local 7.132 arquivos; checkout oficial 4.304; 3.288 exclusivos locais, 460 exclusivos oficiais e 3.726 arquivos comuns com conteúdo distinto. Exemplos: `Cargo.toml` local `871AF1C121414B3AE1F9DAE0C85B1A30BFE601BE825CBDA0832B0A6851A8A126` versus oficial `BC406D2AB27E46E12903C742F7C3140D36370616E8B49C1B96C4B89CD7EA0C11`; `LICENSE` local `AAEC0FC491A8093B76B7301F6168B9AC05B0FD20E8EA717F7D90691B3B7D8772` versus oficial `2A8DCA1A23EFEF740123506FD62111444ACB9BBF629A950340F90C157DFD3A7A`.

Assim, a cópia local só é identificada como um snapshot divergente que declara 2.0.11; a execução diferencial usa a release oficial, com commit e hash verificáveis. O `Cargo.toml` local também aponta forks/pins de `ring`, DataFusion, sqlparser, Arrow e ADBC, mas a ausência de `Cargo.lock` impede reconstrução fiel de suas dependências.

## Execução e limitações

O binário oficial foi executado com `--no-send-anonymous-usage-stats`, perfil local DuckDB e banco descartável fora do repositório. A fixture mínima é `E:\03-Projetos\DBT\reference-environments\fixtures\dbt_v2_0_11_minimal`: um único modelo table `select 1 as id, 'reference' as name`, sem packages. O perfil aponta para `reference.duckdb` nessa própria pasta.

| Comando | Resultado real |
|---|---|
| `dbt --version` | passou: `dbt-oss 2.0.11` |
| `dbt parse` | passou |
| `dbt compile` | passou |
| `dbt run` | passou; driver DuckDB 1.5.4 resolvido pelo binário |
| `dbt build` | passou |
| `dbt test` | exit code 0; aviso `dbt1601 NoNodesSelected`, pois a fixture não declara testes |
| comandos com `--compute inline` | rejeitados pelo artefato: sidecar/service não estão disponíveis; não usados como evidência positiva |

REA tentou `inspect_rust_binary` no `dbt.exe`, mas a ferramenta recusou o arquivo de 275.171.928 bytes por exceder seu limite de 256 MiB. Isto é uma limitação da inspeção estática, não uma falha de integridade: o arquivo ZIP publicado foi verificado antes da extração e o executável foi executado.

## Configuração externa do harness

`ReferenceRunnerOptions.FromEnvironment()` exige:

```text
DATABUILDRA_DBT_REFERENCE_EXECUTABLE
DATABUILDRA_DBT_REFERENCE_PROFILES_DIR
DATABUILDRA_DBT_REFERENCE_DATABASE
DATABUILDRA_DBT_REFERENCE_FIXTURE
DATABUILDRA_DBT_REFERENCE_TARGET=dev
```

O runner não contém caminho de distribuição, mock ou saída fabricada. Ele chama `parse`, `compile`, `run`, `build` e `test`; lê `manifest.json` para o SQL compilado e lê schema/linhas da relação DuckDB materializada. O teste `ConfiguredReferenceRunnerPerformsRealSqlSchemaAndDataComparison` foi executado com essas variáveis e aprovou 4/4 testes do projeto: SQL normalizado, duas colunas (`id`, `name`) e uma linha foram equivalentes ao modelo compilado nativamente pelo `ModelCompiler` e executado no mesmo banco descartável. Essa comparação cobre somente o cenário mínimo, não paridade ampla.

## Evidência adicional P28.05 — whitespace lexical

Foi acrescentado, fora do repositório DataBuildra, o modelo descartável `models/whitespace_comment.sql` na fixture mínima: `select 1 {# ignored lexical comment #} as id`. Com o mesmo executável e perfil, o comando abaixo passou e gerou `select 1  as id` em `target-p28-05/compiled/dbt_v2_0_11_minimal/models/whitespace_comment.sql`:

```text
dbt compile --project-dir <fixture> --profiles-dir <fixture> --target dev --target-path <fixture>/target-p28-05 --no-send-anonymous-usage-stats --log-level error --select whitespace_comment
```

`ConfiguredDbtReferenceAgreesThatCommentsAreLexicallyInvisibleAsync` executou esse comando por configuração externa e passou 2/2 no projeto `DataBuildra.Jinja.CompatibilityTests`: a concatenação de tokens de texto do lexer C# é igual ao SQL compilado após normalização. A CLI não expõe token stream interno, portanto o resultado atesta somente remoção de comentário/whitespace observável; tipos de token e spans continuam validados por testes unitários locais e não são declarados como saída introspectada do dbt.

## Evidência adicional P28.07 — valores

O modelo externo `models/value_semantics.sql` contém `select {{ 1 + 2 }} as whole_value, {{ 2 == 2 }} as equality_value`. `dbt compile --select value_semantics` gerou `select 3 as whole_value, True as equality_value`. O teste configurável `ConfiguredDbtReferenceAgreesOnSelectedValueSemanticsAsync` compara esse resultado com `JinjaValue.Add` e `ValueEquals`; após corrigir a capitalização de booleano para `True`, passou 3/3 no projeto de compatibilidade Jinja. A cobertura diferencial é deliberadamente limitada a esses dois valores até a VM executar expressões completas.

## Evidência adicional P28.10 — fluxo

O modelo externo `models/flow_semantics.sql` exercita `for` sobre texto, `else`, `false and missing` e `true or missing`. `ConfiguredDbtReferenceAgreesOnLoopAndShortCircuitFlowAsync` compilou-o com dbt OSS 2.0.11 e comparou o SQL normalizado com a execução real parser → bytecode → VM. O resultado foi equivalente e o teste configurado passou 4/4; a variável de loop externa foi restaurada pelo teste unitário nativo.

## Evidência adicional P28.11 — filtros e funções

O modelo externo `models/filter_semantics.sql` contém `trim`, `lower`, `upper`, `range(3)` e `join('-')`. `ConfiguredDbtReferenceAgreesOnFiltersAndFunctionAsync` compilou-o com o executável oficial dbt OSS 2.0.11 já identificado neste documento e confrontou o SQL normalizado com a execução parser → bytecode → VM do DataBuildra. O resultado foi equivalente; a suite configurada passou 5/5 em 12/12/2026. Isto comprova somente esse subconjunto observável: os filtros `map`, `select` e `reject` permanecem cobertos por testes nativos de tipos, argumentos e encadeamento, sem alegação diferencial além da fixture publicada.

## Evidência adicional P28.12 — macros

As fixtures externas `macro_semantics.sql`, `macro_scope.sql`, `macro_recursion.sql` e `macro_invalid.sql` foram compiladas pelo dbt OSS 2.0.11. Elas cobrem parâmetros posicionais/nomeados/defaults, `{% call %}` com `caller()`, escopo local, recursão finita e argumento nomeado desconhecido. Os testes configuráveis confrontaram cada SQL normalizado com parser → bytecode → VM do DataBuildra; passaram 8/8 em 12/12/2026. A comparação encontrou e corrigiu uma divergência: `only(other='x')` não falha no dbt; resulta em parâmetro `undefined` e saída vazia. Profundidade máxima de recursão e argumentos duplicados/excedentes têm cobertura negativa nativa, sem alegação de mensagem de erro idêntica até P28.15.

## Limites

- A referência executável é a release oficial, não a cópia local divergente.
- A execução usa DuckDB e um único modelo; demais adapters e cenários continuam `not-tested`.
- O arquivo descartável `reference.duckdb` deve ser removido/recriado pelo ambiente de testes entre execuções independentes.
- Não foram instalados Rust nem Python; nenhum deles foi adicionado ao produto.
