# P01 — Inventário REA da referência dbt

Data da coleta: 09/12/2026. Escopo: inventário de arquivos e metadados em modo somente leitura. Este documento não afirma compatibilidade, não reproduz código da referência e não descreve ainda fluxos comportamentais; isso pertence a P02.

## Referências inventariadas

| Referência esperada | Localização | Estado | Evidência |
|---|---|---|---|
| dbt v2 | `E:/03-Projetos/DBT/dbt-main` | Disponível para leitura | `Cargo.toml` declara workspace Cargo, edição `2024` e versão `2.0.11`. |
| dbt v1 | Não fornecida neste workspace | Indisponível | Não há diretório local alternativo, branch ou metadado Git para selecionar `1.latest`. |

O diretório `dbt-main` não contém `.git`. Portanto, `git rev-parse HEAD` não pode produzir um commit fixado. Para tornar uma comparação diferencial rastreável em P28, será necessário receber uma cópia com metadados Git ou uma origem/commit verificável. Como identidade observável desta cópia, registram-se os hashes SHA-256 abaixo.

| Arquivo | SHA-256 |
|---|---|
| `Cargo.toml` | `871AF1C121414B3AE1F9DAE0C85B1A30BFE601BE825CBDA0832B0A6851A8A126` |
| `pyproject.toml` | `1AAF0A5DB85224692BD1F3F8E672D66A56C6982FCA9D1B4BC27242FAB85F1A1F` |
| `LICENSE` | `AAEC0FC491A8093B76B7301F6168B9AC05B0FD20E8EA717F7D90691B3B7D8772` |

## Licença e tecnologia observadas

- `LICENSE` inicia com **Apache License, Version 2.0, January 2004**. Isso é uma observação do arquivo; eventual reutilização exige análise específica de avisos, autoria, alterações e compatibilidade, conforme o gate legal do projeto.
- `Cargo.toml` lista um workspace Rust e declara edição 2024/versão 2.0.11.
- `pyproject.toml` identifica o pacote `dbt-core`, declara `requires-python >=3.9` e classifica Rust. Há fontes Rust e Python na árvore. Isso não autoriza nem exige qualquer dependência de Python, Rust ou dbt no produto DataBuildra.
- A referência não foi compilada, executada, alterada, copiada ou publicada nesta etapa.

## Inventário de módulos

Foram encontrados 91 diretórios `crates/*` com `Cargo.toml`. Os agrupamentos abaixo são somente um índice de investigação baseado nos nomes de crates; P02 deve confirmar responsabilidades, símbolos e fluxos a partir do código.

| Grupo de investigação | Crates observados |
|---|---|
| Entrada, CLI e configuração | `dbt-main`, `dbt-clap-core`, `dbt-profile`, `dbt-profile-schemas`, `dbt-loader`, `dbt-parser`, `dbt-init`, `dbt-deps`, `dbt-flags`, `dbt-env` |
| Compilação, templates e SQL | `dbt-compilation`, `dbt-jinja-ctx`, `dbt-jinja-filters`, `dbt-jinja-vars`, `dbt-jinja-utils`, `dbt-sql-base`, `dbt-sql-keywords`, `dbt-sqlparser-compat`, `dbt-common` |
| Grafo, seleção e estado | `dbt-dag`, `dbt-selector-parser`, `dbt-state`, `dbt-defer`, `dbt-index-core`, `dbt-lineage-core` |
| Runtime e tarefas | `dbt-runtime`, `dbt-runtime-macros`, `dbt-tasks-core`, `dbt-tasks-sa`, `dbt-scheduler`, `dbt-cancel`, `dbt-lease`, `dbt-handles` |
| Adapters e conectividade | `dbt-adapter`, `dbt-adapter-core`, `dbt-adapter-engine`, `dbt-adapter-sql`, `dbt-adbc`, `dbt-df-providers`, `dbt-datafusion-errors` |
| Metadados, artefatos e documentação | `dbt-metadata`, `dbt-metadata-parquet`, `dbt-artifact-download`, `dbt-docs-core`, `dbt-docs-server`, `dbt-schemas`, `dbt-schemas-core`, `dbt-schema-store` |
| Qualidade, fontes e formatos | `dbt-freshness`, `dbt-csv`, `dbt-agate`, `dbt-metricflow`, `dbt-classification-types` |
| Segurança, telemetria e suporte | `dbt-auth`, `dbt-file-security`, `dbt-login`, `dbt-platform`, `dbt-platform-auth`, `dbt-telemetry`, `dbt-tracing`, `dbt-error`, `dbt-path` |
| Testes e distribuição | `dbt-test-primitives`, `dbt-test-utils`, `dbt-test-containers`, `dbt-sa-adapter-tests`, `dbt-ci`, `dbt-dist`, `dbt-dist-classify` |

