param(
    [Parameter(Mandatory = $true)][string]$DbtExecutable,
    [int[]]$Sizes = @(10, 100, 500),
    [int]$Repetitions = 3,
    [int]$TimeoutSeconds = 120
)
$ErrorActionPreference = 'Stop'
if ($Repetitions -lt 1 -or $TimeoutSeconds -lt 1 -or @($Sizes | Where-Object { $_ -lt 1 }).Count) { throw 'Invalid workload parameters.' }
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$cli = Join-Path $root 'src/DataBuildra.Cli/bin/Release/net10.0/DataBuildra.Cli.dll'
$dbt = (Resolve-Path -LiteralPath $DbtExecutable).Path
if (!(Test-Path -LiteralPath $cli)) { throw 'Build the Release CLI first.' }
$run = Join-Path $root ('target/performance/compile-wide-' + [guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Path $run)
$utf8 = [System.Text.UTF8Encoding]::new($false)
$rows = [System.Collections.Generic.List[object]]::new()
foreach ($size in $Sizes) {
    foreach ($engine in @('native', 'dbt')) {
        # Keep workload dimensions as separate path segments. PowerShell parses
        # "$size/$engine" as an expandable expression in some hosts, collapsing
        # 10, 100 and 500 into one directory and contaminating later scans.
        $project = Join-Path (Join-Path $run ([string]$size)) $engine
        [void](New-Item -ItemType Directory -Force -Path (Join-Path $project 'models'))
        [IO.File]::WriteAllText((Join-Path $project 'dbt_project.yml'), "name: perf_wide`nconfig-version: 2`nprofile: perf_wide`nmodel-paths: [models]`n", $utf8)
        $database = (Join-Path $project 'bench.duckdb').Replace('\', '/')
        [IO.File]::WriteAllText((Join-Path $project 'profiles.yml'), "perf_wide:`n  target: dev`n  outputs:`n    dev: { type: duckdb, path: '$database', schema: main, threads: 1 }`n", $utf8)
        for ($i = 0; $i -lt $size; $i++) {
            [IO.File]::WriteAllText((Join-Path $project "models/m$i.sql"), "select $i as id`n", $utf8)
        }
    }
    for ($rep = 1; $rep -le $Repetitions; $rep++) {
        $order = if ($rep % 2 -eq 1) { @('native', 'dbt') } else { @('dbt', 'native') }
        foreach ($engine in $order) {
            $project = Join-Path (Join-Path $run ([string]$size)) $engine
            $prefix = Join-Path (Join-Path $run ([string]$size)) "$rep-$engine"
            $psi = [Diagnostics.ProcessStartInfo]::new()
            $psi.FileName = if ($engine -eq 'native') { 'dotnet' } else { $dbt }
            $psi.WorkingDirectory = $project
            $psi.UseShellExecute = $false
            $psi.RedirectStandardOutput = $true
            $psi.RedirectStandardError = $true
            if ($engine -eq 'native') { $psi.ArgumentList.Add($cli) }
            foreach ($arg in @('compile', '--project-dir', $project, '--profiles-dir', $project, '--target', 'dev')) { $psi.ArgumentList.Add($arg) }
            if ($engine -eq 'dbt') { foreach ($arg in @('--no-send-anonymous-usage-stats', '--log-level', 'error')) { $psi.ArgumentList.Add($arg) } }
            $proc = [Diagnostics.Process]::new(); $proc.StartInfo = $psi
            $watch = [Diagnostics.Stopwatch]::StartNew(); [void]$proc.Start()
            $stdout = $proc.StandardOutput.ReadToEndAsync(); $stderr = $proc.StandardError.ReadToEndAsync()
            $peak = 0L
            while (!$proc.WaitForExit(50) -and $watch.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
                $proc.Refresh()
                if (!$proc.HasExited) { $peak = [Math]::Max($peak, $proc.WorkingSet64) }
            }
            $timedOut = !$proc.HasExited
            if ($timedOut) { $proc.Kill($true); $proc.WaitForExit() }
            $watch.Stop()
            [IO.File]::WriteAllText("$prefix.stdout.txt", $stdout.GetAwaiter().GetResult(), $utf8)
            [IO.File]::WriteAllText("$prefix.stderr.txt", $stderr.GetAwaiter().GetResult(), $utf8)
            $rows.Add([pscustomobject]@{ models = $size; repetition = $rep; engine = $engine; exitCode = $proc.ExitCode; timedOut = $timedOut; elapsedMs = $watch.Elapsed.TotalMilliseconds; cpuMs = $proc.TotalProcessorTime.TotalMilliseconds; sampledPeakWorkingSetBytes = $peak; processCache = 'cold'; projectCache = if ($rep -eq 1) { 'cold' } else { 'warm' } })
            $rows | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $run 'results.partial.json') -Encoding utf8
            $proc.Dispose()
        }
    }
    for ($i = 0; $i -lt $size; $i++) {
        $native = Join-Path (Join-Path (Join-Path $run ([string]$size)) 'native') "target/compiled/m$i.sql"
        $reference = Join-Path (Join-Path (Join-Path $run ([string]$size)) 'dbt') "target/compiled/perf_wide/models/m$i.sql"
        if (!(Test-Path -LiteralPath $native) -or !(Test-Path -LiteralPath $reference) -or
            (Get-Content -Raw -LiteralPath $native).Trim() -cne (Get-Content -Raw -LiteralPath $reference).Trim()) {
            $rows.Add([pscustomobject]@{ models = $size; engine = 'validation'; model = "m$i"; error = 'Missing or unequal compiled SQL' })
        }
    }
}
$rows | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $run 'results.json') -Encoding utf8
$rows | Export-Csv -LiteralPath (Join-Path $run 'results.csv') -Encoding utf8
Write-Output $run
if (@($rows | Where-Object { $_.exitCode -ne 0 -or $_.timedOut -or $_.error }).Count) { exit 1 }
