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

Estado desta etapa: **GO restrito para a proteção contra referência/artefato
ausentes**. O Prompt 6 continua aberto até verificar erro de comando, fixture
vazia, comparador divergente, cancelamento, checksums/versões e duas execuções
reproduzíveis do gate completo.
