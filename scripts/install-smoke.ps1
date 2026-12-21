param([Parameter(Mandatory)][string]$PackageDirectory, [string]$EvidenceDirectory = 'target/install-smoke')
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$packages = @(Get-ChildItem (Resolve-Path $PackageDirectory) -Filter '*.nupkg')
if ($packages.Count -ne 1) { throw 'Expected exactly one CLI package.' }
$evidence = [IO.Path]::GetFullPath($EvidenceDirectory)
New-Item -ItemType Directory -Force $evidence | Out-Null
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('databuildra-install-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $scratch | Out-Null
$oldPackages = $env:NUGET_PACKAGES
try {
    $env:NUGET_PACKAGES = Join-Path $scratch 'cache'
    $config = Join-Path $scratch 'NuGet.Config'
    '<configuration><packageSources><clear/></packageSources></configuration>' | Set-Content $config
    $tools = Join-Path $scratch 'tools'
    dotnet tool install DataBuildra.Cli --tool-path $tools --add-source $packages[0].DirectoryName --configfile $config --version '0.1.0-alpha.1' --no-cache
    $cli = Join-Path $tools $(if ($IsWindows) { 'databuildra.exe' } else { 'databuildra' })
    $version = & $cli version
    & $cli --help | Set-Content (Join-Path $evidence 'help.txt')
    $fixture = Join-Path $scratch 'fixture'
    New-Item -ItemType Directory $fixture | Out-Null
    Get-ChildItem "$PSScriptRoot/../examples/sales" -Exclude target | Copy-Item -Destination $fixture -Recurse
    & $cli compile --project-dir $fixture
    if (-not (Test-Path (Join-Path $fixture 'target'))) { throw 'Compilation produced no target directory.' }
    dotnet tool uninstall DataBuildra.Cli --tool-path $tools
    if (Test-Path $cli) { throw 'Uninstall left CLI shim.' }
    @{ os = [Runtime.InteropServices.RuntimeInformation]::OSDescription; package = $packages[0].Name; sha256 = (Get-FileHash $packages[0]).Hash; version = "$version"; install_compile_uninstall = 'passed'; scratch = $scratch } | ConvertTo-Json | Set-Content (Join-Path $evidence 'result.json')
} finally { $env:NUGET_PACKAGES = $oldPackages }
