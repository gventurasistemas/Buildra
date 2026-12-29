# Referência dbt SQL Server — BR-00

## Estado

**Aprovada no escopo local; SQL Server físico pendente.** Esta demanda exige `dbt-core==1.8.9` e
`dbt-sqlserver==1.8.7` em ambiente isolado. A referência histórica dbt OSS
2.0.11 permanece separada e não é evidência de aceite desta demanda.

## Evidência desta retomada

- Branch: `docs/sqlserver-core-1-8-correction-prompts`.
- Commit: `7249d000126b52c6e33a1aba96178ec5823a3ed4`.
- Python 3.11.9 instalado em escopo de usuário.
- Virtualenv isolado: `tmp/dbt-core-1.8.9-sqlserver-1.8.7/.venv`.
- `importlib.metadata`/imports: código 0; versões exatas 1.8.9 e 1.8.7.
- `pip check`: código 0, `No broken requirements found`.
- `dbt --version`: código 0; Core 1.8.9, fabric 1.8.9 e sqlserver 1.8.7.
- `pyodbc`: código 0, com ODBC Driver 17 e 18 disponíveis.
- Fixture SQL Server sanitizada com perfil fictício e modelo sintético: `dbt
  parse` com Core 1.8.9/adapter 1.8.7 terminou com código 0, sem conexão física.
- ODBC Driver 17 e 18 para SQL Server estão instalados, mas servidor,
  autenticação, versão e collation do laboratório não foram confirmados.

## Validação local independente

- `dotnet build DataBuildra.slnx --configuration Release --warnaserror -m:1`
  — código 0; 0 avisos e 0 erros.
- `dotnet test tests\DataBuildra.Tests\DataBuildra.Tests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~SqlServerAdapterTests|FullyQualifiedName~DbtProjectImporterTests|FullyQualifiedName~LoaderTests"`
  — código 0; 31 aprovados, 0 falhos, 0 ignorados.

## Impacto

A identidade, dependências, ODBC e parse offline foram comprovados. SQL Server
descartável continua necessário somente para as células físicas posteriores.
BR-00 está aprovada no escopo local.

## Entrada necessária

Disponibilizar fixture sanitizada para parse e SQL Server descartável autorizado.
