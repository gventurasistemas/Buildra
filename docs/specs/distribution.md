# P38 — Distribuição

O CLI é empacotado como ferramenta .NET (`PackAsTool=true`, comando
`databuildra`). Em ambiente limpo local, `dotnet pack` gerou
`DataBuildra.Cli.0.1.0-alpha.1.nupkg`; instalação por `dotnet tool install
--tool-path` a partir de `artifacts` e execução de `databuildra version`
retornaram `0.1.0-alpha.1`. O pacote não foi publicado.

Também foram gerados binários single-file self-contained para `win-x64` e
`linux-x64` em `artifacts/rids/`. O smoke test executado no host Windows
(`DataBuildra.Cli.exe version`) retornou `0.1.0-alpha.1`; o artefato Linux foi
validado por existência e integridade do publish (a execução requer host Linux
ou container Linux).

Checksums SHA-256:

- `win-x64/DataBuildra.Cli.exe`: `621390BEEF31A089D0EA41F3FE82544BFCD4C46C9BC4F450DF9A6242A768E0BA`
- `linux-x64/DataBuildra.Cli`: `D23A42F5093AFF54D24BE976714063E078F979057E7AB35A1BC8CAA8BCE3BA6B`

A suíte `dotnet test DataBuildra.slnx --no-restore --configuration Release`
executou 211 testes aprovados; 8 falhas são suites condicionais que exigem
referência dbt OSS fixa ou `DATABUILDRA_POSTGRES_TEST_CONNECTION`, ausentes
neste ambiente.
