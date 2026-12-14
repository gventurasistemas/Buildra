# P28.26 — seeds, snapshots e freshness

## REA inicial

`SeedCsv` valida caminho, cabeçalho, aspas, cardinalidade e hash; o CLI lê
arquivos, mas executa seed somente via `SqlServerAdapter` e schema fixo.
`SnapshotEngine` implementa SCD2 puro para check e timestamp, porém não está
integrado à CLI/Engine ou a um adapter físico. `FreshnessEvaluator` calcula SLA
e SQL Server consulta `MAX(loaded_at)`, mas não há comando de freshness nem
validação física multi-adapter.

## Critérios de implementação

- seed deve usar schema/profile escolhido, tipos configuráveis ou inferidos,
  transação e repetição sem duplicação nos adapters suportados;
- snapshot deve ter execução física SCD2 timestamp/check, UTC, deleção
  explícita e reexecução idempotente;
- freshness deve consultar fonte física, reportar SLA/futuro/nulo e não tratar
  fonte indisponível como sucesso;
- os cenários físicos devem usar somente bancos descartáveis e registrar os
  limites por adapter.

## Contrato concluído

`databuildra snapshot --apply` consome `snapshots.<nome>` com `source_sql`,
`unique_key`, `strategy` (`check` ou `timestamp`), a coluna `check_column` ou
`updated_at`, destino `schema`/`table` e `delete_policy`. O loader rejeita
definições incompletas. DuckDB e PostgreSQL criam o histórico vazio por CTAS
somente com chave, coluna de mudança e metadados SCD2, sempre em transação.
Timestamp só fecha a versão ativa quando o valor recebido é estritamente maior;
valor atrasado é idempotentemente ignorado. Check fecha quando o checksum muda.

O comando `freshness` lê fontes declaradas com política e devolve resultado
UTC de SLA; `seed --apply` usa o schema do profile. SQL Server permanece sem
evidência física nesta etapa por não haver instância descartável autorizada;
não é alegada paridade diferencial dbt para seeds ou snapshots.
