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
- lockfiles encontrados no workspace: 29 `packages.lock.json` NuGet e 1
  `package-lock.json` npm (30 lockfiles de dependência no total);
- SBOM CycloneDX JSON em `output/prompt-7-sbom/DataBuildra-prompt-7.json`, com 65 componentes e metadados de licença em todos;
- SHA-256 do SBOM: `3BA366C60C3AE5A1171E211AB392B98710723742BBC1B01976D73D17AB2C94FE`;
- arquivos `LICENSE`, `NOTICE`, `THIRD-PARTY-NOTICES.md` e inventário jurídico existem;
- rollback existente: `rollback_ok=true`, hashes `before` e `after` iguais.

Riscos/bloqueios: a contagem foi reconciliada como 29 lockfiles NuGet mais 1
lockfile npm; assinatura/proveniência externa e revisão jurídica humana
continuam ausentes.

## Etapa 4 — empacotamento dry-run e instalação limpa

Foi executado `dotnet pack src/DataBuildra.Cli/DataBuildra.Cli.csproj
--configuration Release --no-build --no-restore --output
output/prompt-7-pack`, sem publicação. O resultado foi um único pacote:
`DataBuildra.Cli.0.1.0-alpha.1.nupkg`, com 132.270.472 bytes e SHA-256
`419BBD80425CE54E39C49C2807674297C385E54F6214DC373E197F97F829FED0`.

O script existente `scripts/install-smoke.ps1` passou em cache NuGet vazio no
Windows: instalou o pacote local, executou `version` (`0.1.0-alpha.1`), gerou
`help`, compilou a fixture `examples/sales` com 3 modelos, verificou a criação
de `target/compiled` e desinstalou o tool. A evidência está em
`output/prompt-7-pack/install-evidence-2/result.json`, com
`install_compile_uninstall=passed` e o mesmo SHA-256 do pacote.

Este smoke é local e Windows-only; não substitui os jobs Linux/Windows do gate
remoto, o smoke Docker, a verificação de proveniência OIDC nem a execução dos
45 testes condicionais que dependem de referências/banco ausentes.

## Etapa 5 — gate remoto de instalação, Docker e proveniência

O workflow manual [P41 release gate run
51595373825](https://github.com/gventurasistemas/Buildra/actions/runs/51595373825)
foi executado no commit exato `f0bb0a4fbfc7c94041f4f06c543638721b7d45d4`.
Todos os jobs passaram: `build-test`, `clean-install (ubuntu-latest)`,
`clean-install (windows-latest)`, `docker-smoke` e `provenance`.

O gate remoto executou 5 TRX, totalizando **425/425 aprovados, 0 ignorados**:
16, 79, 32, 14 e 284 testes por assembly. As instalações limpas passaram nos
dois sistemas, com instalação, `version`, `help`, compilação e desinstalação.
O Docker smoke também passou. O pacote candidato remoto teve SHA-256
`D74F68143B457F6219BF6062060905FE6887BBEE08CCC7ADF969F9672348B506`, registrado
em `cli-candidate/SHA256.json`; os dois `result.json` de instalação confirmam
esse mesmo hash.

`provenance-verification/verification.json` confirma a atestação SLSA/OIDC do
workflow `.github/workflows/p41-release-gate.yml`, do repositório e do commit
`f0bb0a4`, em runner hospedado pelo GitHub. Os digests dos artefatos preservados
foram: `gate-results` `sha256:495b4fea782d78c0ab6907dbd5b3b993bcd52979fbfc80ba93c86cb3b2c62f9e`,
`cli-candidate` `sha256:62df9fc52c4783a1fb7e4d79a5c81a4c453a501a478d714cf782d6e4b160e00b`,
`install-ubuntu-latest` `sha256:5bb570115abcbb9b3e78aeca03c9651ef6ef61f8b80aec95ee065af9c8e3babf`,
`install-windows-latest` `sha256:459a33b877f7d704eff366a4c28906d73dda1ee59d21589ba7caed2b426541b9`,
`docker-smoke-logs` `sha256:1c28569b98d570a1b1638c4496788a57a4e5c6f15f3f6be3d61048c8f26277fb` e
`provenance-verification` `sha256:a5489817227c659c0a3a6978bf539823eb98feb147db8416a99863b03b5d2a13`.

Este resultado fecha os gates técnicos do Prompt 7 no escopo executado, mas não
é uma declaração de paridade: os 425 testes são a suíte do release gate, e a
decisão de paridade continua separada da decisão de release público. Revisão
jurídica/marca humana continuam pendentes.
