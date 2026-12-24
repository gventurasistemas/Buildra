# Prompt 6 — robustez e reprodutibilidade do gate

## Etapa 1 — referência e artefatos ausentes

O comparador diferencial agora rejeita explicitamente qualquer execução em que
os dois conjuntos de artefatos estejam vazios. Conjuntos diferentes já eram
falha; a ausência bilateral não pode ser confundida com equivalência.

Evidências:

- `DifferentialHarnessNeverPassesWithMissingArtifacts`: aprovado.
- `DifferentialHarnessFailsForExitCodeDagAndArtifactDifferences`: aprovado.
- Build focado Release: 0 avisos e 0 erros.
- Run [#132](https://github.com/gventurasistemas/Buildra/actions/runs/51502219726),
  commit `0946c55`: `unit` e `differential-duckdb` passaram; os jobs legados
  `differential-postgresql` e `differential-sqlserver` permaneceram falhos e
  não foram usados como evidência positiva.

A ausência da referência fixa também permanece coberta por
`ReferenceRunnerNeverFabricatesAnUnavailableReferenceResult` e por
`DifferentialHarnessReportsNotTestedInsteadOfPassingWithoutReference`.

## Etapa 2 — evidência de comandos ausente

O comparador também rejeita execuções sem qualquer evidência de comando em um
dos lados. Isso cobre fixture vazia, execução omitida ou upload de snapshot
sintético: mesmo com snapshots e artefatos iguais, o resultado é `Failed`.

Evidências adicionais no commit `c9f868b`:

- `DifferentialHarnessNeverPassesWithMissingCommandEvidence`: aprovado.
- `DifferentialHarnessNeverPassesWithMissingArtifacts`: aprovado.
- `DifferentialHarnessFailsForExitCodeDagAndArtifactDifferences`: aprovado.
- Run [#133](https://github.com/gventurasistemas/Buildra/actions/runs/51502739943):
  `unit` e `differential-duckdb` passaram; os jobs legados PostgreSQL/SQL
  Server continuam falhos separadamente.

Estado desta etapa: **GO restrito para a proteção contra referência, artefato
ou evidência de comando ausentes**. O Prompt 6 continua aberto até verificar
comparador divergente, cancelamento, checksums/versões e duas execuções
reproduzíveis do gate completo.
