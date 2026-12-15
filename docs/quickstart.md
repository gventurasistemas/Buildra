# Quickstart

Offline validation:

```bash
dotnet restore DataBuildra.slnx
dotnet build DataBuildra.slnx
dotnet test DataBuildra.slnx
dotnet run --project src/DataBuildra.Cli -- compile --project-dir examples/sales
dotnet run --project src/DataBuildra.Cli -- plan --project-dir examples/sales
```

For a disposable SQL Server, create `DataBuildraDemo`, run
`examples/sales/setup.sql`, set `DATABUILDRA_CONNECTION_STRING`, and execute
`dotnet run --project src/DataBuildra.Cli -- build --project-dir examples/sales --apply`.
Use `examples/sales/verify.sql` to inspect the sample results. Never use the
local self-signed certificate option for remote or production hosts.
