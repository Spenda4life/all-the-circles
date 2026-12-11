# Gets the latest main from GitHub, builds it, and starts the game. The desktop shortcut runs this.
# Any arguments are passed on to Godot.
#
# It plays main from its own folder, .claude\worktrees\play-main (a git worktree), never from the checkout you
# work in: whatever branch is checked out there, and any uncommitted work in it, is left alone. That folder
# belongs to the launcher; anything changed in it is thrown away on the next launch.
# If GitHub can't be reached, it plays the last main it fetched.

$env:GIT_TERMINAL_PROMPT = '0'
$self = Get-Content -LiteralPath $PSCommandPath -Raw

function Stop-Launch($message) {
    Write-Host "`n$message" -ForegroundColor Red
    if ([Environment]::UserInteractive -and -not [Console]::IsInputRedirected) { Read-Host 'Press Enter to close' }
    exit 1
}

# The main checkout, whether this copy runs from it or from the play folder.
$common = git -C $PSScriptRoot rev-parse --path-format=absolute --git-common-dir
if ($LASTEXITCODE -ne 0) { Stop-Launch 'This launcher is not inside the game''s git folder.' }
$repo = Split-Path $common
$play = Join-Path $repo '.claude\worktrees\play-main'

# dotnet: PATH first, then the per-user installs.
$dotnet = @(
    (Get-Command dotnet -ErrorAction SilentlyContinue).Source
    "$HOME\.dotnet\sdk-install\dotnet.exe"
    "$HOME\.dotnet\dotnet.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $dotnet) { Stop-Launch 'Could not find the .NET SDK.' }
$env:DOTNET_ROOT = Split-Path $dotnet
$env:DOTNET_ROLL_FORWARD = 'Major'

Write-Host 'Checking GitHub for updates (main)...'
git -C $repo fetch --quiet origin main
if ($LASTEXITCODE -ne 0) {
    Write-Host 'Could not reach GitHub. Playing the last main on this computer.' -ForegroundColor Yellow
    Start-Sleep -Seconds 3
}
$target = git -C $repo rev-parse --verify --quiet 'refs/remotes/origin/main^{commit}'
if (-not $target) { Stop-Launch 'No copy of main on this computer yet, and GitHub could not be reached.' }

if (-not (Test-Path (Join-Path $play '.git'))) {
    git -C $repo worktree prune
    git -C $repo worktree add --detach $play $target
    if ($LASTEXITCODE -ne 0) { Stop-Launch "Could not make the play folder $play." }
}
$before = git -C $play rev-parse HEAD
git -C $play checkout --quiet --force --detach $target
if ($LASTEXITCODE -ne 0) { Stop-Launch 'Could not update the play folder to main.' }
git -C $play clean --quiet -fd   # leftovers from an older main; ignored build output (.godot, bin, obj) is kept
if ($before -and $before -ne $target) {
    Write-Host "Updated. What's new:" -ForegroundColor Green
    git -C $play --no-pager log --oneline "$before..$target"
}
# Until this launcher is on main, keep it in the play folder so the shortcut keeps running it.
$playScript = Join-Path $play 'tools\Play.ps1'
if (-not (Select-String -LiteralPath $playScript -SimpleMatch 'play-main' -Quiet)) { Set-Content -LiteralPath $playScript -Value $self -NoNewline }

Set-Location $play

# Godot: the .NET build that matches the project file (read after updating, as it may have changed).
$version = [regex]::Match((Get-Content AllTheCircles.csproj -Raw), 'Godot\.NET\.Sdk/([\d.]+)').Groups[1].Value
$godot = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_*\*\Godot_v$version-stable_mono_win64.exe" -ErrorAction SilentlyContinue |
    Select-Object -First 1 -ExpandProperty FullName
if (-not $godot) { Stop-Launch "Could not find Godot $version (.NET build). Install it with: winget install GodotEngine.GodotEngine.Mono" }

Write-Host 'Building...'
& $dotnet build AllTheCircles.csproj -v quiet -nologo
if ($LASTEXITCODE -ne 0) { Stop-Launch 'The build failed, so the game was not started.' }

# A fresh play folder has no Godot import cache yet: make it once, without a window.
if (-not (Test-Path '.godot\imported') -and -not (Test-Path '.godot\uid_cache.bin')) {
    Write-Host 'First launch from this folder: preparing Godot...'
    & $godot --headless --path "$play" --import *> $null
}

Write-Host 'Starting the game...'
$godotArgs = @('--path', "`"$play`"") + $args
$game = Start-Process $godot -ArgumentList $godotArgs -PassThru
if ($game.WaitForExit(4000) -and $game.ExitCode -ne 0) { Stop-Launch "The game closed straight away (exit code $($game.ExitCode))." }
