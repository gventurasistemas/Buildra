[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('postgres','sqlserver')][string]$Adapter,
    [Parameter(Mandatory)][string]$Fixture,
    [Parameter(Mandatory)][string]$DbtExecutable,
    [Parameter(Mandatory)][string]$DataBuildraCli,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory)][string]$ReferenceSnapshot,
    [Parameter(Mandatory)][string]$CandidateSnapshot,
    [string]$ReferenceProfiles,
    [string]$CandidateProfiles,
    [string]$CandidateProjectProfiles,
    [bool]$RequireSnapshot = $true,
    [string]$ReferenceSchema,
    [string]$CandidateSchema,
    [string]$DotnetExecutable = 'dotnet',
    [string]$DbtTarget = 'dev'
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$OutputDirectory = (Resolve-Path -LiteralPath $OutputDirectory).Path
$result = [ordered]@{ adapter = $Adapter; status = 'not-tested'; reference_exit = $null; candidate_exit = $null; sql_equal = $false; schema_equal = $false; rows_equal = $false; snapshot_equal = $false; artifacts = @(); reason = $null }

function Invoke-Captured([string]$File, [string[]]$Arguments, [string]$Log) {
    & $File @Arguments *> $Log
    return $LASTEXITCODE
}

function Normalize-ComparableSql([string]$Sql) {
    $normalized = $Sql -replace '"([A-Za-z_][A-Za-z0-9_]*)"', '$1'
    # PostgreSQL dbt may emit database.schema.table while the native adapter emits schema.table.
    # Compare the relation at schema scope; schema, types and rows remain independently checked.
    $normalized = $normalized -replace '\b[A-Za-z_][A-Za-z0-9_]*\.(?=[A-Za-z_][A-Za-z0-9_]*\.[A-Za-z_][A-Za-z0-9_]*\b)', ''
    return ([regex]::Replace($normalized, '\s+', ' ')).Trim()
}

