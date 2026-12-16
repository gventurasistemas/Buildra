# P41.11 — importação de projetos dbt

O `ProjectLoader` nativo já valida perfis SQL Server e PostgreSQL. O
`DbtProjectImporter` lê targets, vars, modelos, fontes, propriedades e macros,
mas o `DbtProjectLoader` executável ainda aceita somente outputs DuckDB locais;
essa rejeição é explícita para evitar conexão ou credencial implícita.

A expansão para PostgreSQL e SQL Server permanece em andamento. Nenhuma
equivalência física é declarada antes de fixtures CLI e bancos descartáveis
serem executados.

## Implementação e evidência da retomada

`DbtProjectLoader` agora aceita targets `postgres`/`postgresql` e
`sqlserver`/`mssql`, converte os campos do profile em connection strings
parametrizadas pelo adapter, suporta `connection_string` explícita e resolve
`env_var()` somente quando o nome está na allowlist recebida pelo chamador.
SQL Server também aceita `windows_login`/`trusted_connection`; tipos fora do
subconjunto falham com diagnóstico explícito. A validação de caminho DuckDB
usa a fronteira do diretório, inclusive em diretórios irmãos com prefixo igual.

Evidências reproduzíveis:

- Build Release com `--no-restore --warnaserror -m:1`: 0 avisos, 0 erros.
- `DbtProjectImporterTests` focados: 6/6, sem ignorados; TRX em
  `tests/DataBuildra.Tests/TestResults/p41-11-server-profiles.trx`.
- Fixture `tests/Fixtures/p41-11-dbt-postgres`: `debug` e `compile` CLI
  passaram; PostgreSQL 17 descartável executou `build --apply`, materializou
  `analytics.orders` e retornou `id = 1`. O container
  `databuildra-p411-postgres` foi removido após a execução.
- Fixture SQL Server foi preparada e o loader compilou o target; a tentativa
  de `debug` na instância local retornou `InvalidOperationException` com o
  resumo do CLI. Sem uma sessão SQL Server autenticável nesta execução, a
  evidência física desse adapter permanece bloqueada e não é contada como
  aceite.

### Revalidação e aceite

Em 15/12/2026 a fixture SQL Server foi repetida com `windows_login: True`,
`Encrypt=True`, `TrustServerCertificate=True`, servidor
`localhost\\SQLEXPRESS02` e banco descartável `DataBuildraP4104`. A causa da
falha anterior era a fixture conter duas barras invertidas literais no servidor;
após corrigir para uma barra, `debug`, `compile` e `build --apply` passaram pela
CLI. O modelo `orders` e seu teste terminaram com sucesso. A execução física
foi feita no banco descartável já usado em P41.04; nenhum arquivo em
`dbt-main` foi alterado.

Com PostgreSQL e SQL Server comprovados por fixtures importadas, o aceite de
P41.11 está concluído. A suíte focada final permanece 6/6 e o build Release
passa com 0 avisos e 0 erros.

## Transição para P41.12

O primeiro requisito seguinte foi auditado sem alterar o código correto:
namespaces, `adapter.dispatch`, filtros, macros locais, conflitos, ciclos,
versões fixas e lock determinístico já estão cobertos por `PackageResolverTests`
5/5 e `DbtJinjaRendererTests` 16/16. P41.12 permanece bloqueada porque o
aceite exige packages remotos autorizados e versionados; `PackageResolver`
rejeita rede/Git por política explícita e não existe no ambiente uma fonte
remota fixada com hash para executar o diferencial. Não se declarou paridade
remota nem se iniciou P41.13.

## Retomada — limite do caminho DuckDB
REA de fonte identificou comparação por prefixo sem separador no caminho do
banco. Contrato: um arquivo em diretório irmão cujo nome começa pelo nome do
projeto deve ser rejeitado antes do carregamento de macros ou de qualquer I/O
no banco. A comparação respeita sensibilidade a caixa do sistema operacional.
O teste RejectsDatabasePathInSiblingWithSamePrefix falhou antes da correção;
após a correção, DbtProjectImporterTests passou 3/3, sem ignorados.
Build Release da solução com --no-restore --warnaserror -m:1 passou 0/0.
TRX: tests/DataBuildra.Tests/TestResults/p41-11-path-boundary.trx.
Não é otimização; não se declara ganho de performance ou paridade adicional.
A expansão de profiles e as fixtures físicas continuam pendentes.
