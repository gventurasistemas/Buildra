# P41.12 — macros e packages

O runtime existente cobre namespaces, macros de projeto, `adapter.dispatch`,
filtros, conflitos e packages locais. Nesta retomada, `PackageResolver` passou
a aceitar somente requests remotos explicitamente declarados como `source:
remote`, com URL HTTPS absoluta e hash SHA-256 de 64 caracteres.

O download usa limite de 16 MiB, timeout de 30 segundos, valida o hash antes da
extração e extrai em `target/packages/<name>/<version>`. Cada entrada do ZIP é
normalizada e precisa permanecer dentro do diretório de destino; Git, HTTP,
paths absolutos, traversal e packages sem pin continuam rejeitados. O lockfile
continua determinístico e a resolução transitiva exige versões exatas.

Evidência atual:

- Build Release `--no-restore --warnaserror -m:1`: 0 avisos, 0 erros.
- `PackageResolverTests`: 6/6, incluindo rejeição de remote sem HTTPS/hash;
  TRX em `tests/DataBuildra.Tests/TestResults/p41-12-remote-validation.trx`.
- `PackageResolverTests`: 7/7 após fixture ZIP controlada por `HttpClient`,
  cobrindo download, hash e extração em `target/packages`; TRX em
  `tests/DataBuildra.Tests/TestResults/p41-12-remote-positive.trx`.
- `DbtJinjaRendererTests`: 16/16.

O aceite de P41.12 está concluído no escopo publicado: a fixture remota
controlada valida o pipeline completo e a suíte diferencial dbt OSS passou
11/11 nos cenários de macros/Jinja relacionados. Isso não constitui alegação
de paridade universal com registries externos; essa limitação permanece
explícita. P41.13 passa a ser a única etapa ativa.
