# P28.29 — auditoria diferencial

## Referência e método

O auditório usa exclusivamente o executável oficial dbt OSS 2.0.11 identificado
em `docs/REFERENCE_ENVIRONMENT.md`; `../dbt-main` continua leitura somente. As
fixtures devem ser sintéticas, temporárias e usar bancos DuckDB separados para
referência e candidato. Um cenário só é aprovado quando registra comando,
versão, SQL normalizado, DAG/configuração aplicável, schema, multiset de dados
e erro normalizado quando o comportamento é negativo.

## Inventário inicial real

| Área | Cenário executado | Estado |
|---|---|---|
| compile/run/build/test, SQL, schema e dados | `simple_model` via `ReferenceRunner` | aprovado, escopo mínimo |
| incremental `delete+insert` | duas execuções DuckDB, dbt versus adapter nativo | aprovado |
| DAG/configuração e dados agregados | dois modelos com `ref`, `table` e multiplicidade | aprovado em DuckDB |
| seeds | CSV `id`/`bool`/`double`, `dbt seed` versus carga nativa | aprovado em DuckDB |
| snapshot SCD2 check | duas versões e estado ativo, dbt snapshot versus nativo | aprovado em DuckDB |
| teste `not_null` e recuperação | falha e reparo por `dbt build` versus qualidade nativa | aprovado em DuckDB |
| tipos/multiplicidade fora dos cenários acima | não há comparação publicada | pendente |
| PostgreSQL e SQL Server | sem adaptador dbt configurado/instância SQL Server descartável | não executado |

Os itens pendentes não contam como aprovados. A expansão desta matriz é o
trabalho ativo de P28.29; esta página não declara equivalência geral.

O cenário DAG/configuração é uma fixture temporária `p2829_reference`: dbt
executa `build`; o teste lê `manifest.json` para comparar os nós, a dependência
e `materialized=table`. DataBuildra compila os mesmos modelos com o dialeto
DuckDB, materializa-os em outro arquivo DuckDB e compara schema e multiset do
agregado. A primeira execução revelou quoting SQL Server (`[schema].[name]`)
no compile offline para DuckDB; a correção passou a propagar o adapter do
profile para o `DbtJinjaContext` e usar quoting de aspas duplas fora de SQL
Server. O teste passou contra dbt OSS 2.0.11.

O cenário de seed usa a mesma CSV temporária e compara schema e multiset após
`dbt seed` e `DuckDbAdapter.ReplaceSeedAsync`. A primeira execução identificou
que o dbt-duckdb infere `INTEGER` para valores de 32 bits, enquanto o candidato
usava `BIGINT`; a inferência nativa agora escolhe `INTEGER` antes de `BIGINT`.

O cenário de snapshot grava duas versões da mesma chave usando `check` em dbt
e no adapter nativo. A comparação normaliza os nomes diferentes de colunas de
vigência para `id`, `checksum` e `active`, e valida schema e multiset, sem
alegar identidade do formato físico interno.

O cenário negativo cria `id = NULL`, exige `not_null` por `dbt build` e pelo
contador de qualidade nativo, depois troca o modelo por `id = 1` e executa
novamente ambos. A falha inicial e a recuperação posterior foram observadas;
o processo não compara a redação dos diagnósticos, apenas o resultado
operacional e as violações.
