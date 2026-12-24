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
