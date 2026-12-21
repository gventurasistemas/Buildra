# DataBuildra

**Build. Transform. Test. Deliver.**

[![P41 release gate](https://github.com/gventurasistemas/Buildra/actions/workflows/p41-release-gate.yml/badge.svg?branch=feature%2Fp41-02-baseline)](https://github.com/gventurasistemas/Buildra/actions/workflows/p41-release-gate.yml) [![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/download/dotnet/10.0) [![License](https://img.shields.io/badge/license-Apache--2.0-green.svg)](LICENSE)

DataBuildra é um motor ELT open source, SQL-first, para .NET 10. Compila modelos SQL, valida dependências, gera planos determinísticos e produz artefatos auditáveis.

> **Status:** gate técnico P41 em **GO**. O [run #19](https://github.com/gventurasistemas/Buildra/actions/runs/50075638705) passou build/testes, instalação limpa em Ubuntu e Windows, Docker smoke e proveniência. A versão `0.1.0-alpha.1` ainda é uma prévia de engenharia.

## Comece aqui

### Requisitos

SDK .NET 10, Git e Docker Desktop para integração.

### Instalação

```bash
git clone https://github.com/gventurasistemas/Buildra.git && cd Buildra/DataBuildra
dotnet restore DataBuildra.slnx --locked-mode
dotnet build DataBuildra.slnx -c Release --warnaserror
```

### Primeiro projeto

```bash
dotnet run --project src/DataBuildra.Cli -- compile --project-dir examples/sales
dotnet run --project src/DataBuildra.Cli -- plan --project-dir examples/sales
```

Veja o [quickstart](docs/quickstart.md) para um banco descartável.

## Instalar a CLI

```bash
dotnet pack src/DataBuildra.Cli -c Release -o artifacts
dotnet tool install --tool-path ./.databuildra-tool --add-source ./artifacts DataBuildra.Cli --version 0.1.0-alpha.1 --ignore-failed-sources
./.databuildra-tool/databuildra version
```

## Fluxo de trabalho

`SQL + metadados` → `compile` → `plan` → `run --apply` → artefatos versionados.

Compilar e planejar são inspeções; `run` e `build` exigem `--apply`.

## Recursos

- Compilação SQL, validação, DAG e planos determinísticos.
- Manifest, catalog, sources, lineage e run results versionados.
- Adapters PostgreSQL, SQL Server e DuckDB.
- API .NET, SDK, worker, scheduler e extension host.
- Testes de compatibilidade, integração física, instalação e proveniência.

## Documentação

- [Quickstart](docs/quickstart.md) · [CLI](docs/cli-reference.md) · [Configuração](docs/configuration.md)
- [API/SDK](docs/api-reference.md) · [Adapters](docs/adapters.md) · [Operações](docs/operations.md)
- [Compatibilidade](docs/compatibility.md) · [Migração](docs/migration.md)
- [Distribuição](docs/specs/distribution.md) · [Status](docs/status.md) · [Índice](docs/MASTER.md)

## Desenvolvimento

```bash
dotnet restore DataBuildra.slnx --locked-mode
dotnet build DataBuildra.slnx -c Release --warnaserror
dotnet test DataBuildra.slnx -c Release
```

O [P41 release gate](.github/workflows/p41-release-gate.yml) valida runners Linux/Windows, instalação limpa, serviços de integração, hashes e proveniência. Nenhum pacote é publicado automaticamente.

## Segurança, suporte e licença

Use bancos descartáveis e credenciais de menor privilégio. Nunca faça commit de segredos. O projeto é independente e não é afiliado à dbt Labs.

Relate problemas em [Issues](https://github.com/gventurasistemas/Buildra/issues). Para contribuir, leia [AGENTS.md](AGENTS.md) e abra um pull request com testes.

DataBuildra é distribuído sob a [Apache License 2.0](LICENSE).
