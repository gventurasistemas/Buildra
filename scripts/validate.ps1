$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    dotnet --info
    if ($LASTEXITCODE -ne 0) { throw 'Install .NET 10 SDK.' }
    dotnet restore DataBuildra.slnx
    if ($LASTEXITCODE -ne 0) { throw 'Restore failed.' }
    dotnet build DataBuildra.slnx --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    dotnet test DataBuildra.slnx --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
    dotnet run --project src/DataBuildra.Cli --no-build -- compile --project-dir examples/sales
    if ($LASTEXITCODE -ne 0) { throw 'Compile smoke test failed.' }
    dotnet run --project src/DataBuildra.Cli --no-build -- plan --project-dir examples/sales
    if ($LASTEXITCODE -ne 0) { throw 'Plan smoke test failed.' }
} finally { Pop-Location }
