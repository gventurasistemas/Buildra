param(
    [Parameter(Mandatory)][string]$ArchivePath,
    [Parameter(Mandatory)][string]$ExecutablePath,
    [string]$FixturePath = (Join-Path $PSScriptRoot '../tests/Fixtures/dbt-reference-smoke'),
    [string]$EvidencePath = (Join-Path $PSScriptRoot '../target/reference-environment/smoke-result.json')
)

$ErrorActionPreference = 'Stop'
# The exit code is asserted below so command output can be included in failures.
$PSNativeCommandUseErrorActionPreference = $false

$expectedArchiveHash = '34E5455264913B5E1453B9A05F1C3FA580CE63D8EC2613A0FCDC487F2E524BCF'
$expectedExecutableHash = '79FBCA1E125CA12191E57E382E8FE1D188DBAE3F593B703639C45441EAB739BC'
$expectedVersion = 'dbt-oss 2.0.11'
$expectedCompiledSql = "select 1 as id, 'reference' as name"

foreach ($path in @($ArchivePath, $ExecutablePath, $FixturePath)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Required reference input was not found: $path" }
}

$archiveHash = (Get-FileHash -LiteralPath $ArchivePath -Algorithm SHA256).Hash
if ($archiveHash -ne $expectedArchiveHash) { throw "dbt release archive SHA-256 mismatch. Expected $expectedArchiveHash, got $archiveHash." }
$executableHash = (Get-FileHash -LiteralPath $ExecutablePath -Algorithm SHA256).Hash
if ($executableHash -ne $expectedExecutableHash) { throw "dbt executable SHA-256 mismatch. Expected $expectedExecutableHash, got $executableHash." }

$version = (& $ExecutablePath --version | Out-String).Trim()
if ($version -ne $expectedVersion) { throw "dbt version mismatch. Expected '$expectedVersion', got '$version'." }

$sourceFiles = @(Get-ChildItem -LiteralPath $FixturePath -Recurse -File | Where-Object { $_.FullName -notmatch '[\\/]target[\\/]' })
$sourceBefore = @($sourceFiles | ForEach-Object { "$(($_.FullName.Substring((Resolve-Path -LiteralPath $FixturePath).Path.Length)).Replace('\\', '/')):$((Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash)" }) | Sort-Object
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('databuildra-dbt-reference-' + [Guid]::NewGuid().ToString('N'))

try {
    New-Item -ItemType Directory -Path $scratch | Out-Null
    Get-ChildItem -LiteralPath $FixturePath -Force | Copy-Item -Destination $scratch -Recurse -Force
    $target = Join-Path $scratch 'target'
    $commonArguments = @('--project-dir', $scratch, '--profiles-dir', $scratch, '--target', 'dev', '--target-path', $target, '--no-send-anonymous-usage-stats', '--log-level', 'error')
    $commands = @()
    foreach ($command in @('parse', 'compile', 'run')) {
        $output = (& $ExecutablePath $command @commonArguments 2>&1 | Out-String)
        if ($LASTEXITCODE -ne 0) { throw "dbt $command failed with exit code $LASTEXITCODE.`n$output" }
        $commands += [ordered]@{ command = $command; exit_code = 0 }
    }

    $manifestPath = Join-Path $target 'manifest.json'
    $runResultsPath = Join-Path $target 'run_results.json'
    if (-not (Test-Path -LiteralPath $manifestPath) -or -not (Test-Path -LiteralPath $runResultsPath)) { throw 'Smoke run did not produce manifest.json and run_results.json.' }
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    $node = $manifest.nodes.'model.dbt_v2_0_11_smoke.smoke_model'
    if ($null -eq $node) { throw 'Smoke manifest did not contain the expected model.' }
    $compiledSql = ($node.compiled_code -replace '\s+', ' ').Trim()
    if ($compiledSql -ne $expectedCompiledSql) { throw "Unexpected compiled SQL: $compiledSql" }
    $runResults = Get-Content -LiteralPath $runResultsPath -Raw | ConvertFrom-Json
    if ($runResults.results.Count -ne 1 -or $runResults.results[0].status -ne 'success') { throw 'Smoke run did not report exactly one successful model.' }

    $sourceAfter = @($sourceFiles | ForEach-Object { "$(($_.FullName.Substring((Resolve-Path -LiteralPath $FixturePath).Path.Length)).Replace('\\', '/')):$((Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash)" }) | Sort-Object
    if (-not (@(Compare-Object $sourceBefore $sourceAfter).Count -eq 0)) { throw 'Reference smoke mutated a tracked fixture input.' }

    $evidence = [ordered]@{
        reference = 'dbt-labs/dbt v2.0.11'
        commit = '32b858a762d6d41c4b254f837fc926587a14c8a2'
        archive_sha256 = $archiveHash
        executable_sha256 = $executableHash
        version = $version
        adapter = 'duckdb'
        commands = $commands
        compiled_sql = $compiledSql
        run_result = $runResults.results[0].status
        fixture_inputs_unchanged = $true
    }
    $resolvedEvidencePath = [IO.Path]::GetFullPath($EvidencePath)
    New-Item -ItemType Directory -Force (Split-Path -Parent $resolvedEvidencePath) | Out-Null
    $evidence | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $resolvedEvidencePath -Encoding utf8
    $evidence | ConvertTo-Json -Depth 4
} finally {
    if (Test-Path -LiteralPath $scratch) { Remove-Item -LiteralPath $scratch -Recurse -Force }
}
