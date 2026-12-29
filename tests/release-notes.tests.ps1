$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$root = Split-Path -Parent $PSScriptRoot
$notesScript = Join-Path $root 'scripts\release-notes.ps1'
$tmp = Join-Path ([System.IO.Path]::GetTempPath()) ('pcoffee-release-notes-test-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $tmp | Out-Null

$passes = 0
$failures = 0
function Check([string]$name, [bool]$condition) {
    if ($condition) {
        $script:passes++
        Write-Output "PASS $name"
    } else {
        $script:failures++
        Write-Output "FAIL $name"
    }
}

function Commit([string]$message, [string]$body = '') {
    $commitArgs = @('-C', $tmp, 'commit', '--allow-empty', '-q', '-m', $message)
    if ($body) { $commitArgs += @('-m', $body) }
    & git @commitArgs
    if ($LASTEXITCODE -ne 0) { throw "git commit failed: $message" }
}

try {
    & git -C $tmp init -q
    if ($LASTEXITCODE -ne 0) { throw 'git init failed' }
    & git -C $tmp config user.name 'Test'
    & git -C $tmp config user.email 'test@example.invalid'

    Commit 'chore: init'
    Commit 'fix: base fix'
    & git -C $tmp tag v1.0.0

    Commit 'feat(ui): first feature'
    Commit 'fix(cli): old fix'
    Commit 'docs: skip docs'
    Commit 'feat(cli): second feature'
    Commit 'perf(tray): faster status'
    Commit 'fix(tray): newest fix' 'Closes #44'
    Commit 'feat(research): skip research'
    Commit 'feat(tests): skip tests'
    Commit 'perf: faster startup'
    Commit 'chore: skip chore'
    Commit 'feat(tray): newest feature' 'Closes #42'
    Commit 'fix(ui)!: breaking fix' "Fixes #7`nResolves owner/repo#9"
    & git -C $tmp tag v1.1.0

    $out = Join-Path $tmp 'notes.md'
    & $notesScript -RepoPath $tmp -Tag v1.1.0 -OutFile $out
    $notes = Get-Content -LiteralPath $out -Raw -Encoding UTF8
    $expected = @"
## Features

- **tray:** newest feature (#42)
- **cli:** second feature
- **ui:** first feature

## Fixes

- **ui:** breaking fix (#7, #9)
- **tray:** newest fix (#44)
- **cli:** old fix

## Performance Improvements

- faster startup
- **tray:** faster status
"@
    $expected = $expected -replace "`r`n", "`n"
    Check 'release notes: features, fixes, performance, refs, newest first, internal scopes skipped' ($notes -eq ($expected + "`n"))

    & git -C $tmp tag -d v1.0.0 | Out-Null
    & $notesScript -RepoPath $tmp -Tag v1.1.0 -OutFile $out
    $notes = Get-Content -LiteralPath $out -Raw -Encoding UTF8
    Check 'release notes: first tag includes all history' ($notes.Contains('- base fix') -and $notes.IndexOf('## Features') -lt $notes.IndexOf('## Fixes'))

    Commit 'chore: only internal change'
    & git -C $tmp tag v1.2.0
    & $notesScript -RepoPath $tmp -Tag v1.2.0 -OutFile $out
    $notes = Get-Content -LiteralPath $out -Raw -Encoding UTF8
    Check 'release notes: no user-facing commits fallback' ($notes.Trim() -eq '_No user-facing changes._')
}
finally {
    if (Test-Path -LiteralPath $tmp) { Remove-Item -Recurse -Force -LiteralPath $tmp }
}

Write-Output ''
Write-Output "Release notes tests: passed $passes, failed $failures"
if ($failures -ne 0) { exit 1 }
