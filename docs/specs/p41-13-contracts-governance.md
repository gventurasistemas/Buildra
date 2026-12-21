# P41.13 — contratos e governança

O host CLI agora carrega `ProjectAdvancedDefinitions` para projetos nativos
antes de parse, compile, plan, run e build. Assim, contratos, access/groups,
exposures e métricas com forma inválida ou referências desconhecidas falham
antes do planejamento ou de qualquer conexão com banco.

TDD: `CliTests.ParseRejectsInvalidGovernanceDefinitionsBeforePlanning` falha
com URL de exposure inválida e confirma exit code 2 e diagnóstico explícito.
`CliTests` passou 19/19; build Release com `--warnaserror` passou 0/0; TRX em
`tests/DataBuildra.Tests/TestResults/p41-13-governance.trx`.

O host também grava `target/governance.json` durante `compile` e `docs`, com
contracts, access, exposures e metrics serializados sob o schema de artefatos.
`CliTests` + `DocumentationTests` passaram 20/20; build Release permanece 0/0.

O runtime agora valida contratos enforced após um `build` bem-sucedido,
consultando o catálogo da relação materializada no mesmo adapter. Relação
ausente, coluna extra, coluna ausente, tipo incompatível ou nulabilidade
enfraquecida falham com diagnóstico antes da publicação dos resultados.
`CliTests` + `AdvancedFeaturesTests` passaram 41/41; build Release permanece
0/0.

O gate de access agora é aplicado ao DAG compilado: cada referência entre
modelos governados é avaliada com `AccessPolicy` usando package e grupo do
caller; referências privadas/protected incompatíveis falham antes de seleção,
conexão ou materialização. `CliTests` passou 19/19 após a integração e o build
Release permanece 0/0.

Fixture física `GovernancePhysicalDiagnostic` passou o fluxo positivo completo
e o negativo com coluna extra: build válido, `governance.json` presente e
rejeição com `Contract validation failed`. A causa anterior era a fixture usar
um caminho bruto como connection string DuckDB; ela agora usa `Data Source=...`.
Build físico também passou a gravar `governance.json`. `CliTests` +
`AdvancedFeaturesTests` passaram 42/42; P41.13 está concluída e P41.14 é a
única etapa ativa.
