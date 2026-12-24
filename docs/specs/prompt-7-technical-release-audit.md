# Prompt 7 — auditoria técnica e de release

## Etapa 1 — restore locked e build Release

No workspace da branch `feat/postgres-snapshot-parity-fixture`, o restore
locked e o build Release foram executados sem alterar `../dbt-main`:

- `dotnet restore DataBuildra.slnx --locked-mode --ignore-failed-sources`: exit
  0;
- `dotnet build DataBuildra.slnx --configuration Release --no-restore
  --warnaserror -p:NuGetAudit=false -m:1`: exit 0;
- resultado: 0 avisos e 0 erros.

Esta é uma evidência local do commit `62c3d2c`; ainda não é aceite de release.
Permanecem pendentes a suíte completa configurada, supply chain, licenças/SBOM,
instalação/smoke, empacotamento dry-run, integridade e decisão humana de
publicação.

## Etapa 2 — suíte completa no host local

Comando executado:

`dotnet test DataBuildra.slnx --configuration Release --no-build --no-restore
--results-directory output/prompt-7-full-tests --logger
"trx;LogFileName=prompt-7-full.trx"`

Resultado real: **380 aprovados, 45 falhos, 0 ignorados, 425 totais**.

- `DataBuildra.Jinja.Tests`: 79/79 aprovados;
- `DataBuildra.Jinja.Dbt.Tests`: 16/16 aprovados;
- `DataBuildra.Jinja.CompatibilityTests`: 1/14 aprovado; 13 falhos por
  `DATABUILDRA_MINIJINJA_REFERENCE_EXECUTABLE`/referência dbt ausentes;
- `DataBuildra.CompatibilityTests`: 12/32 aprovados; 20 falhos por referência
  dbt fixa ausente;
- `DataBuildra.Tests`: 272/284 aprovados; 12 falhos por
  `DATABUILDRA_POSTGRES_TEST_CONNECTION` ausente.

O TRX foi preservado em `output/prompt-7-full-tests/prompt-7-full.trx`, mas o
host local não satisfaz os pré-requisitos de referência e banco físico. Isso é
falha de infraestrutura documentada, não evidência de aprovação nem motivo
para marcar os testes como ignorados.
