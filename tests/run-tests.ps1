$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$root = Split-Path -Parent $PSScriptRoot
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "Compiler not found: $csc" }

$failed = $false
$enPath = Join-Path $root 'src\lang\en.json'
$ruPath = Join-Path $root 'src\lang\ru.json'
$en = Get-Content $enPath -Raw | ConvertFrom-Json
$ru = Get-Content $ruPath -Raw | ConvertFrom-Json
$enKeys = @($en.PSObject.Properties.Name)
$ruKeys = @($ru.PSObject.Properties.Name)
$diff = @(Compare-Object $enKeys $ruKeys)
if ($diff.Count -gt 0) {
    Write-Output "FAIL language key parity: $($diff | ForEach-Object { $_.InputObject } | Select-Object -Unique)"
    $failed = $true
} else {
    Write-Output "PASS language key parity"
}
if ($enKeys[-2] -ne 'description' -or $enKeys[-1] -ne 'help' -or $ruKeys[-2] -ne 'description' -or $ruKeys[-1] -ne 'help') {
    Write-Output "FAIL description/help must be the last two language keys"
    $failed = $true
} else {
    Write-Output "PASS description/help key order"
}

$cache = Join-Path $root '.cache\tests'
New-Item -ItemType Directory -Force -Path $cache | Out-Null
$sources = @(Get-ChildItem (Join-Path $root 'src\*.cs') | ForEach-Object { $_.FullName }) +
           @(Get-ChildItem $PSScriptRoot -Filter '*.cs' | ForEach-Object { $_.FullName })
$langs = @(Get-ChildItem (Join-Path $root 'src\lang\*.json') | ForEach-Object {
    '/resource:' + $_.FullName + ',lang.' + $_.BaseName + '.json'
})
$icons = @(Get-ChildItem (Join-Path $root 'src\Icons\*.png') | ForEach-Object {
    '/resource:' + $_.FullName + ',icon.' + $_.BaseName + '.png'
})
$out = Join-Path $cache 'pcoffee-tests.exe'
$argsList = @('/nologo', '/target:exe', '/main:Pcoffee.Tests.TestRunner', "/out:$out",
              "/win32manifest:$(Join-Path $root 'src\app.manifest')",
              '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll') + $langs + $icons + $sources
& $csc @argsList
if ($LASTEXITCODE -ne 0) { throw "Test build failed (exit code $LASTEXITCODE)" }
& $out
$testExit = $LASTEXITCODE
if ($testExit -ne 0 -or $failed) { exit 1 }

if (Get-Command git -ErrorAction SilentlyContinue) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'release-notes.tests.ps1')
    if ($LASTEXITCODE -ne 0) { exit 1 }
} else {
    Write-Output 'SKIP release notes tests: git is not available'
}
