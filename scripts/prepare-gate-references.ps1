param(
  [Parameter(Mandatory)][string]$DbtUrl,
  [Parameter(Mandatory)][string]$DbtSha256,
  [Parameter(Mandatory)][string]$MiniJinjaUrl,
  [Parameter(Mandatory)][string]$MiniJinjaSha256)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
foreach ($item in @(@($DbtUrl,$DbtSha256),@($MiniJinjaUrl,$MiniJinjaSha256))) { if ($item[0] -notmatch '^https://' -or $item[1] -notmatch '^[a-fA-F0-9]{64}$') { throw 'Reference URL/hash is not an approved HTTPS/SHA-256 pair.' } }
$root = Join-Path $env:RUNNER_TEMP 'p41-references'
New-Item -ItemType Directory -Force $root | Out-Null
$dbtArchive = Join-Path $root 'dbt.tar.gz'; $jinjaArchive = Join-Path $root 'minijinja.tar.xz'
Invoke-WebRequest $DbtUrl -OutFile $dbtArchive; Invoke-WebRequest $MiniJinjaUrl -OutFile $jinjaArchive
if ((Get-FileHash $dbtArchive).Hash -ne $DbtSha256 -or (Get-FileHash $jinjaArchive).Hash -ne $MiniJinjaSha256) { throw 'Reference asset SHA-256 mismatch.' }
$bin = Join-Path $root 'bin'; New-Item -ItemType Directory -Force $bin | Out-Null
tar -xf $dbtArchive -C $bin; tar -xf $jinjaArchive -C $bin
$dbt = (Get-ChildItem $bin -Recurse -File -Filter 'dbt' | Select-Object -First 1).FullName
$jinja = (Get-ChildItem $bin -Recurse -File -Filter 'minijinja-cli' | Select-Object -First 1).FullName
if (-not $dbt -or -not $jinja) { throw 'Reference archives did not contain expected executables.' }
chmod +x $dbt $jinja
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
