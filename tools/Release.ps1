# Cuts a release friends can install: exports the game for Windows, builds AllTheCircles-Setup-<version>.exe with Inno
# Setup, and publishes it as a GitHub Release tagged v<version>.
#
#   tools\Release.ps1 0.2.0               # from an up-to-date main, with nothing uncommitted
#   tools\Release.ps1 0.2.0 -NoPublish    # build and test the installer only (no tag pushed, no release)
#   tools\Release.ps1 0.2.0 -AnyCommit    # release a commit that is not on main yet
#
# Needs: the .NET SDK, Godot 4.7.2 .NET (winget install GodotEngine.GodotEngine.Mono), Inno Setup 6
# (winget install JRSoftware.InnoSetup) and gh signed in. The Godot export templates are downloaded if missing.
# The version players see comes from the tag: the build stamps v<version> (Directory.Build.targets), so the tag is made
# before the export and removed again if anything fails before publishing.

param(
    [Parameter(Mandatory = $true)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [switch]$NoPublish,
    [switch]$AnyCommit
)
$ErrorActionPreference = 'Stop'
$env:GIT_TERMINAL_PROMPT = '0'
$tag = "v$Version"
$repo = (git -C $PSScriptRoot rev-parse --show-toplevel).Trim()
Set-Location $repo

function Fail($message) { Write-Host "`n$message" -ForegroundColor Red; exit 1 }
function Run($what) { & $what[0] @($what | Select-Object -Skip 1); if ($LASTEXITCODE -ne 0) { throw "failed ($LASTEXITCODE): $($what -join ' ')" } }

# --- tools
$dotnet = @((Get-Command dotnet -ErrorAction SilentlyContinue).Source, "$HOME\.dotnet\sdk-install\dotnet.exe", "$HOME\.dotnet\dotnet.exe") |
    Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $dotnet) { Fail 'Could not find the .NET SDK.' }
$env:DOTNET_ROOT = Split-Path $dotnet
$env:DOTNET_ROLL_FORWARD = 'Major'

$godotVersion = [regex]::Match((Get-Content AllTheCircles.csproj -Raw), 'Godot\.NET\.Sdk/([\d.]+)').Groups[1].Value
$godot = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_*\*\Godot_v$godotVersion-stable_mono_win64_console.exe" -ErrorAction SilentlyContinue |
    Select-Object -First 1 -ExpandProperty FullName
if ($env:GODOT) { $godot = $env:GODOT }
if (-not $godot) { Fail "Could not find Godot $godotVersion (.NET build). Install it with: winget install GodotEngine.GodotEngine.Mono" }

$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { Fail 'Could not find Inno Setup 6. Install it with: winget install JRSoftware.InnoSetup' }

if (-not $NoPublish) {
    gh auth status *> $null
    if ($LASTEXITCODE -ne 0) { Fail 'gh is not signed in. Run: gh auth login' }
}

# --- export templates (about 1.2 GB, once per Godot version)
$templates = "$env:APPDATA\Godot\export_templates\$godotVersion.stable.mono"
if (-not (Test-Path "$templates\windows_release_x86_64.exe")) {
    Write-Host "Downloading the Godot $godotVersion export templates (about 1.2 GB, once)..."
    $tpz = Join-Path $env:TEMP "godot-$godotVersion-templates.tpz"
    $unz = Join-Path $env:TEMP "godot-$godotVersion-templates"
    Invoke-WebRequest "https://github.com/godotengine/godot/releases/download/$godotVersion-stable/Godot_v$godotVersion-stable_mono_export_templates.tpz" -OutFile $tpz
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    if (Test-Path $unz) { Remove-Item -Recurse -Force $unz }
    [System.IO.Compression.ZipFile]::ExtractToDirectory($tpz, $unz)
    New-Item -ItemType Directory -Force $templates | Out-Null
    Get-ChildItem "$unz\templates" | Move-Item -Destination $templates -Force
    Remove-Item -Recurse -Force $unz, $tpz
}

# --- the commit to release
if (git status --porcelain --untracked-files=no) { Fail 'There are uncommitted changes. Commit or set them aside first: a release is built from a commit.' }
git fetch --quiet origin main --tags
if (-not $AnyCommit) {
    git merge-base --is-ancestor HEAD origin/main
    if ($LASTEXITCODE -ne 0) { Fail 'This commit is not on main. Check out an up-to-date main (or pass -AnyCommit).' }
}
if (git tag --list $tag) { Fail "Tag $tag already exists. Pick the next version." }
$commit = (git rev-parse --short=12 HEAD).Trim()
$previous = git tag --list 'v[0-9]*' --merged HEAD --sort=-v:refname | Select-Object -First 1

