param(
    [string]$Tag = '',
    [string]$RepoPath = '',
    [string]$OutFile = ''
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

if (-not $RepoPath) {
    $RepoPath = Split-Path -Parent $PSScriptRoot
}
$root = (Resolve-Path -LiteralPath $RepoPath).Path

function Invoke-Git {
    param([string[]]$Arguments)
    $ErrorActionPreference = 'Continue'
    $output = @(& git -C $root @Arguments 2>$null)
    $code = $LASTEXITCODE
    return @{ Output = $output; ExitCode = $code }
}

if (-not $Tag) {
    $tagResult = Invoke-Git @('describe', '--tags', '--exact-match')
    if ($tagResult.ExitCode -ne 0 -or $tagResult.Output.Count -eq 0) {
        throw 'Release tag is required (-Tag).'
    }
    $Tag = $tagResult.Output[-1].Trim()
}

$verifyResult = Invoke-Git @('rev-parse', '--verify', '--quiet', "$Tag^{commit}")
if ($verifyResult.ExitCode -ne 0) {
    throw "Release tag not found: $Tag"
}

$prevResult = Invoke-Git @('describe', '--tags', '--abbrev=0', '--match', 'v*', "$Tag^")
$prev = $null
if ($prevResult.ExitCode -eq 0 -and $prevResult.Output.Count -gt 0) {
    $prev = $prevResult.Output[-1].Trim()
}
$range = if ($prev) { "$prev..$Tag" } else { $Tag }

$logResult = Invoke-Git @('log', '--format=%s', '--encoding=UTF-8', $range)
if ($logResult.ExitCode -ne 0) {
    throw "git log failed for range: $range"
}

$excludedScopes = @('docs', 'research', 'initiative', 'release', 'plans', 'ci', 'test')
$features = @()
$fixes = @()
foreach ($subject in $logResult.Output) {
    $text = $subject.Trim()
    if (-not $text) { continue }
    $match = [regex]::Match($text, '^(feat|fix)(?:\(([^)]+)\))?!?:\s+(.+)$')
    if (-not $match.Success) { continue }
    $type = $match.Groups[1].Value
    $scope = $match.Groups[2].Value
    if ($scope -and ($excludedScopes -contains $scope.ToLowerInvariant())) { continue }
    $message = $match.Groups[3].Value
    $entry = if ($scope) { "- **${scope}:** $message" } else { "- $message" }
    if ($type -eq 'feat') { $features += $entry } else { $fixes += $entry }
}

$lines = @()
if ($features.Count -gt 0) {
    $lines += '## Features'
    $lines += ''
    $lines += $features
    $lines += ''
}
if ($fixes.Count -gt 0) {
    $lines += '## Fixes'
    $lines += ''
    $lines += $fixes
    $lines += ''
}
if ($lines.Count -eq 0) {
    $lines += '_No user-facing changes._'
}
$content = (($lines -join "`n").TrimEnd()) + "`n"

if ($OutFile) {
    [System.IO.File]::WriteAllText($OutFile, $content, (New-Object System.Text.UTF8Encoding($false)))
} else {
    Write-Output $content
}
