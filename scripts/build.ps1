$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$root = Split-Path -Parent $PSScriptRoot
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "Compiler not found: $csc" }
$binDir = Join-Path $root 'bin'
New-Item -ItemType Directory -Force -Path $binDir | Out-Null
$out = Join-Path $binDir 'pcoffee.exe'
$manifest = Join-Path $root 'src\app.manifest'

$sources = @(Get-ChildItem (Join-Path $root 'src\*.cs') | ForEach-Object { $_.FullName })
$languages = @(Get-ChildItem (Join-Path $root 'src\lang\*.json') | ForEach-Object {
    '/resource:' + $_.FullName + ',lang.' + $_.BaseName + '.json'
})
$icons = @(Get-ChildItem (Join-Path $root 'src\Icons\*.png') | ForEach-Object {
    '/resource:' + $_.FullName + ',icon.' + $_.BaseName + '.png'
})
$argsList = @('/nologo', '/target:exe', "/out:$out", "/win32manifest:$manifest",
              '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll') +
            $languages + $icons + $sources
& $csc @argsList
if ($LASTEXITCODE -ne 0) { throw "Build failed (exit code $LASTEXITCODE)" }

# Local alias shim; Scoop creates the same alias from the manifest at install time.
$shim = Join-Path $binDir 'pc.cmd'
[System.IO.File]::WriteAllText($shim, '@echo off' + [Environment]::NewLine + '"%~dp0pcoffee.exe" --cli %*' + [Environment]::NewLine, [System.Text.Encoding]::ASCII)
Write-Output "Built: $out"
Write-Output "Sources: $($sources.Count), languages: $($languages.Count), icons: $($icons.Count)"
Write-Output "Alias shim: $shim"
