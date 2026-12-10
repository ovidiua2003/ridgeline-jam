<#
.SYNOPSIS
  Turns the Unity builds in Builds\Windows and Builds\Linux into release files in Builds\Release:
    RidgelineJam-<version>-windows-setup.exe   (installer; needs Inno Setup 6.3+)
    RidgelineJam-<version>-windows-portable.zip
    RidgelineJam-<version>-linux.tar.gz        (with install.sh)
  With -Publish it also creates a GitHub Release v<version> with those files (needs the GitHub CLI, gh).
  The version is "Version" in Unity's Player Settings.
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File Tools\release\make-release.ps1
  powershell -ExecutionPolicy Bypass -File Tools\release\make-release.ps1 -Publish
#>
param([switch]$Publish)
$ErrorActionPreference = "Stop"

function Invoke-Tool {
  # Runs a command-line tool and stops on failure (its stderr chatter is not treated as an error).
  param([string]$Exe, [Parameter(ValueFromRemainingArguments = $true)][string[]]$Rest)
  $old = $ErrorActionPreference; $ErrorActionPreference = "Continue"
  & $Exe @Rest | Out-Host
  $code = $LASTEXITCODE; $ErrorActionPreference = $old
  if ($code -ne 0) { throw "$Exe failed (exit code $code)" }
}

$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = (Resolve-Path (Join-Path $here "..\..")).Path
$builds = Join-Path $root "Builds"
$win = Join-Path $builds "Windows"
$lin = Join-Path $builds "Linux"
$out = Join-Path $builds "Release"

$settings = Get-Content (Join-Path $root "ProjectSettings\ProjectSettings.asset") -Raw
if ($settings -match "bundleVersion:\s*(\S+)") { $version = $Matches[1] } else { $version = "0.1.0" }
Write-Host "Packaging Ridgeline Jam $version" -ForegroundColor Yellow

if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory $out | Out-Null
$files = @()
$skip = '_DoNotShip$|_ButDontShipItWithYourGame$'   # Unity's debug folders, not for players

function Copy-Game($from, $to) {
  New-Item -ItemType Directory $to -Force | Out-Null
  Get-ChildItem $from | Where-Object { $_.Name -notmatch $skip } | ForEach-Object { Copy-Item $_.FullName $to -Recurse }
}

# ---------------- Windows: portable zip + installer
if (Test-Path (Join-Path $win "RidgelineJam.exe")) {
  $stage = Join-Path $out "RidgelineJam-$version-windows"
  Copy-Game $win $stage
  $zip = "$stage-portable.zip"
  Write-Host "Zipping $zip"
  Compress-Archive -Path "$stage\*" -DestinationPath $zip
  $files += $zip

  $iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
            "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
  if ($iscc) {
    Write-Host "Building the installer"
    Invoke-Tool $iscc "/Q" "/DAppVersion=$version" "/DSourceDir=$stage" "/DOutputDir=$out" (Join-Path $here "ridgeline.iss")
    $files += Join-Path $out "RidgelineJam-$version-windows-setup.exe"
  } else {
    Write-Warning "Inno Setup 6 isn't installed, so there's no Windows installer this time (the portable zip is made). Get it free from https://jrsoftware.org/isdl.php"
  }
  Remove-Item $stage -Recurse -Force
} else { Write-Warning "No Windows build in $win. In Unity: Ridgeline > Build > Windows." }

# ---------------- Linux: tar.gz with install.sh
if (Test-Path (Join-Path $lin "RidgelineJam.x86_64")) {
  $name = "RidgelineJam-$version-linux"
  $stage = Join-Path $out $name
  Copy-Game $lin (Join-Path $stage "game")
  Copy-Item (Join-Path $here "linux\*") $stage
  $tgz = Join-Path $out "$name.tar.gz"
  Write-Host "Packing $tgz"
  Invoke-Tool "tar" "-czf" $tgz "-C" $out $name
  $files += $tgz
  Remove-Item $stage -Recurse -Force
} else { Write-Warning "No Linux build in $lin. In Unity: Ridgeline > Build > Linux." }

if ($files.Count -eq 0) { throw "Nothing to package. Build the game in Unity first (Ridgeline > Build)." }
Write-Host "`nRelease files in $out" -ForegroundColor Green
$files | ForEach-Object { "  {0}  ({1:N0} MB)" -f (Split-Path $_ -Leaf), ((Get-Item $_).Length / 1MB) } | Out-Host

# ---------------- GitHub Release
if ($Publish) {
  if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { throw "Publishing needs the GitHub CLI: https://cli.github.com (then run: gh auth login)" }
  $tag = "v$version"
  $notes = @"
Ridgeline Jam $version

**Windows:** download ``RidgelineJam-$version-windows-setup.exe`` and run it, or unzip the portable zip and start ``RidgelineJam.exe``.
**Linux:** extract ``RidgelineJam-$version-linux.tar.gz`` and run ``bash install.sh`` (adds it to your applications menu).

Controls: W/S or Up/Down gas and brake, A/D or Left/Right tilt, Backspace respawn, R restart, G ghost, Esc menu. Controllers work too.
"@
  Write-Host "Publishing GitHub Release $tag"
  Push-Location $root
  try { Invoke-Tool "gh" "release" "create" $tag @files "--title" "Ridgeline Jam $version" "--notes" $notes }
  finally { Pop-Location }
}
