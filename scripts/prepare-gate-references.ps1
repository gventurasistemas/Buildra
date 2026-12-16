param([Parameter(Mandatory)][string]$BundleUrl, [Parameter(Mandatory)][string]$BundleSha256)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
if ($BundleUrl -notmatch '^https://' -or $BundleSha256 -notmatch '^[a-fA-F0-9]{64}$') { throw 'Supply an approved HTTPS reference bundle and SHA-256 for this OS.' }
$root = Join-Path $env:RUNNER_TEMP 'p41-references'
New-Item -ItemType Directory -Force $root | Out-Null
$zip = Join-Path $root 'references.zip'
Invoke-WebRequest $BundleUrl -OutFile $zip
if ((Get-FileHash $zip).Hash -ne $BundleSha256) { throw 'Reference bundle SHA-256 mismatch.' }
Expand-Archive $zip (Join-Path $root 'bin')
$suffix = if ($IsWindows) { '.exe' } else { '' }
$dbt = Join-Path $root "bin/dbt$suffix"
$jinja = Join-Path $root "bin/minijinja-cli$suffix"
if (-not $IsWindows) { chmod +x $dbt $jinja }
if ((& $dbt --version | Out-String) -notmatch '2\.0\.11') { throw 'Expected dbt 2.0.11' }
if ((& $jinja --version | Out-String) -notmatch '2\.5\.0') { throw 'Expected MiniJinja 2.5.0' }
$fixture = Join-Path $root 'fixture'
Copy-Item "$PSScriptRoot/../tests/Fixtures/dbt-reference" $fixture -Recurse
@{
 DATABUILDRA_DBT_REFERENCE_EXECUTABLE = $dbt
 DATABUILDRA_MINIJINJA_REFERENCE_EXECUTABLE = $jinja
 DATABUILDRA_DBT_REFERENCE_FIXTURE = $fixture
 DATABUILDRA_DBT_REFERENCE_PROFILES_DIR = $fixture
 DATABUILDRA_DBT_REFERENCE_DATABASE = (Join-Path $fixture 'reference.duckdb')
 DATABUILDRA_DBT_REFERENCE_TARGET = 'dev'
}.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" >> $env:GITHUB_ENV }
