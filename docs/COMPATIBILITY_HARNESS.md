# P28.02 — Infraestrutura de testes diferenciais

## Extensão da demanda de paridade — Prompt 2 (21/12/2026)

O contrato do harness passou a expor `DifferentialExecution`: snapshot
(SQL, schema, linhas e erro), comandos com exit code/stdout/stderr, DAG e
hashes SHA-256 dos artefatos gerados. `DifferentialHarness.Compare` devolve
somente `Passed`, `Failed` ou `NotTested`: qualquer exit code não-zero,
divergência de snapshot, DAG ou conjunto de artefatos produz `Failed`; uma
referência indisponível deve ser registrada por `NotTested`, nunca como êxito.

`ReferenceRunner.RunWithEvidenceAsync` agora captura esses dados a partir da
execução real do dbt OSS. O teste configurado mínimo passou contra dbt OSS
2.0.11 e confirmou cinco comandos (`parse`, `compile`, `run`, `build`,
`test`) com exit code zero, presença de `manifest.json` e hashes dos artefatos.
Os testes unitários do harness também cobrem falhas simultâneas de exit code,
DAG e conjunto de artefatos, além de `NotTested`.

O cenário CLI-to-CLI `ImportedDbtProjectRunsThroughBothClisWithEquivalentDagSqlDataAndTestsAsync`
agora alimenta o harness com bancos DuckDB e diretórios de saída distintos
(`reference-target` e `target`). A comparação de SQL, schema e linhas passa,
mas o relatório completo é `Failed` porque o DAG e o conjunto de artefatos não
são idênticos. Essa diferença é a evidência esperada: foi capturada e exposta,
não normalizada nem convertida em alegação de paridade.

## Normalização segura — Prompt 3 (21/12/2026)

`CompatibilityNormalizer` permite somente: finais de linha e espaço terminal
de SQL; remoção explícita do catalog temporário DuckDB informado pelo arquivo
de banco; ordem de linhas via multiset; ordem de arestas via ordenação; e
instantes `DateTime`/`DateTimeOffset` convertidos para UTC. Não colapsa
whitespace interno, não remove qualificadores desconhecidos e não normaliza
tipos, valores, multiplicidade, dependências ou conjuntos de artefatos.

Seis testes focados aprovados cobrem equivalência de whitespace/UTC e rejeição
de qualificador não autorizado, além das divergências de SQL/schema/linhas,
DAG, artefatos e exit code.

## Componentes entregues

O projeto `DataBuildra.CompatibilityTests` foi incluído em `DataBuildra.slnx`. Ele contém:

- `CompatibilitySnapshot` para SQL compilado, schema (nome/tipo/nulabilidade), linhas, multiplicidade e erro;
- `CompatibilityComparer`, que normaliza finais de linha SQL e compara schemas, multiset de linhas preservando `null` e multiplicidade, e erro normalizado;
- `DataBuildraRunner` para adaptação do executor nativo e `ReferenceRunner` que exige executável dbt configurado e falha explicitamente quando indisponível;
- relatório serializável `CompatibilityReport` e fixture identificada `fixtures/simple_model`;
- testes com resultado equivalente, divergência proposital simultânea em SQL/schema/linhas/erro e referência indisponível.

## Referência e execução

`../dbt-main` continua sendo uma cópia somente leitura, sem `.git` e diferente da árvore oficial apesar de declarar 2.0.11. Suas identidades observáveis são SHA-256 de `Cargo.toml` `871AF1C121414B3AE1F9DAE0C85B1A30BFE601BE825CBDA0832B0A6851A8A126` e de `LICENSE` `AAEC0FC491A8093B76B7301F6168B9AC05B0FD20E8EA717F7D90691B3B7D8772`.

Para a execução diferencial foi recuperada, em diretório externo e exclusivamente de desenvolvimento/teste, a distribuição oficial dbt OSS 2.0.11 para Windows. Ela corresponde ao commit oficial `32b858a762d6d41c4b254f837fc926587a14c8a2`; o ZIP e o executável extraído foram identificados por SHA-256 em `docs/REFERENCE_ENVIRONMENT.md`. Não há dependência de Python, Rust ou dbt no produto DataBuildra.

`ReferenceRunner` recebe `ReferenceRunnerOptions` por variáveis de ambiente, executa o binário diretamente com `parse`, `compile`, `run`, `build` e `test`, lê o `manifest.json` resultante e consulta a relação materializada em DuckDB. Sem a configuração, ele continua lançando `ReferenceUnavailableException`; não produz saída simulada. As variáveis exigidas são `DATABUILDRA_DBT_REFERENCE_EXECUTABLE`, `DATABUILDRA_DBT_REFERENCE_PROFILES_DIR` e `DATABUILDRA_DBT_REFERENCE_DATABASE`; `DATABUILDRA_DBT_REFERENCE_TARGET` e `DATABUILDRA_DBT_REFERENCE_FIXTURE` completam a execução diferencial integrada.

## Resultados reais

| Comando | Resultado |
|---|---|
| `dotnet restore DataBuildra.slnx` | Aprovado; novo projeto restaurado. |
| `dotnet build DataBuildra.slnx --configuration Release --warnaserror` | Aprovado; 0 avisos/0 erros. |
| `dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore` | Aprovado; 149/149 testes nativos e 4/4 testes do harness. |
| `dotnet test tests/DataBuildra.CompatibilityTests/DataBuildra.CompatibilityTests.csproj --configuration Release --no-restore` com as variáveis de referência | Aprovado; 4/4, incluindo SQL, schema e linhas contra dbt OSS 2.0.11. |

## Resultado e limites

P28.02 satisfaz o aceite: há executável isolado, identidade da release/commit e protocolo repetível para a fixture mínima. O único cenário real aprovado compara um modelo tabular sem dependências. Ele não constitui alegação de paridade de Jinja, macros, adapters, artefatos ou dbt v1; essas lacunas continuam explicitamente `not-tested` até as etapas correspondentes.
