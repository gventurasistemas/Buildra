# Adapter guide

Adapters implement `IDataBuildraAdapter` and advertise capabilities before
planning. SQL Server is the primary target; PostgreSQL and DuckDB scenarios are
listed in [compatibility.md](compatibility.md). Values are parameterized and
identifiers quoted. Missing capabilities fail explicitly. Physical PostgreSQL
tests require `DATABUILDRA_POSTGRES_TEST_CONNECTION`; absent prerequisites are
blocked, not passing.
