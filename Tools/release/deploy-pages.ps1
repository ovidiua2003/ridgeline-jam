<#
.SYNOPSIS
  Publishes the web build (Builds\Web) to the gh-pages branch of this repo's GitHub "origin" remote.
  The branch only ever holds the latest build (one commit, force-pushed), so the repo stays small.
  First time only: on GitHub, Settings > Pages > Source "Deploy from a branch", Branch "gh-pages" / (root).
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File Tools\release\deploy-pages.ps1
#>
$ErrorActionPreference = "Stop"

function Invoke-Git {
  $old = $ErrorActionPreference; $ErrorActionPreference = "Continue"
  & git @args | Out-Host
  $code = $LASTEXITCODE; $ErrorActionPreference = $old
  if ($code -ne 0) { throw "git $($args -join ' ') failed (exit code $code)" }
}

$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = (Resolve-Path (Join-Path $here "..\..")).Path
$web = Join-Path $root "Builds\Web"
if (-not (Test-Path (Join-Path $web "index.html"))) { throw "No web build yet. In Unity: Ridgeline > Build > Web (GitHub Pages)." }

$ErrorActionPreference = "Continue"
$remote = (& git -C $root remote get-url origin) 2>$null
$ErrorActionPreference = "Stop"
if (-not $remote) { throw "This repo has no 'origin' remote yet. Push it to GitHub first (see README.md)." }

$tmp = Join-Path $env:TEMP "ridgeline-pages"
if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
Copy-Item $web $tmp -Recurse
New-Item (Join-Path $tmp ".nojekyll") -ItemType File -Force | Out-Null

Push-Location $tmp
try {
  Invoke-Git "init" "-q"
  Invoke-Git "checkout" "-q" "-b" "gh-pages"
  Invoke-Git "config" "core.autocrlf" "false"
  Invoke-Git "add" "-A"
  Invoke-Git "commit" "-q" "-m" "Deploy web build"
  Write-Host "Pushing to $remote (gh-pages)..."
  Invoke-Git "push" "--force" $remote "gh-pages"
} finally { Pop-Location }
Remove-Item $tmp -Recurse -Force

if ($remote -match "github\.com[:/]([^/]+)/([^/.]+)") {
  Write-Host "`nDone. The game will be at https://$($Matches[1].ToLower()).github.io/$($Matches[2])/ in a minute or two." -ForegroundColor Green
}
Write-Host "First time only: GitHub > repo Settings > Pages > Source 'Deploy from a branch', Branch 'gh-pages' / (root)."
