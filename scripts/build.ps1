$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$root = Split-Path -Parent $PSScriptRoot
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "Compiler not found: $csc" }
$binDir = Join-Path $root 'bin'
New-Item -ItemType Directory -Force -Path $binDir | Out-Null
$guiOut = Join-Path $binDir 'pcoffee.exe'
$cliOut = Join-Path $binDir 'pc.exe'
$manifest = Join-Path $root 'src\app.manifest'
$appIcon = Join-Path $binDir 'app.ico'
& (Join-Path $PSScriptRoot 'make-app-icon.ps1') -OutFile $appIcon

$sources = @(Get-ChildItem (Join-Path $root 'src\*.cs') | ForEach-Object { $_.FullName })
$languages = @(Get-ChildItem (Join-Path $root 'src\lang\*.json') | ForEach-Object {
    '/resource:' + $_.FullName + ',lang.' + $_.BaseName + '.json'
})
$icons = @(Get-ChildItem (Join-Path $root 'src\Icons\*.png') | ForEach-Object {
    '/resource:' + $_.FullName + ',icon.' + $_.BaseName + '.png'
})
$common = @('/nologo', "/win32manifest:$manifest", "/win32icon:$appIcon",
            '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll') +
          $languages + $icons + $sources

& $csc (@('/target:winexe', "/out:$guiOut") + $common)
if ($LASTEXITCODE -ne 0) { throw "Build failed (exit code $LASTEXITCODE)" }

& $csc (@('/target:exe', '/define:PC_CLI', "/out:$cliOut") + $common)
if ($LASTEXITCODE -ne 0) { throw "Build failed (exit code $LASTEXITCODE)" }

# Remove the legacy batch shim now that pc.exe is a real console executable.
$staleShim = Join-Path $binDir 'pc.cmd'
if (Test-Path $staleShim) { Remove-Item -Force $staleShim }

Write-Output "Built: $guiOut"
Write-Output "Built: $cliOut"
Write-Output "Sources: $($sources.Count), languages: $($languages.Count), icons: $($icons.Count)"
