param(
    [string]$OutputDir = 'C:\out',
    [string]$SourceDir = 'C:\pcoffee',
    [string]$WorkDir = 'C:\pcoffee-test'
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$utf8 = New-Object System.Text.UTF8Encoding($false)
$logPath = Join-Path $OutputDir 'sandbox-test-log.txt'
[System.IO.File]::WriteAllText($logPath, '', $utf8)

$script:passes = 0
$script:failures = 0
$script:skips = 0

function Log([string]$message) {
    [System.IO.File]::AppendAllText($logPath, $message + "`n", $utf8)
}

function Check([string]$name, [bool]$condition, [string]$detail = '') {
    if ($condition) {
        $script:passes++
        Log "PASS $name"
    } else {
        $script:failures++
        Log ("FAIL $name" + $(if ($detail) { " => $detail" } else { '' }))
    }
}

function Skip([string]$name, [string]$reason) {
    $script:skips++
    Log "SKIP $name => $reason"
}

function Invoke-Pc {
    param([string[]]$PcArgs)
    $ErrorActionPreference = 'Continue'
    $output = (& $script:pc @PcArgs 2>&1 | Out-String).Trim()
    $script:lastExit = $LASTEXITCODE
    return $output
}

try {
    $src = $SourceDir
    $work = $WorkDir
    if (Test-Path $work) { Remove-Item -Recurse -Force $work }
    New-Item -ItemType Directory -Force -Path $work | Out-Null
    foreach ($dir in 'src', 'scripts', 'tests') {
        Copy-Item -Path (Join-Path $src $dir) -Destination $work -Recurse -Force
    }

    Log "== Build and unit tests in Windows Sandbox =="
    $buildOut = (& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $work 'scripts\build.ps1') 2>&1 | Out-String).Trim()
    $buildExit = $LASTEXITCODE
    Log $buildOut
    Check 'build: scripts\build.ps1 succeeds' ($buildExit -eq 0) "exit=$buildExit"
    $script:pc = Join-Path $work 'bin\pc.exe'
    $trayExe = Join-Path $work 'bin\pcoffee.exe'
    Check 'build: pc.exe and pcoffee.exe exist' ((Test-Path $script:pc) -and (Test-Path $trayExe))

    $unitOut = (& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $work 'tests\run-tests.ps1') 2>&1 | Out-String).Trim()
    $unitExit = $LASTEXITCODE
    Log $unitOut
    Check 'unit tests: run-tests.ps1 succeeds' ($unitExit -eq 0 -and $unitOut -match 'Passed: \d+, failed: 0') "exit=$unitExit"

    Log "== CLI and tray smoke =="
    [void](Invoke-Pc @('tray', 'exit'))
    Start-Sleep -Milliseconds 300
    $configDir = Join-Path $env:LOCALAPPDATA 'pcoffee'
    if (Test-Path $configDir) { Remove-Item -Recurse -Force $configDir }
    $runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
    Remove-ItemProperty -Path $runKey -Name pcoffee -ErrorAction SilentlyContinue

    $out = Invoke-Pc @('status')
    Check 'tray off: status exits non-zero' ($script:lastExit -ne 0 -and $out.Length -gt 0) "exit=$($script:lastExit) out=$out"

    $out = Invoke-Pc @('-v')
    Check 'version: output has identity mark and X.Y.Z' ($script:lastExit -eq 0 -and $out -match '^\s+\S+pcoffee \d+\.\d+\.\d+$') "out=$out"
    $out = Invoke-Pc @('--version')
    Check 'version: --version matches -v' ($script:lastExit -eq 0 -and $out -match '^\s+\S+pcoffee \d+\.\d+\.\d+$') "out=$out"

    $out = Invoke-Pc @('help')
    Check 'help: full list includes all command blocks' ($script:lastExit -eq 0 -and $out -match 'pc tray start \| exit' -and $out -match 'pc tray autostart add \| remove' -and $out -match 'pc status \| st' -and $out -match 'pc -v \| --version' -and $out -match 'pc lease mode prolong \| soon') "exit=$($script:lastExit) out=$out"
    $out = Invoke-Pc @('help', 'lease')
    Check 'help lease: filters lease commands' ($script:lastExit -eq 0 -and $out -match 'pc lease status' -and $out -notmatch 'pc sleep 60') "exit=$($script:lastExit) out=$out"

    $out = Invoke-Pc @('nope')
    Check 'errors: unknown command exits 1' ($script:lastExit -eq 1 -and $out.Length -gt 0) "exit=$($script:lastExit) out=$out"

    $out = Invoke-Pc @('tray', 'start')
    Check 'tray: start succeeds' ($script:lastExit -eq 0 -and $out -match 'Tray started') "exit=$($script:lastExit) out=$out"
    Start-Sleep -Milliseconds 500
    $out = Invoke-Pc @('tray', 'start')
    Check 'tray: second start is idempotent' ($script:lastExit -eq 0 -and $out -match 'already running') "exit=$($script:lastExit) out=$out"
    Check 'tray: process is running' ($null -ne (Get-Process pcoffee -ErrorAction SilentlyContinue))
    $out = Invoke-Pc @('status')
    Check 'status: tray off line' ($script:lastExit -eq 0 -and $out -match 'pcoffee \S*OFF') "exit=$($script:lastExit) out=$out"

    Log "== Autostart =="
    $out = Invoke-Pc @('tray', 'autostart', 'add')
    Check 'autostart: add succeeds' ($script:lastExit -eq 0 -and $out -match 'Autostart enabled') "exit=$($script:lastExit) out=$out"
    $regValue = (Get-ItemProperty -Path $runKey -Name pcoffee -ErrorAction SilentlyContinue).pcoffee
    Check 'autostart: registry value points to pcoffee.exe --tray' ($regValue -eq ('"' + $trayExe + '" --tray')) "value=$regValue"
    $out = Invoke-Pc @('tray', 'autostart')
    Check 'autostart: missing action shows usage' ($script:lastExit -eq 1 -and $out -match 'usage: pc tray autostart') "exit=$($script:lastExit) out=$out"
    $out = Invoke-Pc @('tray', 'autostart', 'remove')
    Check 'autostart: remove succeeds' ($script:lastExit -eq 0 -and $out -match 'Autostart disabled') "exit=$($script:lastExit) out=$out"
    $regValue = (Get-ItemProperty -Path $runKey -Name pcoffee -ErrorAction SilentlyContinue).pcoffee
    Check 'autostart: registry value removed' ($null -eq $regValue)
    $out = Invoke-Pc @('tray', 'autostart', 'remove')
    Check 'autostart: remove absent is idempotent' ($script:lastExit -eq 0) "exit=$($script:lastExit) out=$out"

    Log "== Theme, language, display =="
    $out = Invoke-Pc @('theme', 'mono')
    Check 'theme: mono succeeds' ($script:lastExit -eq 0 -and $out -match 'theme') "exit=$($script:lastExit) out=$out"
    $out = Invoke-Pc @('theme', 'color')
    Check 'theme: color succeeds' ($script:lastExit -eq 0 -and $out -match 'theme') "exit=$($script:lastExit) out=$out"
    $out = Invoke-Pc @('lang', 'ru')
    Check 'lang: ru succeeds' ($script:lastExit -eq 0 -and $out.Length -gt 0) "exit=$($script:lastExit) out=$out"
    $out = Invoke-Pc @('lang', 'en')
    Check 'lang: en succeeds' ($script:lastExit -eq 0 -and $out.Length -gt 0) "exit=$($script:lastExit) out=$out"
    $out = Invoke-Pc @('display', 'hold')
    Check 'display: hold succeeds' ($script:lastExit -eq 0 -and $out.Length -gt 0) "exit=$($script:lastExit) out=$out"
    $out = Invoke-Pc @('display', 'release')
    Check 'display: release succeeds' ($script:lastExit -eq 0 -and $out.Length -gt 0) "exit=$($script:lastExit) out=$out"

    Log "== Timers: hold, sleep, awake =="
    $out = Invoke-Pc @('hold', '90')
    Check 'hold: set works and status is ON' ($script:lastExit -eq 0 -and $out -match 'pcoffee \S*ON' -and $out -match 'hold till') "exit=$($script:lastExit) out=$out"
    $out = Invoke-Pc @('status')
    Check 'hold: visible in status' ($script:lastExit -eq 0 -and $out -match 'hold till') "out=$out"
    $out = Invoke-Pc @('hold', 'reset')
    Check 'hold: reset returns OFF' ($script:lastExit -eq 0 -and $out -match 'pcoffee \S*OFF') "exit=$($script:lastExit) out=$out"

    $out = Invoke-Pc @('sleep', '60')
    Check 'sleep: timer set and visible' ($script:lastExit -eq 0 -and $out -match 'sleep at') "exit=$($script:lastExit) out=$out"
    $out = Invoke-Pc @('sleep', 'reset')
    Check 'sleep: reset returns OFF' ($script:lastExit -eq 0 -and $out -match 'pcoffee \S*OFF') "exit=$($script:lastExit) out=$out"

    $out = Invoke-Pc @('hold', '30')
    $out = Invoke-Pc @('sleep', '60')
    Check 'timers: hold and sleep can coexist when windows do not overlap' ($script:lastExit -eq 0 -and $out -match 'hold till' -and $out -match 'sleep at') "exit=$($script:lastExit) out=$out"
    $out = Invoke-Pc @('release')
    Check 'release: cancels all timers and returns OFF' ($script:lastExit -eq 0 -and $out -match 'pcoffee \S*OFF') "exit=$($script:lastExit) out=$out"

    $out = Invoke-Pc @('lease', 'hold', 'sandbox', '60')
    Check 'lease: hold works' ($script:lastExit -eq 0 -and $out -match 'held') "exit=$($script:lastExit) out=$out"
    $out = Invoke-Pc @('lease', 'status')
    Check 'lease: status lists active lease' ($script:lastExit -eq 0 -and $out -match 'sandbox' -and $out -match 'combined: on') "exit=$($script:lastExit) out=$out"
    $out = Invoke-Pc @('lease', 'release', 'sandbox')
    Check 'lease: release removes lease' ($script:lastExit -eq 0 -and $out -match 'released') "exit=$($script:lastExit) out=$out"

    $out = Invoke-Pc @('awake', '60')
    if ($script:lastExit -eq 0) {
        Check 'awake: timer set and visible' ($out -match 'wake at') "out=$out"
        $taskQuery = (& schtasks.exe /Query /TN pcoffee-awake 2>&1 | Out-String)
        Check 'awake: scheduled task exists while armed' ($LASTEXITCODE -eq 0) $taskQuery
        $out = Invoke-Pc @('awake', 'reset')
        Check 'awake: reset clears timer' ($script:lastExit -eq 0 -and $out -match 'pcoffee \S*OFF') "exit=$($script:lastExit) out=$out"
        $taskQuery = (& schtasks.exe /Query /TN pcoffee-awake 2>&1 | Out-String)
        Check 'awake: scheduled task removed' ($LASTEXITCODE -ne 0)
    } else {
        Skip 'awake timer' "not available in this session (exit=$($script:lastExit)): $out"
    }

    $out = Invoke-Pc @('wake', '00:11:22:33:44:55', '--dry-run')
    Check 'wake: dry-run reports 102-byte magic packet' ($script:lastExit -eq 0 -and $out -match 'dry-run' -and $out -match '102') "exit=$($script:lastExit) out=$out"

    Log "== Tray exit and purge =="
    $out = Invoke-Pc @('tray', 'exit')
    Check 'tray: exit succeeds' ($script:lastExit -eq 0 -and $out.Length -gt 0) "exit=$($script:lastExit) out=$out"
    Start-Sleep -Milliseconds 700
    Check 'tray: process exits after tray exit' ($null -eq (Get-Process pcoffee -ErrorAction SilentlyContinue))
    $out = Invoke-Pc @('status')
    Check 'tray off after exit' ($script:lastExit -ne 0) "exit=$($script:lastExit)"

    $out = Invoke-Pc @('tray', 'start')
    Check 'tray: restart succeeds' ($script:lastExit -eq 0) "exit=$($script:lastExit) out=$out"
    Start-Sleep -Milliseconds 500
    $out = Invoke-Pc @('hold', '90')
    $out = Invoke-Pc @('tray', 'autostart', 'add')
    $out = Invoke-Pc @('purge')
    Check 'purge: succeeds' ($script:lastExit -eq 0 -and $out -match 'pcoffee') "exit=$($script:lastExit) out=$out"
    Start-Sleep -Milliseconds 500
    $regValue = (Get-ItemProperty -Path $runKey -Name pcoffee -ErrorAction SilentlyContinue).pcoffee
    Check 'purge: autostart removed' ($null -eq $regValue)
    Check 'purge: config directory removed' (-not (Test-Path $configDir))
    Check 'purge: tray stopped' ($null -eq (Get-Process pcoffee -ErrorAction SilentlyContinue))
}
catch {
    $script:failures++
    Log ("FATAL " + $_.Exception.Message)
}
finally {
    Log ''
    Log ("Sandbox tests: passed $($script:passes), failed $($script:failures), skipped $($script:skips)")
    $result = [ordered]@{
        passed = $script:passes
        failed = $script:failures
        skipped = $script:skips
        timestamp = (Get-Date).ToString('o')
    }
    [System.IO.File]::WriteAllText((Join-Path $OutputDir 'result.json'), ($result | ConvertTo-Json), $utf8)
    [System.IO.File]::WriteAllText((Join-Path $OutputDir 'DONE'), 'done', $utf8)
}

if ($script:failures -ne 0) { exit 1 }