$out = Join-Path $repo "export\$tag"
$game = Join-Path $out 'game'
git tag -a $tag -m "All the Circles $Version"
$published = $false
try {
    if (Test-Path $out) { Remove-Item -Recurse -Force $out }
    New-Item -ItemType Directory -Force $game | Out-Null

    Write-Host "Building $tag ($commit)..."
    Run @($dotnet, 'build', 'AllTheCircles.csproj', '-v', 'quiet', '-nologo')
    # Godot's export wants a solution file beside the project; .sln files are ignored by git, so make one if missing.
    if (-not (Test-Path 'AllTheCircles.sln')) {
        Run @($dotnet, 'new', 'sln', '--name', 'AllTheCircles', '--format', 'sln')
        Run @($dotnet, 'sln', 'AllTheCircles.sln', 'add', 'AllTheCircles.csproj')
    }
    Run @($godot, '--headless', '--path', $repo, '--import')
    Write-Host 'Exporting for Windows...'
    Run @($godot, '--headless', '--path', $repo, '--export-release', 'Windows Desktop', "$game\AllTheCircles.exe")

    # Smoke test: the exported game hosts a short match with a bot in the seat, then quits on its own.
    Write-Host 'Testing the exported game...'
    $log = Join-Path $out 'smoke.log'
    $p = Start-Process "$game\AllTheCircles.exe" -ArgumentList @('--headless', '--log-file', "`"$log`"", '--', '--host', '--botseat', '--autostart=1', '--netstats', '--norecord', '--quit=8', '--port=47899') -PassThru -Wait
    $text = if (Test-Path $log) { Get-Content $log -Raw } else { '' }
    if ($p.ExitCode -ne 0 -or $text -notmatch [regex]::Escape("[build] v$Version ($commit)") -or $text -notmatch 'phase Playing' -or $text -match 'SCRIPT ERROR|Unhandled exception') {
        Write-Host $text
        throw "The exported game failed its smoke test (exit $($p.ExitCode)); log: $log"
    }

    Write-Host 'Building the installer...'
    Run @($iscc, '/Q', "/DAppVersion=$Version", "/DSourceDir=$game", "/DOutputDir=$out", 'tools\installer\AllTheCircles.iss')
    $setup = Join-Path $out "AllTheCircles-Setup-$Version.exe"
    Write-Host ("Installer: {0} ({1:N0} MB)" -f $setup, ((Get-Item $setup).Length / 1MB)) -ForegroundColor Green
    if ($NoPublish) { return }

    $range = if ($previous) { "$previous..HEAD" } else { 'HEAD~20..HEAD' }
    $changes = (git log --no-merges --format='- %s' $range) -join "`n"
    $notes = @"
**Install:** download ``AllTheCircles-Setup-$Version.exe`` below and run it. Windows SmartScreen may say it protects your PC: choose **More info > Run anyway** (the installer is not code-signed). It adds Start menu and desktop shortcuts, lets the game through the Windows firewall for hosting, and installs over an older version.

**Already have it?** Start the game and it updates itself: say Yes when Windows asks. On 0.4.0, click **Update to version $Version** on the menu.

**Play together:** everyone installs the same version (the menu shows it in the corner). One player picks **Host online game**, the others **Join online game**. Over the internet the host forwards UDP port 47800 on their router.

Build ``$commit``.

### Changes
$changes
"@
    Run @('git', 'push', 'origin', $tag)
    $notesFile = Join-Path $out 'notes.md'
    Set-Content -LiteralPath $notesFile -Value $notes -Encoding utf8
    Run @('gh', 'release', 'create', $tag, $setup, '--title', "All the Circles $Version", '--notes-file', $notesFile, '--verify-tag')
    $published = $true
    Write-Host "`nReleased: https://github.com/Spenda4life/all-the-circles/releases/tag/$tag" -ForegroundColor Green
}
finally {
    # Keep the tag only once it is published; a test build or a failed run leaves no tag behind.
    if (-not $published) { git tag -d $tag *> $null }
}
