#!/usr/bin/env bash
# Linux port of package_release.ps1: builds the Windows (win-x64) Release of the co-op fork on Linux and zips it
# with the installer, notices and VERSION.txt, plus a .sha256 next to the zip. Nothing is uploaded.
#
# Usage (from anywhere):
#   docs/coop/tools/package_release.sh [--allow-dirty] [--out DIR] [--runtime RID]
# Needs: dotnet (.NET 10 SDK), git, zip, sha256sum, and your Subnautica install
# (found automatically, or set SUBNAUTICA_INSTALLATION_PATH to the folder that holds Subnautica_Data).
#
# Difference from the .ps1: it does not inspect the DLLs for a Debug build (that check needs Windows PowerShell).
# It always builds with -c Release itself, so a Debug build cannot end up in the zip this way.
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
OUT_DIR="$(dirname "$REPO_ROOT")/release"
RUNTIME="win-x64"
ALLOW_DIRTY=0
while [[ $# -gt 0 ]]; do
    case "$1" in
        --allow-dirty) ALLOW_DIRTY=1; shift ;;
        --out) OUT_DIR="$2"; shift 2 ;;
        --runtime) RUNTIME="$2"; shift 2 ;;
        -h|--help) sed -n '2,11p' "$0"; exit 0 ;;
        *) echo "Unknown option: $1" >&2; exit 2 ;;
    esac
done

say() { echo "[$(date +%H:%M:%S)] $*"; }
die() { echo "ERROR: $*" >&2; exit 1; }
for tool in dotnet git zip sha256sum; do command -v "$tool" >/dev/null || die "'$tool' is not installed"; done

# ---- version
props="$REPO_ROOT/Directory.Build.props"
version="$(grep -oP '(?<=<Version>)[^<]+' "$props" | head -1)"
coop_build="$(grep -oP '(?<=<CoopBuild>)[^<]+' "$props" | head -1)"
mre_version="$(grep -oP '(?<=<MreVersion>)[^<]+' "$props" | head -1)"
[[ -n "$version" && -n "$coop_build" && -n "$mre_version" ]] || die "Version / CoopBuild / MreVersion not found in Directory.Build.props"
coop_version="$version-coop.$coop_build"
# the name players see, e.g. MultiNaughtica_1.9.0.1_MRE_build18
release_name="MultiNaughtica_${mre_version}_MRE_build${coop_build}"

# ---- clean tree (untracked files under docs/ do not count, like the .ps1)
cd "$REPO_ROOT"
commit="$(git rev-parse HEAD)"
branch="$(git rev-parse --abbrev-ref HEAD)"
dirty="$(git status --porcelain --untracked-files=all | grep -v '^?? docs/' || true)"
if [[ -n "$dirty" && $ALLOW_DIRTY -eq 0 ]]; then
    die "The working tree has uncommitted changes; commit them or use --allow-dirty (the zip would not match any commit):
$dirty"
fi
dirty_note=""; [[ -n "$dirty" ]] && dirty_note=" (DIRTY)"
say "Packaging $mre_version MRE (build $coop_build, $coop_version) for $RUNTIME from $branch @ ${commit:0:8}$dirty_note"

# ---- build
output_dir="$REPO_ROOT/Nitrox.Launcher/bin/Release/net10.0/$RUNTIME"
say "dotnet build -c Release -r $RUNTIME (up to a few minutes)"
dotnet build "$REPO_ROOT/Nitrox.Launcher/Nitrox.Launcher.csproj" -c Release -r "$RUNTIME" -m:1 --nologo -v:minimal
[[ -d "$output_dir" ]] || die "No build output at $output_dir"

# ---- stage
staging="$OUT_DIR/staging/${release_name}_$RUNTIME"
rm -rf "$staging"; mkdir -p "$staging"
say "Copying $output_dir"
cp -a "$output_dir/." "$staging/"

# ---- the folder has to be complete
exe=""; [[ "$RUNTIME" == win-* ]] && exe=".exe"
required=(
    "Nitrox.Launcher$exe" Nitrox.Launcher.dll Nitrox.Launcher.runtimeconfig.json
    "Nitrox.Server.Subnautica$exe" Nitrox.Server.Subnautica.dll Nitrox.Server.Subnautica.runtimeconfig.json
    Resources lib
    lib/net472/NitroxPatcher.dll lib/net472/NitroxClient.dll lib/net472/Nitrox.Model.dll lib/net472/Nitrox.Model.Subnautica.dll
    lib/net472/0Harmony.dll lib/net472/LiteNetLib.dll lib/net472/BinaryPack.dll
)
missing=()
for f in "${required[@]}"; do [[ -e "$staging/$f" ]] || missing+=("$f"); done
[[ ${#missing[@]} -eq 0 ]] || die "The build output is incomplete, missing: ${missing[*]}"

# the Debug server build writes server.Development.json: it must never ship
dev="$(find "$staging" -type f -name '*.Development.json')"
[[ -z "$dev" ]] || die "Debug leftovers in the build output: $dev"
say "The folder is complete"

# ---- installer, notices and guides
cp "$REPO_ROOT/docs/coop/INSTALL.md" "$staging/INSTALL.md"
if [[ "$RUNTIME" == win-* ]]; then
    for name in Install.cmd install.ps1 Uninstall.cmd uninstall.ps1; do
        src="$REPO_ROOT/docs/coop/installer/$name"
        [[ -f "$src" ]] || die "docs/coop/installer/$name is missing"
        cp "$src" "$staging/$name"
    done
    # .cmd files must keep Windows line endings, or cmd.exe misreads them
    for name in Install.cmd Uninstall.cmd; do
        grep -q $'\r$' "$staging/$name" || sed -i 's/$/\r/' "$staging/$name"
    done
fi
for name in LICENSE.txt NOTICE.md README.md; do
    [[ -f "$REPO_ROOT/$name" ]] || die "$name is missing in the repository"
    cp "$REPO_ROOT/$name" "$staging/$name"
done
cp "$REPO_ROOT/docs/coop/PLAYER_MODELS.md" "$staging/PLAYER_MODELS.md"
models="$(find "$staging" -type f \( -iname '*.glb' -o -iname '*.gltf' \))"
[[ -z "$models" ]] || die "Player models in the build output: $models"

dirty_line=""; [[ -n "$dirty" ]] && dirty_line=" (with uncommitted changes)"
printf '%s\r\n' \
    "Multinaughtica Red Edition $mre_version MRE, build $coop_build (a Nitrox fork for Subnautica, $coop_version)" \
    "Built from $branch @ $commit$dirty_line" \
    "Packed on $(date '+%Y-%m-%d %H:%M')" \
    "" \
    "Everybody who plays together has to use the same zip (the same line above): the game refuses a server of another build and says so." \
    "Unzip it, then double-click Install.cmd (INSTALL.md says the rest)." > "$staging/VERSION.txt"
say "Added the notices, guides, installer files and VERSION.txt"

# ---- zip: folder contents at the root
mkdir -p "$OUT_DIR"
zip_path="$OUT_DIR/${release_name}_${RUNTIME//-/_}.zip"
rm -f "$zip_path"
say "Zipping to $zip_path"
(cd "$staging" && zip -q -r -9 "$zip_path" .)
count="$(find "$staging" -type f | wc -l)"
rm -rf "$OUT_DIR/staging"

hash="$(sha256sum "$zip_path" | cut -d' ' -f1)"
echo "$hash  $(basename "$zip_path")" > "$zip_path.sha256"
say "Done: $zip_path ($(du -h "$zip_path" | cut -f1), $count files)"
say "sha256 $hash"
