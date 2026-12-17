# DataBuildra

**Build. Transform. Test. Deliver.**

[![P41 release gate](https://github.com/gventurasistemas/Buildra/actions/workflows/p41-release-gate.yml/badge.svg?branch=feature%2Fp41-02-baseline)](https://github.com/gventurasistemas/Buildra/actions/workflows/p41-release-gate.yml)
[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/badge/license-Apache--2.0-green.svg)](LICENSE)

DataBuildra is an independent, open-source, SQL-first ELT engine for .NET 10. It turns SQL models into validated plans, compiled SQL, lineage, and versioned artifacts—without requiring Python, Rust, a cloud service, or Entity Framework at runtime.

> **Engineering preview:** `0.1.0-alpha.1` is not production-ready. DataBuildra is not affiliated with dbt Labs.

> **P41 technical gate: GO.** [Run #19](https://github.com/gventurasistemas/Buildra/actions/runs/50075638705)
> passed on commit [`e4a2330`](https://github.com/gventurasistemas/Buildra/commit/e4a2330b9370d985771124b139c01870a7c14f22),
> including build/tests, clean installation on Ubuntu and Windows, Docker smoke,
> artifact digest checks, and provenance verification. This result does not publish a package.

## Contents

- [Why DataBuildra](#why-databuildra)
- [Install](#install)
- [Your first project](#your-first-project)
- [CLI workflow](#cli-workflow)
- [Capabilities](#capabilities)
- [Documentation](#documentation)
- [Repository layout](#repository-layout)
- [Development](#development)
- [Safety and scope](#safety-and-scope)
- [Contributing](#contributing)
- [License](#license)

## Why DataBuildra

- **SQL-first:** keep transformation logic in SQL and project metadata close to the models.
- **Deterministic:** compile and plan before applying changes; unsupported capabilities fail explicitly.
- **Portable:** run the same CLI and test suite on Windows, Linux, containers, and CI.
- **Inspectable:** produce lineage, manifests, run results, and checksums as versioned artifacts.
- **Extensible:** use adapters and the .NET SDK to integrate with the surrounding platform.

## Install

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), then clone:

```bash
git clone https://github.com/gventurasistemas/Buildra.git
cd Buildra/DataBuildra
dotnet restore DataBuildra.slnx
dotnet build DataBuildra.slnx
```

Local CLI installation:

```bash
dotnet pack src/DataBuildra.Cli -c Release -o artifacts
dotnet tool install --tool-path ./.databuildra-tool --add-source ./artifacts DataBuildra.Cli --version 0.1.0-alpha.1 --ignore-failed-sources
./.databuildra-tool/databuildra version
```

## Your first project

The repository includes a runnable sales example:

```bash
dotnet run --project src/DataBuildra.Cli -- compile --project-dir examples/sales
dotnet run --project src/DataBuildra.Cli -- plan --project-dir examples/sales
```

For a disposable database walkthrough, see [docs/quickstart.md](docs/quickstart.md).

## CLI workflow

The normal flow is deliberately explicit:

```text
project SQL + metadata
        |
      compile  ->  validated SQL and manifest
        |
       plan  ->  dependency graph and execution plan
        |
        run  ->  apply only with --apply
        |
versioned artifacts (manifest, catalog, sources, run results)
```

Use `--help` on each command and consult the [CLI reference](docs/cli-reference.md).

## Capabilities

| Area | What is included |
| --- | --- |
| Compilation | SQL model compilation, validation, dependency graph, and deterministic plans |
| Artifacts | Versioned manifest, catalog, sources, and run-results contracts |
| Adapters | PostgreSQL, SQL Server, and DuckDB integrations |
| Integration | .NET API/SDK, worker, scheduler, and extension host |
| Verification | Unit, compatibility, installation-smoke, Docker-smoke, and provenance gates |

## Documentation

- [Quickstart](docs/quickstart.md) · [CLI reference](docs/cli-reference.md) · [Configuration](docs/configuration.md)
- [API/SDK](docs/api-reference.md) · [Adapters](docs/adapters.md) · [Operations](docs/operations.md)
- [Compatibility](docs/compatibility.md) · [Migration](docs/migration.md)
- [Distribution](docs/specs/distribution.md) · [Project status](docs/status.md)
- [Documentation index](docs/MASTER.md)

## Repository layout

```text
src/       production libraries, adapters, services, and CLI
tests/     unit, compatibility, and extension-host tests
examples/  runnable sample projects
scripts/   local and CI validation helpers
docs/      user, operator, and engineering documentation
```

## Development

```bash
dotnet restore DataBuildra.slnx --locked-mode
dotnet build DataBuildra.slnx -c Release --warnaserror
dotnet test DataBuildra.slnx -c Release
```

The [P41 release gate](.github/workflows/p41-release-gate.yml) validates clean installation on Windows and Linux, Docker health, fixed reference binaries, artifact hashes, and build provenance.

## Safety and scope

Use disposable databases and least-privilege credentials. Never commit secrets or production connection strings. `run` and `build` require `--apply`; compilation and planning are safe inspection steps. See [AGENTS.md](AGENTS.md), [docs/MASTER.md](docs/MASTER.md), and [docs/status.md](docs/status.md).

## Contributing

Issues and pull requests are welcome. Describe the problem, include a minimal reproduction or test, and explain compatibility or migration impact. Start with [AGENTS.md](AGENTS.md).

## License

DataBuildra is distributed under the [Apache License 2.0](LICENSE).
