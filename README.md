# DataBuildra

**Build. Transform. Test. Deliver.**

DataBuildra is an independent, free-to-use and open-source SQL-first ELT engine for .NET 10.
Version `0.1.0-alpha.1` is an engineering preview and is not production-ready.
It is not affiliated with dbt Labs and does not require Python, Rust, cloud services, or Entity Framework at runtime. The software is distributed under the Apache-2.0 license at no license fee; hosting, database, and third-party service costs are separate.

## What it does

- Compiles SQL models and dependency graphs offline, then executes them through native adapters.
- Supports tests, seeds, snapshots, incremental models, packages, state/defer, artifacts, lineage, and hooks in the documented compatibility scope.
- Provides a .NET SDK, CLI, HTTP API, Docker image, and CI workflows.
- Fails explicitly when a requested capability is unsupported; it does not silently claim dbt parity.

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

The package and local installation are validated; no external package publication has been performed. See the [release audit](docs/RELEASE_AUDIT.md) before treating this alpha as production software.

## Free software and support

DataBuildra itself is free software under [Apache License 2.0](LICENSE). There
are no mandatory subscriptions or paid runtime features. Contributions and bug
reports are welcome through [GitHub Issues](https://github.com/gventurasistemas/Buildra/issues)
and the [contribution guide](CONTRIBUTING.md). Please read [SECURITY.md](SECURITY.md)
for private vulnerability reports.

## Scope and safety

Use disposable databases and least-privilege credentials. Never commit secrets.
`run` and `build` require `--apply`; unsupported capabilities fail explicitly.
See [`AGENTS.md`](AGENTS.md), [`docs/MASTER.md`](docs/MASTER.md), and [`docs/status.md`](docs/status.md) for authoritative scope and evidence.
