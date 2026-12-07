[CmdletBinding()]
param([string]$Dotnet = 'dotnet', [string]$Version = '1.0.1')

$ErrorActionPreference = 'Stop'
$encoding = [Text.UTF8Encoding]::new($false)
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Path $dist -Force | Out-Null

$projects = @(
    @{ Project = 'src/Cli/BatteryCli.csproj'; Exe = 'wujie14x-battery-cli.exe' },
    @{ Project = 'src/Gui/BatteryGui.csproj'; Exe = 'wujie14x-battery-control.exe' }
)
foreach ($entry in $projects) {
    $project = Join-Path $PSScriptRoot $entry.Project
    & $Dotnet publish $project -c Release -r win-x64 --self-contained false -o $dist -p:Version=$Version -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false
    if ($LASTEXITCODE -ne 0) { throw "Build failed for $project (exit $LASTEXITCODE)." }
}
$hashes = foreach ($entry in $projects) {
    $hash = Get-FileHash (Join-Path $dist $entry.Exe)
    "$($hash.Hash.ToLowerInvariant())  $($entry.Exe)"
}
[IO.File]::WriteAllLines((Join-Path $dist 'SHA256SUMS.txt'), [string[]]$hashes, $encoding)