try {
    if (!(Test-Path -LiteralPath $Fixture) -or !(Test-Path -LiteralPath $DbtExecutable) -or !(Test-Path -LiteralPath $DataBuildraCli)) {
        throw 'Differential prerequisite is unavailable.'
    }
    if (!(Test-Path -LiteralPath $ReferenceSnapshot) -or !(Test-Path -LiteralPath $CandidateSnapshot)) {
        throw 'Schema/row snapshots are required.'
    }
    if ($DotnetExecutable -ne 'dotnet' -and !(Test-Path -LiteralPath $DotnetExecutable)) { throw 'Configured dotnet executable is unavailable.' }
    $root = Join-Path $OutputDirectory 'workspace'
    $reference = Join-Path $root 'reference'
    $candidate = Join-Path $root 'candidate'
    New-Item -ItemType Directory -Force -Path $root | Out-Null
    Copy-Item -LiteralPath $Fixture -Destination $reference -Recurse
    Copy-Item -LiteralPath $Fixture -Destination $candidate -Recurse
    if ($ReferenceProfiles) { Copy-Item -LiteralPath $ReferenceProfiles -Destination (Join-Path $reference 'profiles.yml') -Force }
    if ($CandidateProjectProfiles) { Copy-Item -LiteralPath $CandidateProjectProfiles -Destination (Join-Path $candidate 'profiles.yml') -Force }
    $candidateProfilesDirectory = $null
    if ($CandidateProfiles) {
        $candidateProfilesDirectory = Join-Path $candidate 'native-profiles'
        New-Item -ItemType Directory -Force -Path $candidateProfilesDirectory | Out-Null
        Copy-Item -LiteralPath $CandidateProfiles -Destination (Join-Path $candidateProfilesDirectory 'profiles.yml') -Force
    }

    $referenceTarget = Join-Path $reference 'target-reference'
    $candidateTarget = Join-Path $candidate 'target'
    Push-Location $reference
    try {
        $result.reference_exit = Invoke-Captured $DbtExecutable @('run','--project-dir','.','--profiles-dir','.','--target',$DbtTarget,'--target-path','target-reference','--no-send-anonymous-usage-stats','--log-level','error') (Join-Path $OutputDirectory 'reference.log')
        if ($result.reference_exit -eq 0) {
            $compileExit = Invoke-Captured $DbtExecutable @('compile','--project-dir','.','--profiles-dir','.','--target',$DbtTarget,'--target-path','target-reference','--no-send-anonymous-usage-stats','--log-level','error') (Join-Path $OutputDirectory 'reference-compile.log')
            if ($compileExit -ne 0) { $result.reference_exit = $compileExit }
        }
    }
    finally { Pop-Location }
    $candidateArguments = @($DataBuildraCli,'run','--project-dir',$candidate)
    if ($candidateProfilesDirectory) { $candidateArguments += @('--profiles-dir',$candidateProfilesDirectory) }
    $candidateArguments += @('--apply','--log-format','json')
    $result.candidate_exit = Invoke-Captured $DotnetExecutable $candidateArguments (Join-Path $OutputDirectory 'candidate.log')
    if ($result.candidate_exit -eq 0) {
        $compileArguments = @($DataBuildraCli,'compile','--project-dir',$candidate)
        if ($candidateProfilesDirectory) { $compileArguments += @('--profiles-dir',$candidateProfilesDirectory) }
        $compileArguments += @('--log-format','json')
        $compileCandidateExit = Invoke-Captured $DotnetExecutable $compileArguments (Join-Path $OutputDirectory 'candidate-compile.log')
        if ($compileCandidateExit -ne 0) { $result.candidate_exit = $compileCandidateExit }
    }

    if ($result.reference_exit -ne 0 -or $result.candidate_exit -ne 0) { throw 'One differential engine failed.' }
    $referenceSqlFile = Get-ChildItem (Join-Path $referenceTarget 'compiled') -Filter 'orders.sql' -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
    $candidateSqlFile = Get-ChildItem (Join-Path $candidateTarget 'compiled') -Filter 'orders.sql' -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
    $referenceSql = if ($null -ne $referenceSqlFile) { (Get-Content $referenceSqlFile.FullName -Raw).Trim() } else {
        $manifest = Get-Content (Join-Path $referenceTarget 'manifest.json') -Raw -ErrorAction SilentlyContinue | ConvertFrom-Json
        $node = $manifest.nodes.PSObject.Properties | Where-Object { ![string]::IsNullOrWhiteSpace($_.Value.compiled_code) } | Select-Object -First 1
        if ($null -eq $node) { throw 'Compiled SQL artifact is missing.' }
        $node.Value.compiled_code.Trim()
    }
    if ($null -eq $candidateSqlFile) { throw 'Compiled SQL artifact is missing.' }
    $candidateSql = (Get-Content $candidateSqlFile.FullName -Raw).Trim()
    $referenceComparableSql = Normalize-ComparableSql $referenceSql
    $candidateComparableSql = Normalize-ComparableSql $candidateSql
    if ($ReferenceSchema -and $CandidateSchema) {
        $referenceComparableSql = $referenceComparableSql -ireplace [regex]::Escape($ReferenceSchema), '__isolated_schema__'
        $candidateComparableSql = $candidateComparableSql -ireplace [regex]::Escape($CandidateSchema), '__isolated_schema__'
        $referenceComparableSql = $referenceComparableSql -ireplace '\b[A-Za-z_][A-Za-z0-9_]*\.__isolated_schema__\.', '__isolated_schema__.'
        $candidateComparableSql = $candidateComparableSql -ireplace '\b[A-Za-z_][A-Za-z0-9_]*\.__isolated_schema__\.', '__isolated_schema__.'
    }
    $result.sql_equal = $referenceComparableSql -ieq $candidateComparableSql
    if (!$result.sql_equal) {
        throw "Compiled SQL diverged. reference=<$referenceComparableSql>; candidate=<$candidateComparableSql>"
    }
    $referenceData = Get-Content -LiteralPath $ReferenceSnapshot -Raw | ConvertFrom-Json
    $candidateData = Get-Content -LiteralPath $CandidateSnapshot -Raw | ConvertFrom-Json
    if ($null -eq $referenceData.schema -or $null -eq $referenceData.rows -or $null -eq $candidateData.schema -or $null -eq $candidateData.rows) { throw 'Snapshots must contain schema and rows arrays.' }
    $result.schema_equal = (ConvertTo-Json $referenceData.schema -Depth 20 -Compress) -eq (ConvertTo-Json $candidateData.schema -Depth 20 -Compress)
    $result.rows_equal = (ConvertTo-Json @($referenceData.rows) -Depth 20 -Compress) -eq (ConvertTo-Json @($candidateData.rows) -Depth 20 -Compress)
    if (!$result.schema_equal) { throw 'Schema comparison diverged.' }
    if (!$result.rows_equal) { throw 'Row comparison diverged.' }
    if ($Adapter -eq 'postgres' -and $RequireSnapshot) {
        if ($null -eq $referenceData.orders_snapshot -or $null -eq $candidateData.orders_snapshot) { throw 'Snapshot history comparison is required.' }
        $result.snapshot_equal = (ConvertTo-Json @($referenceData.orders_snapshot) -Depth 20 -Compress) -eq (ConvertTo-Json @($candidateData.orders_snapshot) -Depth 20 -Compress)
        if (!$result.snapshot_equal) { throw 'Snapshot history diverged.' }
    }
    $result.artifacts = @(
        (Get-ChildItem $referenceTarget -File -Recurse | ForEach-Object { "reference/$($_.FullName.Substring($referenceTarget.Length + 1).Replace('\','/'))" }),
        (Get-ChildItem $candidateTarget -File -Recurse | ForEach-Object { "candidate/$($_.FullName.Substring($candidateTarget.Length + 1).Replace('\','/'))" })
    )
    $result.status = 'passed'
}
catch {
    if ($result.reference_exit -ne $null -or $result.candidate_exit -ne $null) { $result.status = 'failed' }
    $result.reason = $_.Exception.Message
}
finally {
    $result | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $OutputDirectory 'status.json')
    Write-Output ($result | ConvertTo-Json -Depth 6 -Compress)
}

if ($result.status -eq 'failed') { exit 1 }
if ($result.status -eq 'not-tested') { exit 2 }