Outros crates observados incluem `dbt-base`, `dbt-features`, `dbt-pse`, `dbt-skills`, `dbt-tracked-stmt`, `dbt-tui-progress`, `dbt-vortex`, `proto-rust`, `proto-rust-macros`, `vortex-client`, `vortex-events`, `adbc-record-replay` e o conjunto `minijinja` sob `crates/dbt-jinja/`.

## Inventário de testes e fontes

| Medida de caminho | Resultado | Limite da evidência |
|---|---:|---|
| Arquivos Rust (`*.rs`) | 1.688 | Contagem de caminhos, não testes executados. |
| Arquivos Python (`*.py`) | 57 | Contagem de caminhos, não teste de runtime. |
| Caminhos Rust com convenção de teste | 175 | Heurística por diretórios/nomes `test` ou `tests`; não contabiliza módulos de teste embutidos com precisão. |
| Caminhos Python com convenção de teste | 31 | Mesma limitação de heurística. |
| Crates com manifesto | 91 | Contagem de diretórios em `crates/*` que possuem `Cargo.toml`. |

Exemplos de suites/caminhos observados, a investigar por contrato nas próximas etapas: `crates/dbt-parser/src/tests.rs`, `crates/dbt-profile/tests/resolve_test.rs`, `crates/dbt-loader/tests/macros/aggregated_tests.rs`, `crates/dbt-adbc/tests/dbt_adbc_tests.rs`, `crates/dbt-jinja/minijinja/tests/test_parser.rs`, `crates/dbt-test-utils/tests/dbt_test_utils_tests.rs` e `crates/dbt-sa-python/tests/integration/test_commands.py`.

## Evidências, confiança e lacunas

| Item | Fonte e símbolo/caminho | Confiança | Lacuna / ação posterior |
|---|---|---|---|
| Versão e edição do workspace | `Cargo.toml`, `[workspace.package]` | Observado | Não há commit Git para fixar a cópia. |
| Licença | `LICENSE` | Observado | P04 deve produzir o inventário jurídico próprio; este registro não é parecer jurídico. |
| Organização por crates | `crates/*/Cargo.toml` | Observado | Responsabilidades não foram inferidas como comportamento; P02 deve confirmar símbolos e fluxos. |
| Testes disponíveis | Caminhos `*.rs`/`*.py` com convenções de teste | Observado, cobertura parcial | Não foram executados; é preciso selecionar suites e ambiente em etapas futuras. |
| dbt v1 | Ausência de referência local | Observado | Obter fonte/commit autorizado antes de qualquer comparação v1. |

## Reprodutibilidade da coleta

Os fatos deste inventário foram obtidos por comandos de leitura: `Get-Content` para `Cargo.toml`, `pyproject.toml` e `LICENSE`; `Get-FileHash -Algorithm SHA256`; `Get-ChildItem` para manifestos de crates; e `rg --files` para inventários de extensão e caminhos de teste. Nenhum comando foi executado dentro da referência e nenhum arquivo dela foi modificado.

## Relação com DataBuildra

Não houve alteração de código C# nesta etapa. A referência serve apenas como evidência arquitetural/comportamental futura. DataBuildra preserva sua implementação nativa em C#/.NET 10 e não obtém dependências runtime da árvore analisada.
