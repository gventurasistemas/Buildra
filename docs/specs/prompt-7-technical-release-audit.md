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

## Etapa 3 — supply chain, SBOM, licenças e integridade

Evidências executadas no host local:

- vulnerabilidades NuGet: exit 0, 28 projetos analisados e 0 entradas de advisory;
- lockfiles NuGet encontrados no workspace: 29;
- SBOM CycloneDX JSON em `output/prompt-7-sbom/DataBuildra-prompt-7.json`, com 65 componentes e metadados de licença em todos;
- SHA-256 do SBOM: `3BA366C60C3AE5A1171E211AB392B98710723742BBC1B01976D73D17AB2C94FE`;
- arquivos `LICENSE`, `NOTICE`, `THIRD-PARTY-NOTICES.md` e inventário jurídico existem;
- rollback existente: `rollback_ok=true`, hashes `before` e `after` iguais.

Riscos/bloqueios: P41.36 afirma 30 lockfiles, mas a árvore atual contém 29;
a contagem precisa ser reconciliada. Assinatura/proveniência externa e revisão
jurídica humana continuam ausentes.
