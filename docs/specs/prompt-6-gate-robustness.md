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

## Etapa 3 — divergência e cancelamento

O comparador já rejeita divergência deliberada de SQL, schema, linhas e erro
por `ComparatorReportsDeliberateSqlSchemaRowAndErrorDivergences`. O runner
também verifica cancelamento antes de iniciar um job:
`ReferenceRunnerHonorsCancellationBeforeStartingAJob` foi aprovado.

No Run [#134](https://github.com/gventurasistemas/Buildra/actions/runs/51503326969),
commit `36e2088`, `unit` e `differential-duckdb` passaram novamente. Os jobs
legados PostgreSQL/SQL Server falharam separadamente.

Estado desta etapa: **GO restrito para rejeição de divergência e cancelamento
pré-execução**. Permanecem pendentes checksums/versões, fixture vazia
operacional, cancelamento durante execução e duas execuções completas no mesmo
commit.

## Etapa 4 — checksums e versões fixadas

Foi auditado que `parity-differential.yml` e `p41-release-gate.yml` usam as
mesmas URLs HTTPS fixas e os mesmos SHA-256 para dbt OSS 2.0.11 e MiniJinja
2.5.0. O script `scripts/prepare-gate-references.ps1` valida o formato dos
pares URL/hash, calcula `Get-FileHash` antes da extração e rejeita versões
diferentes dos executáveis.

Evidência verificável:

- auditoria estática local dos dois workflows e do script: aprovada;
- Run [#134](https://github.com/gventurasistemas/Buildra/actions/runs/51503326969),
  commit `36e2088`: `differential-duckdb` passou após a provisão da referência;
- valores fixados: dbt `BF468F6F43F6D64EB636C2DD9DEB7D1EB17F7C57A09D509C0836B44C60688B4C`
  e MiniJinja `C65F1610F6BCC4C73B5C219505E3FD1D8D074840ACF3D83FADDF18F424E639D3`.

Estado desta etapa: **GO restrito para identidade fixada e verificação de
checksum/versão no provisionamento**. Permanecem pendentes fixture vazia
operacional, cancelamento durante execução e duas execuções completas no mesmo
commit.

## Etapa 5 — fixture vazia e cancelamento durante execução

O `ReferenceRunner` agora encerra a árvore do processo quando o cancelamento
ocorre durante leitura de stdout/stderr ou espera de saída. Foram adicionados
testes para cancelamento durante processo real e para rejeição operacional de
fixture vazia. O teste de fixture vazia exige a referência dbt provisionada e é
omitido no host local quando as variáveis da referência não existem; essa
limitação não transforma o caso em evidência positiva.

Evidência local:

- build Release focado: 0 avisos e 0 erros;
- testes focados: 3/3 aprovados, incluindo cancelamento pré-início,
  cancelamento durante execução e o caminho de fixture vazia condicionado à
  disponibilidade da referência;
- a comparação diferencial continua rejeitando ausência de comandos/artefatos
  como `Failed`, e ausência de referência continua explicitamente `NotTested`.

No Run [#51504644036](https://github.com/gventurasistemas/Buildra/actions/runs/51504644036),
commit `75a86c2`, o job `differential-duckdb` passou com 32/32 testes, zero
ignorados, após provisionar dbt 2.0.11 com a referência fixa. Assim, a fixture
vazia foi exercitada no runner remoto e não foi promovida a `Passed`; o teste
passou porque a execução operacional foi rejeitada como esperado. Os jobs
legados PostgreSQL/SQL Server falharam separadamente.

Estado desta etapa: **GO restrito para fixture vazia rejeitada e cancelamento
durante execução no runner**. Permanecem pendentes duas execuções completas
reproduzíveis no mesmo commit.

## Etapa 6 — reprodutibilidade do escopo diferencial aprovado

O job `differential-duckdb` foi executado duas vezes no mesmo commit `75a86c2`
no Run [#51504644036](https://github.com/gventurasistemas/Buildra/actions/runs/51504644036):
tentativa 1 e tentativa 2 passaram ambas com 32/32 testes e zero ignorados,
incluindo fixture vazia, cancelamento e as comparações diferenciais existentes.
Os jobs PostgreSQL/SQL Server específicos aprovados também passaram nas duas
tentativas quando aplicáveis.

O workflow global permaneceu `failure` nas duas tentativas porque os jobs
legados `differential-postgresql` e `differential-sqlserver` falharam. Essa
falha não foi convertida em sucesso nem misturada à evidência positiva do
escopo DuckDB/proteções do gate.

Estado desta etapa: **GO restrito para reprodutibilidade do escopo diferencial
DuckDB aprovado**. **NO-GO para gate global**, enquanto os jobs legados não
forem corrigidos ou formalmente retirados do escopo com evidência revisada.

## Fechamento do Prompt 6

Os jobs legados foram corrigidos sem alterar os motores ou fabricar evidência:
os perfis nativos passaram a usar `adapter`, os perfis dbt gerados foram
passados ao workspace do helper e as variáveis de conexão foram definidas no
passo de comparação. No Run
[#51592699951](https://github.com/gventurasistemas/Buildra/actions/runs/51592699951)
(commit `1fec283`), as tentativas 1 e 2 passaram globalmente com 10/10 jobs,
incluindo PostgreSQL, SQL Server, DuckDB, unit e os cenários específicos.

Estado do Prompt 6: **GO técnico restrito para robustez e reprodutibilidade do
gate completo**. Isso não é uma declaração de paridade universal nem de
release público; o Prompt 7 permanece pendente para auditoria técnica e de
release.
