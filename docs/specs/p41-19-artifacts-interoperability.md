# P41.19 — Artefatos e interoperabilidade

## Contrato implementado

Os artefatos nativos v1 `manifest.json`, `run_results.json`, `catalog.json`,
`sources.json` e `lineage.json` são validados antes da escrita. `catalog` e
`sources` agora exigem `schema_version` e o array `sources`; o CLI `docs` grava
ambos. A escrita usa arquivo temporário no mesmo volume, substituição atômica,
redaction recursiva de chaves sensíveis e um lock por destino para concorrência
no mesmo processo.

`DbtArtifactImport` continua deliberadamente restrito ao manifest dbt v12 e
`DbtArtifactExport.Manifest` produz o subconjunto suportado (modelos, relações e
dependências). O export é validado por round-trip pelo importador; relações de
três partes, versões desconhecidas e nós incompletos continuam rejeitados.

## Evidência TDD/REA

- `ArtifactTests`: 10/10 em Release, cobrindo fixtures, round-trip nativo/dbt,
  schema validation, corrupção JSON, redaction, 25.000 fontes e 24 escritas
  concorrentes sem arquivos temporários residuais.
- `dotnet build DataBuildra.slnx -c Release --no-restore --warnaserror -m:1`:
  0 avisos / 0 erros.
- O teste de arquivo grande valida 25.000 entradas e o resultado persistido;
  a medição de alocação de memória permanece registrada no benchmark de seeds
  P41.17, pois a API pública de artefatos recebe JSON já serializado.

Parquet não foi introduzido: não há requisito de interoperabilidade tabular nem
consumidor no escopo atual.
