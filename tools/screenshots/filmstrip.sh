#!/usr/bin/env bash
# Hero attack filmstrips: renders the offline art showcase (`Carbon.ScreenshotTool --showcase`, no server) under xvfb and
# converts its pages to PNG. hero_attacks.png has one row per attack, sampled through the swing (see
# docs/art/combat-animation.md). Run it on two commits to compare before/after.
#
#   tools/screenshots/filmstrip.sh [out_dir]          (default: artifacts/filmstrip)
#   SKIP_BUILD=1 tools/screenshots/filmstrip.sh /tmp/after
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
OUT_DIR="${1:-$ROOT/artifacts/filmstrip}"
if ! command -v dotnet >/dev/null 2>&1 && [ -x "$HOME/.dotnet/dotnet" ]; then
    export PATH="$HOME/.dotnet:$PATH"
fi

for tool in dotnet xvfb-run python3; do
    command -v "$tool" >/dev/null 2>&1 || { echo "filmstrip: '$tool' not found" >&2; exit 1; }
done

TOOL_DLL="$ROOT/artifacts/bin/Carbon.ScreenshotTool/release/Carbon.ScreenshotTool.dll"
if [[ "${SKIP_BUILD:-0}" != "1" ]]; then
    dotnet build "$ROOT/tools/screenshots/Carbon.ScreenshotTool/Carbon.ScreenshotTool.csproj" -c Release -v q -nologo >/dev/null
fi

mkdir -p "$OUT_DIR"
# shellcheck source=SCRIPTDIR/client_libs.sh
source "$ROOT/tools/screenshots/client_libs.sh"
(cd "$ROOT" && LD_LIBRARY_PATH="$(client_library_path "$TOOL_DLL")" timeout "${CLIENT_TIMEOUT:-120}" xvfb-run -a -s "-screen 0 1280x720x24" dotnet "$TOOL_DLL" --showcase "$OUT_DIR")

python3 -I - "$OUT_DIR" <<'PY'
import pathlib, sys
from PIL import Image
out = pathlib.Path(sys.argv[1])
for bmp in sorted(out.glob("*.bmp")):
    with Image.open(bmp) as im:
        im.convert("RGB").save(bmp.with_suffix(".png"))
    bmp.unlink()
print(f"filmstrip: {out / 'hero_attacks.png'}")
PY
python3 -I "$ROOT/tools/screenshots/stack_pages.py" "$OUT_DIR" "$OUT_DIR" \
    monsters_attack_phases boss_attack_phases monsters_attack_ink boss_attack_ink
