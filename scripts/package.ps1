$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$root = Split-Path -Parent $PSScriptRoot
& (Join-Path $PSScriptRoot 'build.ps1')
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$zip = Join-Path $dist 'pcoffee.zip'
if (Test-Path $zip) { Remove-Item -Force $zip }

Add-Type -AssemblyName System.IO.Compression.FileSystem
$stage = Join-Path $env:TEMP ('pcoffee-stage-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $stage | Out-Null
try {
    Copy-Item (Join-Path $root 'bin\pcoffee.exe'), (Join-Path $root 'bin\pc.exe'), (Join-Path $root 'LICENSE') $stage
    [System.IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip)
}
finally {
    if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
}
$hash = (Get-FileHash -Path $zip -Algorithm SHA256).Hash
Write-Output "Release archive: $zip"
Write-Output "SHA256: $hash"
