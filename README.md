# DataBuildra

**Build. Transform. Test. Deliver.**

DataBuildra is an independent, open-source SQL-first ELT engine for .NET 10.
Version `0.1.0-alpha.1` is an engineering preview and is not production-ready.
It is not affiliated with dbt Labs and does not require Python, Rust, cloud services, or Entity Framework at runtime.

## Quick start

Install the .NET 10 SDK, then run from the repository root:

```bash
dotnet restore DataBuildra.slnx
dotnet build DataBuildra.slnx
dotnet test DataBuildra.slnx
dotnet run --project src/DataBuildra.Cli -- compile --project-dir examples/sales
dotnet run --project src/DataBuildra.Cli -- plan --project-dir examples/sales
```

See [`docs/quickstart.md`](docs/quickstart.md) for the disposable SQL Server walkthrough.

## Documentation

- [CLI](docs/cli-reference.md) · [configuration](docs/configuration.md) · [API/SDK](docs/api-reference.md)
- [adapters](docs/adapters.md) · [operations](docs/operations.md) · [migration](docs/migration.md)
- [compatibility matrix](docs/compatibility.md) · [distribution](docs/specs/distribution.md)

## Local tool

```bash
dotnet pack src/DataBuildra.Cli -c Release -o artifacts
dotnet tool install --tool-path ./.databuildra-tool --add-source ./artifacts DataBuildra.Cli --version 0.1.0-alpha.1 --ignore-failed-sources
./.databuildra-tool/databuildra version
```

The package and local installation are validated; no external publication has been performed.

## Scope and safety

Use disposable databases and least-privilege credentials. Never commit secrets.
`run` and `build` require `--apply`; unsupported capabilities fail explicitly.
See [`AGENTS.md`](AGENTS.md), [`docs/MASTER.md`](docs/MASTER.md), and [`docs/status.md`](docs/status.md) for authoritative scope and evidence.
