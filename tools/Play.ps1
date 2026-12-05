# Gets the latest version of the current branch from GitHub, builds it, and starts the game.
# The desktop shortcut runs this. Any arguments are passed on to Godot.
# If the update fails (offline, conflicting local changes), it plays the local copy instead.

$repo = Split-Path $PSScriptRoot
Set-Location $repo
$env:GIT_TERMINAL_PROMPT = '0'

function Stop-Launch($message) {
    Write-Host "`n$message" -ForegroundColor Red
    if ([Environment]::UserInteractive -and -not [Console]::IsInputRedirected) { Read-Host 'Press Enter to close' }
    exit 1
}

# dotnet: PATH first, then the per-user installs.
$dotnet = @(
    (Get-Command dotnet -ErrorAction SilentlyContinue).Source
    "$HOME\.dotnet\sdk-install\dotnet.exe"
    "$HOME\.dotnet\dotnet.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $dotnet) { Stop-Launch 'Could not find the .NET SDK.' }
$env:DOTNET_ROOT = Split-Path $dotnet
$env:DOTNET_ROLL_FORWARD = 'Major'

$branch = git rev-parse --abbrev-ref HEAD
$upstream = git for-each-ref --format='%(upstream:short)' "refs/heads/$branch"
if ($upstream) {
    # The branch may track one that was never pushed or was deleted on GitHub: ask GitHub, not the local config.
    $remote = git config "branch.$branch.remote"
    $remoteRef = git config "branch.$branch.merge"
    git ls-remote --exit-code --heads $remote $remoteRef *> $null
    if ($LASTEXITCODE -eq 2) { $upstream = $null } # 2 = GitHub answered and the branch is not there
}
if (-not $upstream) {
    # Nothing to update from: this branch is not on GitHub.
    Write-Host "Branch '$branch' is only on this computer, so there is nothing to update. Playing it as is." -ForegroundColor Yellow
}
else {
    Write-Host "Checking GitHub for updates ($branch)..."
    $before = git rev-parse HEAD
    git pull --ff-only --no-rebase
    if ($LASTEXITCODE -ne 0) {
        Write-Host 'Could not update. Playing the version on this computer.' -ForegroundColor Yellow
        Start-Sleep -Seconds 3
    }
    elseif ($before -ne (git rev-parse HEAD)) {
        Write-Host "Updated. What's new:" -ForegroundColor Green
        git --no-pager log --oneline "$before..HEAD"
    }
}

# Godot: the .NET build that matches the project file (read after updating, as it may have changed).
$version = [regex]::Match((Get-Content AllTheCircles.csproj -Raw), 'Godot\.NET\.Sdk/([\d.]+)').Groups[1].Value
$godot = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_*\*\Godot_v$version-stable_mono_win64.exe" -ErrorAction SilentlyContinue |
    Select-Object -First 1 -ExpandProperty FullName
if (-not $godot) { Stop-Launch "Could not find Godot $version (.NET build). Install it with: winget install GodotEngine.GodotEngine.Mono" }

Write-Host 'Building...'
& $dotnet build AllTheCircles.csproj -v quiet -nologo
if ($LASTEXITCODE -ne 0) { Stop-Launch 'The build failed, so the game was not started.' }

Write-Host 'Starting the game...'
$godotArgs = @('--path', "`"$repo`"") + $args
$game = Start-Process $godot -ArgumentList $godotArgs -PassThru
if ($game.WaitForExit(4000) -and $game.ExitCode -ne 0) { Stop-Launch "The game closed straight away (exit code $($game.ExitCode))." }
