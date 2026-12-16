<#
.SYNOPSIS
    Verify a branch on win-serv
.DESCRIPTION
    Sends a committed branch to the verification machine, win-serv, which
    builds it, runs every automatic test and answers green or red for that
    exact commit. Takes the branch checked out in this worktree, or the one
    named, and refuses when the worktree holding it has uncommitted changes.
    The branch travels over SSH into a repository of the verification
    machine's own; nothing goes to GitHub. One verification runs at a time
    there: a second request is refused and names the one in progress. The UI
    self-check is not part of the verdict. Exit code: 0 green, 1 red, 2 no
    verdict (the branch or the machine was not ready), 3 busy.
.NOTES
    section: Run
    order: 128
    action: Verify branch |
#>

[CmdletBinding(PositionalBinding = $false)]
param(
    [string]$Branch,
    [string]$Target,
    [string]$Server = 'win-serv'
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$started = Get-Date

function Stop-NoVerdict([string]$Message) {
    Write-Host "NO VERDICT  $Message" -ForegroundColor Yellow
    exit 2
}

$repo = if ($Target) { (Resolve-Path -LiteralPath $Target).Path } else { Split-Path -Parent $PSScriptRoot }

if (-not $Branch) {
    $Branch = (& git -C $repo symbolic-ref --quiet --short HEAD 2>$null)
    if (-not $Branch) { Stop-NoVerdict "$repo is not on a branch (detached HEAD). Name one with -Branch." }
}
$sha = (& git -C $repo rev-parse --verify --quiet "refs/heads/$Branch^{commit}" 2>$null)
if (-not $sha) { Stop-NoVerdict "No local branch named '$Branch' in $repo." }
$sha = $sha.Trim()

$holder = $null
$current = $null
foreach ($line in (& git -C $repo worktree list --porcelain)) {
    if ($line -like 'worktree *') { $current = $line.Substring(9) }
    elseif ($line -eq "branch refs/heads/$Branch") { $holder = $current }
}
if ($holder) {
    $dirty = @(& git -C $holder status --porcelain --untracked-files=normal)
    if ($dirty.Count -gt 0) {
        Stop-NoVerdict "$holder has $($dirty.Count) uncommitted change(s) on $Branch. Commit or stash them first."
    }
}

Write-Host "Verifying $Branch at $sha on $Server..." -ForegroundColor DarkGray

function ConvertTo-RemoteCommand([string]$Script) {
    "pwsh -NoProfile -NonInteractive -EncodedCommand $([Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($Script)))"
}

$prepare = @'
$ErrorActionPreference = 'Stop'
$repo = Join-Path $env:LOCALAPPDATA 'deckle-verify\deckle'
if (-not (Test-Path (Join-Path $repo '.git'))) {
    & git init --quiet $repo; if ($LASTEXITCODE) { exit 1 }
    # Deckle tracks symbolic links (.claude/skills), and a suite checks them;
    # without this, Git for Windows writes them as plain files.
    & git -C $repo config core.symlinks true
}
$repo.Replace('\', '/')
'@
$remotePath = (& ssh -o ConnectTimeout=20 $Server (ConvertTo-RemoteCommand $prepare) 2>$null | Select-Object -Last 1)
if ($LASTEXITCODE -ne 0 -or -not $remotePath) { Stop-NoVerdict "Could not reach $Server over SSH, or could not prepare its repository." }

$pushOutput = & git -C $repo push --quiet --force --follow-tags "${Server}:$($remotePath.Trim())" "${sha}:refs/heads/verify/$Branch" 2>&1
if ($LASTEXITCODE -ne 0) {
    $pushOutput | Select-Object -Last 5 | ForEach-Object { Write-Host "      $_" }
    Stop-NoVerdict "git push to $Server failed."
}
$sent = [int]((Get-Date) - $started).TotalSeconds

$run = @"
`$ErrorActionPreference = 'Stop'
`$root = Join-Path `$env:LOCALAPPDATA 'deckle-verify'
`$runner = Join-Path `$root ('runner-' + [guid]::NewGuid().ToString('N') + '.ps1')
& git -C (Join-Path `$root 'deckle') show '${sha}:scripts/verify-branch-server.ps1' > `$runner
if (`$LASTEXITCODE -ne 0) { Write-Host 'NO VERDICT  The commit carries no scripts/verify-branch-server.ps1.'; exit 2 }
try {
    & pwsh -NoProfile -NonInteractive -File `$runner -Sha '$sha' -Branch '$($Branch.Replace("'", "''"))' -Root `$root
    exit `$LASTEXITCODE
} finally { Remove-Item -LiteralPath `$runner -ErrorAction SilentlyContinue }
"@
$output = [System.Collections.Generic.List[string]]::new()
& ssh -o ConnectTimeout=20 -o ServerAliveInterval=30 -o ServerAliveCountMax=4 $Server (ConvertTo-RemoteCommand $run) |
    ForEach-Object {
        $line = "$_"
        $output.Add($line)
        $color = switch -Regex ($line) { '^GREEN' { 'Green' } '^RED' { 'Red' } '^(BUSY|NO VERDICT)' { 'Yellow' } default { 'Gray' } }
        Write-Host $line -ForegroundColor $color
    }
$sshCode = $LASTEXITCODE

$minutes = [math]::Round(((Get-Date) - $started).TotalMinutes, 1)
$verdictLine = $output | Where-Object { $_ -match '^(GREEN|RED|BUSY|NO VERDICT)\s' } | Select-Object -First 1
$code = switch -Regex ($verdictLine) {
    "^GREEN .* $sha$" { 0; break }
    "^RED .* $sha$" { 1; break }
    '^BUSY' { 3; break }
    '^NO VERDICT' { 2; break }
    default { -1 }
}
if ($code -lt 0) {
    if ($sshCode -eq 255) { Stop-NoVerdict "The SSH connection to $Server dropped after $minutes min; the run there stopped with it." }
    Stop-NoVerdict "$Server gave no verdict naming $sha (ssh exit code $sshCode)."
}
if ($code -le 1) { Write-Host "      Sent in $sent s, verdict after $minutes min." -ForegroundColor DarkGray }
exit $code
