$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$root = Split-Path -Parent $PSScriptRoot
$binDir = Join-Path $root 'bin'
$exe = Join-Path $binDir 'pcoffee.exe'
if (-not (Test-Path $exe)) { throw "Build first: scripts\build.ps1" }
$shim = Join-Path $binDir 'pc.cmd'
if (-not (Test-Path $shim)) {
    [System.IO.File]::WriteAllText($shim, "@echo off`r`n`"%~dp0pcoffee.exe`" --cli %*`r`n", [System.Text.Encoding]::ASCII)
}
$cur = [Environment]::GetEnvironmentVariable('Path', 'User')
$parts = ($cur -split ';') | Where-Object { $_ -and $_ -ne $binDir }
if ($parts -notcontains $binDir) { $parts += $binDir }
[Environment]::SetEnvironmentVariable('Path', ($parts -join ';'), 'User')
& $exe install
Write-Output "Installed. Aliases: pc, pcoffee. Language: pc lang en|ru"
