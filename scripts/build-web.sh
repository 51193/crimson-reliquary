#!/usr/bin/env bash
# Build an itch.io-ready WebAssembly (HTML5) archive at dist/crimson-reliquary-web.zip
set -euo pipefail
export LC_ALL=C.UTF-8 LANG=C.UTF-8

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"

bash "$ROOT/scripts/fetch-origo-packages.sh"

GODOT="${GODOT_BIN:-}"
if [[ -z "$GODOT" ]]; then
    GODOT="$(bash "$ROOT/scripts/download-godot.sh")"
fi

OUT_DIR="$ROOT/dist/web"
ZIP_PATH="$ROOT/dist/crimson-reliquary-web.zip"
rm -rf "$OUT_DIR" "$ZIP_PATH"
mkdir -p "$OUT_DIR"

dotnet publish "$ROOT/src/CrimsonReliquary/CrimsonReliquary.Web/CrimsonReliquary.Web.csproj" \
    --configuration Release \
    -p:CrimsonWebBuild=true \
    -p:GodotEditor="$GODOT" \
    -p:TwoDogExternalGodotEditor="$GODOT" \
    -p:WasmAppDir="$OUT_DIR" \
    --nologo \
    -v minimal

for req in index.html godot.wasm godot.pck _framework/dotnet.js _framework/CrimsonReliquary.wasm _framework/CrimsonReliquary.Logic.wasm; do
    if [[ ! -s "$OUT_DIR/$req" ]]; then
        echo "ERROR: missing required WebAssembly output: $req" >&2
        exit 1
    fi
done

( cd "$OUT_DIR" && zip -rq "$ZIP_PATH" . -x '*.br' -x '*.gz' )
echo "Built itch.io WebAssembly package:"
ls -lh "$ZIP_PATH"
