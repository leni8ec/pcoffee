param(
    [int]$TimeoutSeconds = 300
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$sandboxExe = Join-Path $env:WINDIR 'System32\WindowsSandbox.exe'
if (-not (Test-Path -LiteralPath $sandboxExe)) {
    throw "Windows Sandbox is not enabled (missing $sandboxExe)."
}

$runDir = Join-Path $root ('.cache\sandbox\' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Force -Path $runDir | Out-Null

function Escape-Xml([string]$text) {
    return $text.Replace('&', '&amp;').Replace('<', '&lt;').Replace('>', '&gt;').Replace('"', '&quot;')
}

$wsbPath = Join-Path $runDir 'pcoffee-sandbox.wsb'
$wsb = @"
<Configuration>
  <vGPU>Disable</vGPU>
  <Networking>Disable</Networking>
  <MappedFolders>
    <MappedFolder>
      <HostFolder>$(Escape-Xml $root)</HostFolder>
      <SandboxFolder>C:\pcoffee</SandboxFolder>
      <ReadOnly>true</ReadOnly>
    </MappedFolder>
    <MappedFolder>
      <HostFolder>$(Escape-Xml $runDir)</HostFolder>
      <SandboxFolder>C:\out</SandboxFolder>
      <ReadOnly>false</ReadOnly>
    </MappedFolder>
  </MappedFolders>
  <LogonCommand>
    <Command>powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\pcoffee\tests\sandbox\sandbox-tests.ps1 -OutputDir C:\out</Command>
  </LogonCommand>
</Configuration>
"@
[System.IO.File]::WriteAllText($wsbPath, $wsb, (New-Object System.Text.UTF8Encoding($false)))

$existingIds = @(Get-Process -Name 'WindowsSandbox*' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Id)
$started = Get-Date
Write-Output "Starting Windows Sandbox: $wsbPath"
Start-Process -FilePath $sandboxExe -ArgumentList "`"$wsbPath`"" | Out-Null

$done = Join-Path $runDir 'DONE'
$deadline = $started.AddSeconds($TimeoutSeconds)
while (-not (Test-Path -LiteralPath $done) -and (Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 1000
}

$newSandboxIds = @(Get-Process -Name 'WindowsSandbox*' -ErrorAction SilentlyContinue |
    Where-Object { $existingIds -notcontains $_.Id } |
    Select-Object -ExpandProperty Id)
foreach ($id in $newSandboxIds) {
    $proc = Get-Process -Id $id -ErrorAction SilentlyContinue
    if ($proc) {
        [void]$proc.CloseMainWindow()
    }
}
for ($i = 0; $i -lt 10; $i++) {
    $stillRunning = @($newSandboxIds | Where-Object { Get-Process -Id $_ -ErrorAction SilentlyContinue })
    if ($stillRunning.Count -eq 0) { break }
    Start-Sleep -Milliseconds 1000
}
foreach ($id in $newSandboxIds) {
    $proc = Get-Process -Id $id -ErrorAction SilentlyContinue
    if ($proc) {
        Stop-Process -Id $id -Force -ErrorAction SilentlyContinue
    }
}

$log = Join-Path $runDir 'sandbox-test-log.txt'
if (Test-Path -LiteralPath $log) {
    Get-Content -LiteralPath $log -Encoding UTF8 | Write-Output
}
$resultPath = Join-Path $runDir 'result.json'
if (-not (Test-Path -LiteralPath $resultPath)) {
    Write-Error "Sandbox test run timed out or produced no result. Log directory: $runDir"
    exit 1
}
$result = Get-Content -LiteralPath $resultPath -Raw -Encoding UTF8 | ConvertFrom-Json
Write-Output "Log directory: $runDir"
Write-Output "Sandbox summary: passed=$($result.passed), failed=$($result.failed), skipped=$($result.skipped)"
if ($result.failed -ne 0) { exit 1 }
