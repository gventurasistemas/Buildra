param([Parameter(Mandatory)][string]$ResultsDirectory)
$ErrorActionPreference = 'Stop'
$files = @(Get-ChildItem $ResultsDirectory -Recurse -Filter '*.trx')
if ($files.Count -ne 5) { throw "Expected five test assemblies, found $($files.Count)." }
$total = 0
foreach ($file in $files) {
    [xml]$trx = Get-Content -LiteralPath $file.FullName -Raw
    $c = $trx.TestRun.ResultSummary.Counters
    if ([int]$c.total -eq 0 -or [int]$c.passed -ne [int]$c.total -or [int]$c.executed -ne [int]$c.total) { throw "Failed or skipped tests: $($file.Name)" }
    $total += [int]$c.total
}
if ($total -lt 402) { throw "Gate baseline is 402, found $total." }
Write-Output "$total/$total passed; zero skipped."
