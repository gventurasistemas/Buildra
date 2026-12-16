[CmdletBinding()]
param(
    [int]$Rows = 100000,
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$result = Join-Path $root 'docs/performance/p41-17-seed-benchmark.json'
$timer = [System.Diagnostics.Stopwatch]::StartNew()
$env:DATABUILDRA_SEED_BENCH_ROWS = $Rows
dotnet test (Join-Path $root 'tests/DataBuildra.Tests/DataBuildra.Tests.csproj') -c $Configuration --no-restore --filter 'FullyQualifiedName~SeedTests|FullyQualifiedName~MaterializationPhysicalTests' --logger 'console;verbosity=minimal' | Out-Host
$timer.Stop()
$payload = [ordered]@{
    generated_utc = [DateTimeOffset]::UtcNow.ToString('O')
    rows_fixture = $Rows
    configuration = $Configuration
    elapsed_ms = $timer.Elapsed.TotalMilliseconds
    command = "dotnet test tests/DataBuildra.Tests/DataBuildra.Tests.csproj -c $Configuration --no-restore --filter FullyQualifiedName~SeedTests|FullyQualifiedName~MaterializationPhysicalTests"
    notes = @('Use AdapterMetricsPhysicalTests for command/round-trip counts.', 'This runner does not claim SQL Server parity when no fixture is configured.')
}
New-Item -ItemType Directory -Force (Split-Path $result) | Out-Null
$payload | ConvertTo-Json -Depth 4 | Set-Content -Encoding utf8 $result
Write-Output "Wrote $result"
