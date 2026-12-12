#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet --info
dotnet restore DataBuildra.slnx
dotnet build DataBuildra.slnx --no-restore
dotnet test DataBuildra.slnx --no-build
dotnet run --project src/DataBuildra.Cli --no-build -- compile --project-dir examples/sales
dotnet run --project src/DataBuildra.Cli --no-build -- plan --project-dir examples/sales
