# P41.35 — CLI, diagnóstico e migração

## Smoke executado

- Windows: `version` 0 (114,7 ms no processo publicado), `--help` lista todos
  os comandos e flags, comando desconhecido retorna exit code 2, e
  `compile --log-format json` sobre `examples/sales` retorna JSON e exit code 0.
- Linux: o mesmo artefato `linux-x64` FDD em `mcr.microsoft.com/dotnet/runtime:10.0`
  executou `version` e compilou a fixture em cópia gravável (exit code 0).
- `DataBuildra.Tests` filtrado em `CliTests`: 20/20, cobrindo logs JSON,
  qualidade (exit 1), hooks, seeds, snapshots, freshness, seleção e
  diagnósticos de governança.

## Contratos UX

Comandos offline (`init`, `debug`, `parse`, `compile`, `plan`, `deps`, `list`,
`version`) não abrem conexão. `run`/`build`/`seed`/`snapshot` exigem `--apply`;
assim a compilação/planificação funciona como dry-run sem materialização. Erros
de argumento retornam exit 2 com mensagem acionável; falhas de qualidade usam
exit 1 e logs JSON não incluem segredos. O importador dbt aceita o subconjunto
documentado de projeto/manifest e rejeita artefatos ou relações fora do contrato,
preservando o original para migração segura.

Não foi criado um comando `migrate` destrutivo: a migração é explicitamente
compor `parse/compile/plan` e só aplicar depois de revisar o plano. O help dos
hosts CLI/API/Worker/Scheduler permanece alinhado com capabilities anunciadas;
adapters ausentes falham antes da abertura de sessão.

Os arquivos de saída e comandos estão em `target/performance/p41-35-*` (árvore
ignorada). O smoke Linux usa cópia gravável para não confundir filesystem
read-only com falha do produto.
