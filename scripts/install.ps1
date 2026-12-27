$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$root = Split-Path -Parent $PSScriptRoot
$binDir = Join-Path $root 'bin'
$pc = Join-Path $binDir 'pc.exe'
if (-not (Test-Path $pc)) { throw "Build first: scripts\build.ps1" }
$staleShim = Join-Path $binDir 'pc.cmd'
if (Test-Path $staleShim) { Remove-Item -Force $staleShim }
$cur = [Environment]::GetEnvironmentVariable('Path', 'User')
$parts = ($cur -split ';') | Where-Object { $_ -and $_ -ne $binDir }
if ($parts -notcontains $binDir) { $parts += $binDir }
[Environment]::SetEnvironmentVariable('Path', ($parts -join ';'), 'User')
& $pc tray start
Write-Output "Installed. Commands: pc, pcoffee. Language: pc lang en|ru"
