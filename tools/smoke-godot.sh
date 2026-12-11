# Sourced by the smoke tests (tools/smoke-online.sh, tools/smoke-debrief.sh): finds Godot, or downloads the Linux .NET
# build matching AllTheCircles.csproj once into the user cache. Needs ROOT, say and cannot; sets GODOT.
VERSION="$(sed -n 's/.*Godot\.NET\.Sdk\/\([0-9][0-9.]*\)".*/\1/p' AllTheCircles.csproj | head -n1)"
[ -n "$VERSION" ] || cannot "no Godot.NET.Sdk version in AllTheCircles.csproj"

if [ -z "${GODOT:-}" ]; then
    case "$(uname -s)" in Linux) ;; *) cannot "no GODOT set (the download is the Linux build; set GODOT to your Godot .NET editor)";; esac
    case "$(uname -m)" in x86_64) ;; *) cannot "no Godot download for $(uname -m); set GODOT";; esac
    CACHE="${XDG_CACHE_HOME:-$HOME/.cache}/all-the-circles/godot-$VERSION"
    NAME="Godot_v${VERSION}-stable_mono_linux_x86_64"
    GODOT="$CACHE/$NAME/Godot_v${VERSION}-stable_mono_linux.x86_64"
    if [ ! -x "$GODOT" ]; then
        command -v unzip >/dev/null || cannot "unzip not installed"
        URL="https://github.com/godotengine/godot/releases/download/${VERSION}-stable/${NAME}.zip"
        say "downloading Godot $VERSION (.NET, about 108 MB) once into $CACHE"
        mkdir -p "$CACHE" || cannot "cannot create $CACHE"
        curl -fsSL -o "$CACHE/godot.zip.part" "$URL" || cannot "download of $URL failed"
        mv "$CACHE/godot.zip.part" "$CACHE/godot.zip"
        unzip -q -o "$CACHE/godot.zip" -d "$CACHE" || cannot "unzip of $CACHE/godot.zip failed"
        rm -f "$CACHE/godot.zip"
        chmod +x "$GODOT" 2>/dev/null
        [ -x "$GODOT" ] || cannot "no Godot binary at $GODOT after unzip"
    else
        say "Godot $VERSION from cache: $GODOT"
    fi
fi
[ -e "$GODOT" ] || cannot "GODOT=$GODOT does not exist"
command -v dotnet >/dev/null || cannot "no .NET SDK (dotnet) on PATH"
command -v timeout >/dev/null || cannot "no timeout command"

